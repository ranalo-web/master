using Ranalo.Woocommece.Api.Models;
using System.Data;
using Dapper;

namespace Ranalo.Woocommece.Api.DataStore
{
    public class WooOrderRepository : IWooOrderRepository
    {

        private readonly IDbConnection _db;

        public WooOrderRepository(IDbConnection db)
        {
            _db = db;
        }

        public async Task<int> InsertAsync(WooOrder order)
        {
            var sql = @"
            INSERT INTO [dbo].[Woo_Orders] (
                OrderID, Status, DateCreated, DateModified, TotalAmount,
                CustomerId, FirstName, LastName, Address1, Email, Phone,
                IMEI, NationalId, DOB, DealerRef, CustPhone, CustEmail, MpesaDepositRef, DailySalePrice,
                TermInMonths, DepositAmount
            )
            VALUES (
                @OrderID, @Status, @DateCreated, @DateModified, @TotalAmount,
                @CustomerId, @FirstName, @LastName, @Address1, @Email, @Phone,
                @IMEI, @NationalId, @DOB, @DealerRef, @CustPhone, @CustEmail, @MpesaDepositRef, @DailySalePrice,
                @TermInMonths, @DepositAmount
            );

            SELECT CAST(SCOPE_IDENTITY() as bigint);
        ";

            return await _db.ExecuteScalarAsync<int>(sql, order);
        }

        public async Task<WooOrder?> GetByIdAsync(int id)
        {
            var sql = "SELECT * FROM [dbo].[Woo_Orders] WHERE Id = @Id";
            return await _db.QueryFirstOrDefaultAsync<WooOrder>(sql, new { Id = id });
        }

        public async Task<WooOrder?> GetByOrderIdAsync(long orderId)
        {
            var sql = "SELECT * FROM [dbo].[Woo_Orders] WHERE OrderID = @OrderID";
            return await _db.QueryFirstOrDefaultAsync<WooOrder>(sql, new { OrderID = orderId });
        }

        public async Task<WooOrder?> GetLastSyncedOrderAsync()
        {
            var sql = "SELECT * FROM [dbo].[Woo_Orders] ORDER BY DateSynced DESC";
            return await _db.QueryFirstOrDefaultAsync<WooOrder>(sql);
        }

        public async Task<IEnumerable<WooOrder>> GetAllAsync()
        {
            var sql = "SELECT * FROM [dbo].[Woo_Orders]";
            return await _db.QueryAsync<WooOrder>(sql);
        }

        public async Task<IEnumerable<WooOrder>> GetAllWithNoAccountsAsync()
        {
            var sql = "SELECT * FROM [dbo].[Woo_Orders]";
            return await _db.QueryAsync<WooOrder>(sql);
        }

        public async Task UpdateAsync(WooOrder order)
        {
            string query = @"
        UPDATE [dbo].[Woo_Orders]
        SET [Status] = @Status,
            [DateModified] = GETDATE(),
            [TotalAmount] = @TotalAmount,
            -- A blank IMEI from WooCommerce keeps the one saved at enrolment.
            [IMEI] = COALESCE(NULLIF(LTRIM(RTRIM(@IMEI)), ''), [IMEI]),
            [DealerRef] = @DealerRef,
            [MpesaDepositRef] = @MpesaDepositRef,
            [DailySalePrice] = @DailySalePrice,
            [TermInMonths] = @TermInMonths,
            [DepositAmount] = @DepositAmount
        WHERE OrderID = @OrderID";

            var parameters = new
            {
                Status = order.Status,
                TotalAmount = order.TotalAmount,
                IMEI = order.IMEI,
                DealerRef = order.DealerRef,
                MpesaDepositRef = order.MpesaDepositRef,
                OrderID = order.OrderID,
                DailySalePrice = order.DailySalePrice,
                TermInMonths = order.TermInMonths,
                DepositAmount = order.DepositAmount
            };

            await _db.ExecuteAsync(query, parameters);
        }

        public async Task<MpesaRecord?> GetAccountDetailsByMpesa(string mpesaCode)
        {
            var sql = "SELECT * FROM [dbo].[KosePayments] WHERE MpesaCode = @MpesaCode";
            return await _db.QueryFirstOrDefaultAsync<MpesaRecord>(sql, new { MpesaCode = mpesaCode });
        }

        public async Task SetRefusedDepositAsync(long orderId, string? refusedCode)
        {
            try
            {
                await _db.ExecuteAsync(@"
                    UPDATE Woo_Orders
                    SET RefusedDepositRef = @Code,
                        RefusedDepositAt = CASE WHEN @Code IS NULL THEN NULL ELSE SYSUTCDATETIME() END
                    WHERE OrderID = @OrderId
                      AND ISNULL(RefusedDepositRef, '') <> ISNULL(@Code, '')",
                    new { OrderId = orderId, Code = refusedCode });
            }
            catch (System.Data.SqlClient.SqlException ex) when (ex.Number == 207)
            {
                // Database/Deposits/001 not run yet: nothing to record.
            }
        }

        public async Task<string?> GetPaymentAccountNoAsync(string mpesaCode)
        {
            const string sql = @"
                SELECT TOP 1 COALESCE(op.AccountNo, kp.AccountNo)
                FROM [dbo].[KosePayments] kp
                OUTER APPLY (SELECT TOP 1 o.AccountNo FROM [dbo].[OrphanedPayments] o
                             WHERE o.MpesaCode = kp.MpesaCode
                             ORDER BY o.DateCreated DESC) op
                WHERE kp.MpesaCode = @MpesaCode";
            return await _db.QueryFirstOrDefaultAsync<string?>(sql, new { MpesaCode = mpesaCode });
        }
    }
}
