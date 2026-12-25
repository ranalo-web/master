using Dapper;
using Ranalo.Calculator.Logic.Models;
using Ranalo.Woocommece.Api.Models;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.Contracts;

namespace Ranalo.Woocommece.Api.DataStore
{
    public class KosePaymentsRepository : IKosePaymentsRepository
    {
        private readonly IDbConnection _db;

        public KosePaymentsRepository(IDbConnection db)
        {
            _db = db;
        }

        public async Task<int> InsertAsync(MpesaRecord record)
        {
            var sql = @"
            INSERT INTO [dbo].[KosePayments] (
               [AccountNo]
           ,[MpesaCode]
           ,[Amount]
           ,[PaymentDate]
           ,[AmountValue]
           ,[PaymentDateValue]
           ,[Created]
           ,[FirstName]
            )
            VALUES (
                @AccountNo, @MpesaCode, @Amount, @PaymentDate, @AmountValue, @PaymentDateValue, GETDATE(), @FirstName
            );

            SELECT CAST(SCOPE_IDENTITY() as bigint);
        ";

            return await _db.ExecuteScalarAsync<int>(sql, record);
        }

        // As InsertAsync, but skipped when the M-Pesa code is already
        // recorded. The check and insert are one statement, with the range
        // locked, so two copies of a payment arriving together can't both
        // go in. False = already there.
        public async Task<bool> InsertIfNewAsync(MpesaRecord record)
        {
            var sql = @"
            INSERT INTO [dbo].[KosePayments] (
               [AccountNo]
           ,[MpesaCode]
           ,[Amount]
           ,[PaymentDate]
           ,[AmountValue]
           ,[PaymentDateValue]
           ,[Created]
           ,[FirstName]
            )
            SELECT @AccountNo, @MpesaCode, @Amount, @PaymentDate, @AmountValue, @PaymentDateValue, GETDATE(), @FirstName
            WHERE NOT EXISTS (
                SELECT 1 FROM [dbo].[KosePayments] WITH (UPDLOCK, HOLDLOCK)
                WHERE [MpesaCode] = @MpesaCode
            );

            SELECT @@ROWCOUNT;
        ";

            return await _db.ExecuteScalarAsync<int>(sql, record) > 0;
        }

        public async Task SaveC2BDetailsAsync(C2BPaymentDetails details)
        {
            var sql = @"
            UPDATE [dbo].[KosePayments]
            SET [MiddleName] = @MiddleName,
                [LastName] = @LastName,
                [Msisdn] = @Msisdn,
                [TransactionType] = @TransactionType,
                [BusinessShortCode] = @BusinessShortCode,
                [InvoiceNumber] = @InvoiceNumber,
                [OrgAccountBalance] = @OrgAccountBalance,
                [ThirdPartyTransID] = @ThirdPartyTransID
            WHERE [MpesaCode] = @MpesaCode;
        ";

            await _db.ExecuteAsync(sql, details);
        }

        public async Task<MpesaRecord?> GetByIdAsync(int id)
        {
            var sql = "SELECT * FROM [dbo].[KosePayments] WHERE Id = @Id";
            return await _db.QueryFirstOrDefaultAsync<MpesaRecord>(sql, new { Id = id });
        }

        public async Task<IEnumerable<MpesaRecord>> GetAllAsync()
        {
            var sql = "SELECT * FROM [dbo].[KosePayments] ORDER BY [PaymentDateValue] desc";
            return await _db.QueryAsync<MpesaRecord>(sql);
        }

        // Saves payments whose M-Pesa code isn't recorded yet, and returns the
        // account number of each one saved. A code repeated within the batch
        // is saved once (its first row), as before.
        //
        // The rows go to the database as JSON in one statement per 2,000,
        // instead of a lookup and an insert per row: a 5,000-row statement
        // took 10,000 round trips and ran past Azure's 230-second request
        // limit ("500 - The request timed out") on Import Payments.
        public async Task<List<string>> SaveToDatabaseAsync(Dictionary<string, List<MpesaRecord>> groupedRecords)
        {
            var rows = groupedRecords
                .SelectMany(kvp => kvp.Value.Select(r => new KosePaymentRow
                {
                    AccountNo = kvp.Key,
                    MpesaCode = r.MpesaCode,
                    Amount = r.Amount,
                    PaymentDate = r.PaymentDate,
                    AmountValue = r.AmountValue,
                    PaymentDateValue = r.PaymentDateValue,
                    Imported = r.Imported,
                }))
                .GroupBy(r => r.MpesaCode, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            const string insertNew = @"
                INSERT INTO [dbo].[KosePayments] ([AccountNo], [MpesaCode], [Amount], [PaymentDate], [AmountValue], [PaymentDateValue], [Created], [Imported])
                OUTPUT inserted.[AccountNo]
                SELECT j.AccountNo, j.MpesaCode, j.Amount, j.PaymentDate, j.AmountValue, j.PaymentDateValue, GETDATE(), j.Imported
                FROM OPENJSON(@Json) WITH (
                    AccountNo NVARCHAR(50), MpesaCode NVARCHAR(50), Amount NVARCHAR(50), PaymentDate NVARCHAR(50),
                    AmountValue DECIMAL(18, 2), PaymentDateValue DATETIME2, Imported BIT) j
                WHERE NOT EXISTS (SELECT 1 FROM [dbo].[KosePayments] k WHERE k.[MpesaCode] = j.MpesaCode)";

            var saved = new List<string>();
            foreach (var chunk in rows.Chunk(2000))
            {
                var json = System.Text.Json.JsonSerializer.Serialize(chunk);
                saved.AddRange(await _db.QueryAsync<string>(insertNew, new { Json = json }, commandTimeout: 120));
            }
            return saved;
        }

        private sealed class KosePaymentRow
        {
            public string AccountNo { get; set; } = "";
            public string MpesaCode { get; set; } = "";
            public string Amount { get; set; } = "";
            public string PaymentDate { get; set; } = "";
            public decimal AmountValue { get; set; }
            public DateTime PaymentDateValue { get; set; }
            public bool? Imported { get; set; }
        }

        public async Task SaveDevicesToDatabaseAsync(List<Device> groupedRecords)
        {
            const string insertQuery = @"
        INSERT INTO [dbo].[Devices]
           ([Id]
           ,[Name]
           ,[ImeiNo]
           ,[ImeiNo2]
           ,[SerialNo]
           ,[IsTv]
           ,[PhoneNumber]
           ,[Model]
           ,[Make]
           ,[OsVersion]
           ,[SdkVersion]
           ,[Status]
           ,[Locked]
           ,[LockType]
           ,[DeviceGroupId]
           ,[AdminLockType]
           ,[AdminLocked]
           ,[AppVersionCode]
           ,[AppVersionName]
           ,[CreatedAt]
           ,[CustomerName]
           ,[CustomerEmail]
           ,[CustomerAddress]
           ,[CustomerPhoneNumber]
           ,[UnlockCode]
           ,[ValidityOfUnlockCode]
           ,[IsActivated]
           ,[IsLockedOnSimSwap]
           ,[FirstLockDate]
           ,[FirstLockDateIsoFormat]
           ,[NextLockDate]
           ,[NextLockDateIsoFormat]
           ,[EulaStatus]
           ,[EulaActionPerformedOn]
           ,[LastConnectedAt]
           ,[GettingStartedButtonClicked]
           ,[EnrollmentStatus]
           ,[EnrollmentFailureReason]
           ,[AdditionalSetupDone]
           ,[BatteryOptimizationGranted]
           ,[EnrolledOn]
           ,[DlcStatus]
            ,[LastUpdatedDate]
            ,[LockGroup])
        VALUES (@Id, 
                @Name, 
                @ImeiNo, 
                @ImeiNo2, 
                @SerialNo, 
                @IsTv,
                @PhoneNumber, 
                @Model,                 
                @Make, 
                @OsVersion, 
                @SdkVersion, 
                @Status, 
                @Locked, 
                @LockType, 
                @DeviceGroupId, 
                @AdminLockType, 
                @AdminLocked, 
                @AppVersionCode, 
                @AppVersionName, 
                @CreatedAt, 
                @CustomerName, 
                @CustomerEmail, 
                @CustomerAddress, 
                @CustomerPhoneNumber, 
                @UnlockCode, 
                @ValidityOfUnlockCode, 
                @IsActivated,                 
                @IsLockedOnSimSwap, 
                @FirstLockDate, 
                @FirstLockDateIsoFormat, 
                @NextLockDate, 
                @NextLockDateIsoFormat, 
                @EulaStatus, 
                @EulaActionPerformedOn, 
                @LastConnectedAt, 
                @GettingStartedButtonClicked, 
                @EnrollmentStatus, 
                @EnrollmentFailureReason, 
                @AdditionalSetupDone, 
                @BatteryOptimizationGranted, 
                @EnrolledOn, 
                @DlcStatus,
                GETDATE(),
                1)";

                foreach (var record in groupedRecords)
                {
                    await _db.ExecuteAsync(insertQuery, record);
                }
        }

        public async Task SaveDeviceToDatabaseAsync(Device device)
        {
            const string query = @"
            IF NOT EXISTS (
                SELECT 1 
                FROM [dbo].[Devices] 
                WHERE Id = @Id
            )
            BEGIN
                INSERT INTO [dbo].[Devices]
                (
                    [Id],
                    [Name],
                    [ImeiNo],
                    [ImeiNo2],
                    [SerialNo],
                    [IsTv],
                    [PhoneNumber],
                    [Model],
                    [Make],
                    [OsVersion],
                    [SdkVersion],
                    [Status],
                    [Locked],
                    [LockType],
                    [DeviceGroupId],
                    [AdminLockType],
                    [AdminLocked],
                    [AppVersionCode],
                    [AppVersionName],
                    [CreatedAt],
                    [CustomerName],
                    [CustomerEmail],
                    [CustomerAddress],
                    [CustomerPhoneNumber],
                    [UnlockCode],
                    [ValidityOfUnlockCode],
                    [IsActivated],
                    [IsLockedOnSimSwap],
                    [FirstLockDate],
                    [FirstLockDateIsoFormat],
                    [NextLockDate],
                    [NextLockDateIsoFormat],
                    [EulaStatus],
                    [EulaActionPerformedOn],
                    [LastConnectedAt],
                    [GettingStartedButtonClicked],
                    [EnrollmentStatus],
                    [EnrollmentFailureReason],
                    [AdditionalSetupDone],
                    [BatteryOptimizationGranted],
                    [EnrolledOn],
                    [DlcStatus],
                    [LockGroup]
                    ,[LastUpdatedDate]
                )
                VALUES (
                    @Id,
                    @Name,
                    @ImeiNo,
                    @ImeiNo2,
                    @SerialNo,
                    @IsTv,
                    @PhoneNumber,
                    @Model,
                    @Make,
                    @OsVersion,
                    @SdkVersion,
                    @Status,
                    @Locked,
                    @LockType,
                    @DeviceGroupId,
                    @AdminLockType,
                    @AdminLocked,
                    @AppVersionCode,
                    @AppVersionName,
                    @CreatedAt,
                    @CustomerName,
                    @CustomerEmail,
                    @CustomerAddress,
                    @CustomerPhoneNumber,
                    @UnlockCode,
                    @ValidityOfUnlockCode,
                    @IsActivated,
                    @IsLockedOnSimSwap,
                    @FirstLockDate,
                    @FirstLockDateIsoFormat,
                    @NextLockDate,
                    @NextLockDateIsoFormat,
                    @EulaStatus,
                    @EulaActionPerformedOn,
                    @LastConnectedAt,
                    @GettingStartedButtonClicked,
                    @EnrollmentStatus,
                    @EnrollmentFailureReason,
                    @AdditionalSetupDone,
                    @BatteryOptimizationGranted,
                    @EnrolledOn,
                    @DlcStatus,
                    @LockGroup,
                    GETDATE()
                );
            END";

            await _db.ExecuteAsync(query, device);
        }

        public async Task UpdateDevicesToDatabaseAsync(List<Device> groupedRecords)
        {
            const string updateQuery = @"UPDATE [dbo].[Devices]
                                            SET [Name] = @Name
                                               ,[ImeiNo] = @ImeiNo
                                               ,[ImeiNo2] = @ImeiNo2
                                               ,[SerialNo] = @SerialNo
                                               ,[IsTv] = @IsTv
                                               ,[PhoneNumber] = @PhoneNumber
                                               ,[Model] = @Model
                                               ,[Make] = @Make
                                               ,[OsVersion] = @OsVersion
                                               ,[SdkVersion] = @SdkVersion
                                               ,[Status] = @Status
                                               ,[Locked] = @Locked
                                               ,[LockType] = @LockType
                                               ,[AdminLockType] = @AdminLockType
                                               ,[AdminLocked] = @AdminLocked
                                               ,[AppVersionCode] = @AppVersionCode
                                               ,[AppVersionName] = @AppVersionName
                                               ,[CreatedAt] = @CreatedAt
                                               ,[CustomerName] = @CustomerName
                                               ,[CustomerEmail] = @CustomerEmail
                                               ,[CustomerAddress] = @CustomerAddress
                                               ,[CustomerPhoneNumber] = @CustomerPhoneNumber
                                               ,[UnlockCode] = @UnlockCode
                                               ,[ValidityOfUnlockCode] = @ValidityOfUnlockCode
                                               ,[IsActivated] = @IsActivated
                                               ,[IsLockedOnSimSwap] = @IsLockedOnSimSwap
                                               ,[FirstLockDate] = @FirstLockDate
                                               ,[FirstLockDateIsoFormat] = @FirstLockDateIsoFormat
                                               ,[NextLockDate] = @NextLockDate
                                               ,[NextLockDateIsoFormat] = @NextLockDateIsoFormat
                                               ,[EulaStatus] = @EulaStatus
                                               ,[EulaActionPerformedOn] = @EulaActionPerformedOn
                                               ,[LastConnectedAt] = @LastConnectedAt
                                               ,[GettingStartedButtonClicked] = @GettingStartedButtonClicked
                                               ,[EnrollmentStatus] = @EnrollmentStatus
                                               ,[EnrollmentFailureReason] = @EnrollmentFailureReason
                                               ,[AdditionalSetupDone] = @AdditionalSetupDone
                                               ,[BatteryOptimizationGranted] = @BatteryOptimizationGranted
                                               ,[DeviceGroupId] = @DeviceGroupId
                                               ,[EnrolledOn] = @EnrolledOn
                                               ,[DlcStatus] = @DlcStatus
                                               ,[LastUpdatedDate] = GETDATE()
                                               , [LockGroup] = 1
                                          -- Nuovo's list never overwrites a phone the app has
                                          -- moved to Knox or Transsion (e.g. through Recovery).
                                          WHERE [Id] = @Id AND ISNULL([LockGroup], 1) = 1";

            foreach (var record in groupedRecords)
            {
                await _db.ExecuteAsync(updateQuery, record);
            }
        }

        public async Task UpdateDeviceToDatabaseAsync(Device device)
        {
            const string updateQuery = @"UPDATE [dbo].[Devices]
                                            SET [Name] = @Name
                                               ,[ImeiNo] = @ImeiNo
                                               ,[ImeiNo2] = @ImeiNo2
                                               ,[SerialNo] = @SerialNo
                                               ,[IsTv] = @IsTv
                                               ,[PhoneNumber] = @PhoneNumber
                                               ,[Model] = @Model
                                               ,[Make] = @Make
                                               ,[OsVersion] = @OsVersion
                                               ,[SdkVersion] = @SdkVersion
                                               ,[Status] = @Status
                                               ,[Locked] = @Locked
                                               ,[LockType] = @LockType
                                               ,[AdminLockType] = @AdminLockType
                                               ,[AdminLocked] = @AdminLocked
                                               ,[AppVersionCode] = @AppVersionCode
                                               ,[AppVersionName] = @AppVersionName
                                               ,[CreatedAt] = @CreatedAt
                                               ,[CustomerName] = @CustomerName
                                               ,[CustomerEmail] = @CustomerEmail
                                               ,[CustomerAddress] = @CustomerAddress
                                               ,[CustomerPhoneNumber] = @CustomerPhoneNumber
                                               ,[UnlockCode] = @UnlockCode
                                               ,[ValidityOfUnlockCode] = @ValidityOfUnlockCode
                                               ,[IsActivated] = @IsActivated
                                               ,[IsLockedOnSimSwap] = @IsLockedOnSimSwap
                                               ,[FirstLockDate] = @FirstLockDate
                                               ,[FirstLockDateIsoFormat] = @FirstLockDateIsoFormat
                                               ,[NextLockDate] = @NextLockDate
                                               ,[NextLockDateIsoFormat] = @NextLockDateIsoFormat
                                               ,[EulaStatus] = @EulaStatus
                                               ,[EulaActionPerformedOn] = @EulaActionPerformedOn
                                               ,[LastConnectedAt] = @LastConnectedAt
                                               ,[GettingStartedButtonClicked] = @GettingStartedButtonClicked
                                               ,[EnrollmentStatus] = @EnrollmentStatus
                                               ,[EnrollmentFailureReason] = @EnrollmentFailureReason
                                               ,[AdditionalSetupDone] = @AdditionalSetupDone
                                               ,[BatteryOptimizationGranted] = @BatteryOptimizationGranted
                                               ,[EnrolledOn] = @EnrolledOn
                                               ,[DlcStatus] = @DlcStatus
                                                ,[LastUpdatedDate] = GETDATE()
                                          WHERE [Id] = @Id";

            
                await _db.ExecuteAsync(updateQuery, device);
        }

        // Returns the account's open contract (existing or new), or 0 when the
        // account has no device: a contract is never created before its
        // device, so it can't land on a number nothing is enrolled under (a
        // Nuovo customer who paid the deposit to their ID number).
        public async Task<int> AddContractAsync(ContractInfo contract)
        {
            var existingSql = @"SELECT ContractID FROM Contract_Info 
                                WHERE ID = @Id
                                AND EndDate IS NULL";
            int? existingContractId = await _db.QueryFirstOrDefaultAsync<int?>(existingSql, new { Id = contract.ID });

            if (existingContractId.HasValue)
            {
                return existingContractId.Value;
            }

            var deviceExists = await _db.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM Devices WHERE Id = @Id", new { Id = contract.ID });
            if (deviceExists == 0)
            {
                return 0;
            }

            var sql = @"
            INSERT INTO Contract_Info
            (ID, Deposit, Daily, Weekly, Monthly, 
             rePayment_Intervals, Term_in_Months, Total_Loan, Total_Cost, First_Name, StartDate, BuyingPrice)
            VALUES
            (@ID, @Deposit, @Daily, @Weekly, @Monthly, 
             @RePaymentIntervals, @TermInMonths, @TotalLoan, @TotalCost, @FirstName, GETDATE(), @BuyingPrice);
            SELECT CAST(SCOPE_IDENTITY() as int);";

            return await _db.ExecuteScalarAsync<int>(sql, contract);
        }

        public async Task<List<long>> GetOrdersOnContractAsync(int contractId) =>
            (await _db.QueryAsync<long>("SELECT OrderID FROM Woo_Orders WHERE ContractId = @ContractId",
                new { ContractId = contractId })).ToList();

        public async Task<DateTime?> GetContractCreatedAsync(int contractId) =>
            await _db.QueryFirstOrDefaultAsync<DateTime?>("SELECT Created FROM Contract_Info WHERE ContractID = @ContractId",
                new { ContractId = contractId });

        public async Task UpdateOrderContract(long orderId, int contractId)
        {
            var sql = @"UPDATE Woo_Orders SET [ContractId] = @ContractId WHERE [OrderID] = @OrderId";

            await _db.ExecuteAsync(sql, new { ContractId = contractId, OrderId = orderId });
        }

        public async Task<Device?> GetDeviceByAccountId(long accountId)
        {
            var sql = @"SELECT * FROM Devices
                         WHERE [Id] = @AccountId"
            ;
            var device = await _db.QueryFirstOrDefaultAsync<Device>(sql, new { AccountId = accountId });

            return device;
        }

        public async Task<Device?> GetDeviceByImeiAsync(string imei)
        {
            var sql = @"SELECT * FROM Devices
                         WHERE [ImeiNo] = @Imei"
            ;
            var device = await _db.QueryFirstOrDefaultAsync<Device>(sql, new { Imei = imei });

            return device;
        }
    }
}
