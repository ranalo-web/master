using Dapper;
using Ranalo.Woocommece.Api.Models;
using System.Data;
using System.Reflection.Metadata;
using static System.Net.Mime.MediaTypeNames;

namespace Ranalo.Woocommece.Api.DataStore
{
    public class WooOrderProductRepository : IWooOrderProductRepository
    {

        private readonly IDbConnection _db;

        public WooOrderProductRepository(IDbConnection db)
        {
            _db = db;
        }

        public async Task<int> InsertAsync(OrderProduct product)
        {
            var sql = @"
            INSERT INTO [dbo].[Woo_OrderProduct] (
            [OrderId]
           ,[ProductId]
           ,[ProductName]
           ,[ProductColor]
           ,[ProductRam]
           ,[ProductStorage]
           ,[Sku]
           ,[Quantity]
           ,[BuyingPrice]
           ,[DateCreated]
            )
            VALUES (
                @OrderId, @ProductId, @ProductName, @ProductColor, @ProductRam,
                @ProductStorage, @Sku, @Quantity, @BuyingPrice, GETDATE()
            );

            SELECT CAST(SCOPE_IDENTITY() as bigint);
        ";

            return await _db.ExecuteScalarAsync<int>(sql, product);
        }

        public async Task<int> InsertImageDetailsAsync(long orderId, ImagesMetadata imageDetail)
        {
            var existSql = @"SELECT TOP (1) [Id]
                                   ,[ImageId]
                                   ,[OrderId]
                                   ,[Key]
                                   ,[FileName]
                                   ,[Url]
                                   ,[File]
                                   ,[Type]
                                   ,[Size]
                               FROM [dbo].[Woo_Orders_Images]
                               WHERE [OrderId] = @OrderID
                               AND [Key] = @ImageId";

            var existingId = await _db.QueryFirstOrDefaultAsync<ImagesMetadata>(existSql, new { OrderID = orderId, ImageId = imageDetail.Key });

            if(existingId != null)
            {
                return existingId.Id;
            }

            var sql = @"INSERT INTO [dbo].[Woo_Orders_Images]
                   ([ImageId]
                   ,[OrderId]
                   ,[Key]
                   ,[FileName]
                   ,[Url]
                   ,[File]
                   ,[Type]
                   ,[Size])
             VALUES
                   (@ImageId
                   ,@OrderId
                   ,@Key
                   ,@FileName
                   ,@Url
                   ,@File
                   ,@Type
                   ,@Size);
                SELECT CAST(SCOPE_IDENTITY() as bigint);"
            ;

            return await _db.ExecuteScalarAsync<int>(sql, new { ImageId = imageDetail.Id,
                                                                OrderId = orderId, 
                                                                Key = imageDetail.Key,
                                                                FileName = imageDetail.FileName,
                                                                Url = imageDetail.Url,
                                                                File = imageDetail.File,
                                                                Type = imageDetail.Type,
                                                                Size = imageDetail.Size
            
            });
        }

        public async Task<OrderProduct?> GetByIdAsync(int id)
        {
            var sql = "SELECT * FROM [dbo].[Woo_OrderProduct] WHERE Id = @Id";
            return await _db.QueryFirstOrDefaultAsync<OrderProduct>(sql, new { Id = id });
        }

        public async Task<IEnumerable<OrderProduct>?> GetByProductsForOrderIdAsync(int orderId)
        {
            var sql = "SELECT * FROM [dbo].[Woo_OrderProduct] WHERE OrderID = @OrderID";
            return await _db.QueryAsync<OrderProduct>(sql, new { OrderID = orderId });
        }

        public async Task<OrderProduct?> GetLastCreatedProductOrderAsync()
        {
            var sql = "SELECT * FROM [dbo].[Woo_OrderProduct] WHERE ORDER BY DateCreated DESC";
            return await _db.QueryFirstOrDefaultAsync<OrderProduct>(sql);
        }

        public async Task<IEnumerable<OrderProduct>> GetAllAsync()
        {
            var sql = "SELECT * FROM [dbo].[Woo_OrderProduct]";
            return await _db.QueryAsync<OrderProduct>(sql);
        }

        public async Task InsertNextOfKinAsync(Contact nextOfKin)
        {
            var existSql = @"SELECT TOP (1) [Id]
                              ,[OrderId]
                              ,[Name]
                              ,[Phone]
                              ,[Email]
                              ,[Address]
                               FROM [dbo].[Woo_Orders_NextOfKin]
                               WHERE [OrderId] = @OrderID
                               AND [IsPrimary] = 1";

            var existingId = await _db.QueryFirstOrDefaultAsync<Contact>(existSql, new { OrderID = nextOfKin.OrderId });

            if (existingId != null)
            {
                return;
            }

            var sql = @"INSERT INTO [dbo].[Woo_Orders_NextOfKin]
                              ([Id]
                              ,[OrderId]
                              ,[Name]
                              ,[Phone]
                              ,[Email]
                              ,[Address]
                              ,[IdNumber]
                              ,[IsPrimary])
                        VALUES
                              (@Id
                              ,@OrderId
                              ,@Name
                              ,@Phone
                              ,@Email
                              ,@Address
                              ,@IdNumber
                              ,1);"
                               ;

            await _db.ExecuteScalarAsync<int>(sql, new
            {
                Id = nextOfKin.Id,
                OrderId = nextOfKin.OrderId,
                Name = nextOfKin.Name,
                Phone = nextOfKin.Phone,
                Email = nextOfKin.Email,
                Address = nextOfKin.Address,
                IdNumber = string.IsNullOrWhiteSpace(nextOfKin.IdNumber) ? null : nextOfKin.IdNumber.Trim()
            });
        }

        public async Task InsertNextOfKin2Async(Contact nextOfKin)
        {
            var existSql = @"SELECT TOP (1) [Id]
                              ,[OrderId]
                              ,[Name]
                              ,[Phone]
                              ,[Email]
                              ,[Address]
                               FROM [dbo].[Woo_Orders_NextOfKin]
                               WHERE [OrderId] = @OrderID
                               AND [IsPrimary] = 0";

            var existingId = await _db.QueryFirstOrDefaultAsync<Contact>(existSql, new { OrderID = nextOfKin.OrderId });

            if (existingId != null)
            {
                return;
            }

            var sql = @"INSERT INTO [dbo].[Woo_Orders_NextOfKin]
                              ([Id]
                              ,[OrderId]
                              ,[Name]
                              ,[Phone]
                              ,[Email]
                              ,[Address]
                              ,[IdNumber]
                              ,[IsPrimary])
                        VALUES
                              (@Id
                              ,@OrderId
                              ,@Name
                              ,@Phone
                              ,@Email
                              ,@Address
                              ,@IdNumber
                              ,0);"
                               ;

            await _db.ExecuteScalarAsync<int>(sql, new
            {
                Id = nextOfKin.Id,
                OrderId = nextOfKin.OrderId,
                Name = nextOfKin.Name,
                Phone = nextOfKin.Phone,
                Email = nextOfKin.Email,
                Address = nextOfKin.Address,
                IdNumber = string.IsNullOrWhiteSpace(nextOfKin.IdNumber) ? null : nextOfKin.IdNumber.Trim()
            });
        }

        public async Task InsertMetaDataAsync(UserMetaData metaData)
        {
            if(metaData.MetaData != null)
            {
                foreach (var meta in metaData.MetaData)
                {
                    var existSql = @"SELECT TOP (1) [Id]
                              ,[MetaDataId]
                              ,[OrderId]
                              ,[Key]
                              ,[Value]
                              ,[CreatedAt]
                              ,[UpdatedAt]
                               FROM [dbo].[Woo_Orders_MetaData]
                               WHERE [OrderId] = @OrderID
                               AND [Key] = @Key";

                    var existingId = await _db.QueryFirstOrDefaultAsync<MetaDataEntry>(existSql, new { OrderID = metaData.OrderId, Key = meta.Key });

                    if (existingId != null)
                    {
                        return;
                    }

                    var sql = @"INSERT INTO [dbo].[Woo_Orders_MetaData]
                              ([Id]
                              ,[MetaDataId]
                              ,[OrderId]
                              ,[Key]
                              ,[Value]
                              ,[CreatedAt]
                              ,[UpdatedAt])
                        VALUES
                              (@Id
                              ,@MetaDataId
                              ,@OrderId
                              ,@Key
                              ,@Value
                              ,GETDATE()
                              ,GETDATE());"
                               ;

                    await _db.ExecuteScalarAsync<int>(sql, new
                    {
                        Id = Guid.NewGuid(),
                        OrderId = metaData.OrderId,
                        MetaDataId = meta.Id,
                        Key = meta.Key,
                        Value = meta.Value
                    });
                }
            }
            
        }

        public async Task<List<Ranalo.Woocommece.Api.Services.OrderWithCode>> GetOrdersWithDepositCodeAsync(string mpesaCode) =>
            (await _db.QueryAsync<Ranalo.Woocommece.Api.Services.OrderWithCode>(@"
                SELECT CAST(OrderID AS BIGINT) AS OrderId,
                       CAST(NationalId AS NVARCHAR(100)) AS NationalId,
                       CAST([Status] AS NVARCHAR(100)) AS Status
                FROM Woo_Orders
                WHERE LTRIM(RTRIM(MpesaDepositRef)) = @MpesaCode",
                new { MpesaCode = mpesaCode.Trim() })).ToList();

        public async Task<List<ContractCreateDto>> GetContractEligibleOrders() =>
            (await _db.QueryAsync<ContractCreateDto>(ContractEligibleSql + ";")).ToList();

        // One order, as soon as its enrolment is approved (2026-10-19). Null
        // when it doesn't qualify yet -- the scheduled run picks it up later.
        public async Task<ContractCreateDto?> GetContractEligibleOrder(long orderId) =>
            await _db.QueryFirstOrDefaultAsync<ContractCreateDto>(
                ContractEligibleSql + " AND wo.OrderID = @OrderId;", new { OrderId = orderId });

        // An account's orders, as soon as a payment comes in or is assigned
        // to it (AccountRefreshWorker, 2026-10-25).
        public async Task<List<ContractCreateDto>> GetContractEligibleOrdersForAccount(long accountNo) =>
            (await _db.QueryAsync<ContractCreateDto>(
                ContractEligibleSql + " AND d.Id = @AccountNo;", new { AccountNo = accountNo })).ToList();

        // The contract goes on the account the deposit belongs to: where
        // it was assigned (Assign Payments) if it was, else the account
        // the customer typed on M-Pesa. Knox/PayTrigger accounts are the
        // national ID, Nuovo accounts the Nuovo device number, so a Nuovo
        // customer who paid to their ID number needs the deposit assigned
        // first. An order only qualifies once a device exists on that
        // account -- no contract before its device.
        private const string ContractEligibleSql = @"SELECT wo.OrderId, 
                        	   wo.MpesaDepositRef, 
                        	   COALESCE(op.AccountNo, kp.AccountNo) AS AccountNo, 
                        	   wo.NationalId,
                        	   wo.DateCreated AS OrderCreated,
                        	   wo.TotalAmount,
	                           wo.FirstName,
                               wo.DailySalePrice,
                               COALESCE(wo.TermInMonths, 12) AS TermInMonths,
                               wo.DepositAmount,
                               (SELECT TOP 1 wop.BuyingPrice
                                FROM Woo_OrderProduct wop
                                WHERE wop.OrderId = wo.Id AND wop.BuyingPrice IS NOT NULL) AS BuyingPrice
                        FROM Woo_Orders wo
                        INNER JOIN KosePayments kp
                            ON kp.MpesaCode = wo.MpesaDepositRef
                        OUTER APPLY (SELECT TOP 1 o.AccountNo, o.AccountNoBigint
                                     FROM OrphanedPayments o
                                     WHERE o.MpesaCode = kp.MpesaCode
                                     ORDER BY o.DateCreated DESC) op
                        INNER JOIN Devices d
                            ON d.Id = COALESCE(op.AccountNoBigint, kp.AccountNoBigint)
                        WHERE wo.[Status] IN ('approved', 'approval-waiting')
                          AND wo.ContractId IS NULL";


    }
}
