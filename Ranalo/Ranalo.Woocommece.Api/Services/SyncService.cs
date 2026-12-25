using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Ranalo.Calculator.Logic.Contract;
using Ranalo.Calculator.Logic.Models;
using Ranalo.Woocommece.Api.DataStore;
using Ranalo.Woocommece.Api.Models;
using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace Ranalo.Woocommece.Api.Services
{
    public class SyncService : ISyncService
    {
        // Key pair used by the order sync. WooCommerce on this host only
        // accepts keys in the query string (a Basic auth header gets a 401).
        private const string OrderSyncConsumerKey = "ck_9bf5ade6a031f04b53bd31938d462895db40e00c";
        private const string OrderSyncConsumerSecret = "cs_b2d5d61f3eae5093d85b7319905eb5942c614f99";
        private const string WooApiBaseUrl = "https://ranalocredit.com/wp-json/wc/v3";

        private readonly ISyncLogsRepository _syncLogsRepository;
        private readonly IWooOrderRepository _wooOrderRepository;
        private readonly IWooOrderProductRepository _wooOrderProductRepository;
        private readonly IKosePaymentsRepository _kosePaymentsRepository;
        private readonly IContractCalculatorService _calculatorService;
        public SyncService(ISyncLogsRepository syncLogsRepository, 
            IWooOrderProductRepository wooOrderProductRepository, 
            IWooOrderRepository wooOrderRepository,
            IKosePaymentsRepository kosePaymentsRepository,
            IContractCalculatorService calculatorService)
        {
            _syncLogsRepository = syncLogsRepository;
            _wooOrderProductRepository = wooOrderProductRepository;
            _wooOrderRepository = wooOrderRepository;
            _kosePaymentsRepository = kosePaymentsRepository;
            _calculatorService = calculatorService;
        }
        public async Task<DataSyncLog?> GetLastSycnLogDetails()
        {

            return await _syncLogsRepository.GetLastSyncLogAsync();
        }

        public async Task<WooOrder?> GetLastCreatedOrderAsync()
        {
            return await _wooOrderRepository.GetLastSyncedOrderAsync();
        }

        public async Task<int> CreateOrderAsync(List<WooOrder> orders)
        {
            try
            {
                foreach (var order in orders)
                {
                    //We need to remap the Sale Price and Total amount
                    if (order.DailySalePrice != null && order.DeviceAmount != null)
                    {
                        order.TotalAmount = (decimal)order.DeviceAmount;
                        //deposit = _calculatorService.CalculateSalesDeposit(order.TotalAmount, (decimal)order.DailySalePrice);
                    }
                    //Check if recor exists
                    var existingOrder = await _wooOrderRepository.GetByOrderIdAsync(order.OrderID);
                    if (existingOrder != null)
                    {
                        var websiteCode = order.MpesaDepositRef;
                        order.MpesaDepositRef = await DepositCodeToSaveAsync(existingOrder.MpesaDepositRef, websiteCode, order.NationalId);
                        await _wooOrderRepository.UpdateAsync(order);
                        // Kept the old code: remember the website's, so the order page can say why they differ.
                        await _wooOrderRepository.SetRefusedDepositAsync(order.OrderID,
                            DepositCodeGuard.Refused(order.MpesaDepositRef, websiteCode));
                        continue;
                    }

                    var orderId = await _wooOrderRepository.InsertAsync(order);

                    //We need to create contract using the orders and hope the Mpesa provided is valid
                    if (!string.IsNullOrEmpty(order.MpesaDepositRef))
                    {
                        var account = await _wooOrderRepository.GetAccountDetailsByMpesa(order.MpesaDepositRef);
                        if(account != null)
                        {
                            // Honour Assign Payments over the typed account.
                            account.AccountNo = await _wooOrderRepository.GetPaymentAccountNoAsync(order.MpesaDepositRef) ?? account.AccountNo;
                            // Only on the national ID on the application (DepositAccountRule),
                            // from a code no other customer's order carries (DepositCodeSharingRule).
                            var held = DepositCodeSharingRule.Blocks(
                                await _wooOrderProductRepository.GetOrdersWithDepositCodeAsync(order.MpesaDepositRef), order.OrderID, order.NationalId, account.AccountNo);
                            if (DepositAccountRule.Matches(order.NationalId, account.AccountNo) && !held)
                            {
                                await DoCreateContractInfo(order, account, RepaymentTerms.TermOrDefault(order.TermInMonths));
                            }
                        }
                    }
                    
                    
                    foreach (var product in order.Products)
                    {
                        product.OrderId = orderId;

                        await _wooOrderProductRepository.InsertAsync(product);
                    }

                    foreach (var imageDetail in order.ImagesMetadata)
                    {
                        await _wooOrderProductRepository.InsertImageDetailsAsync(orderId, imageDetail);
                    }

                    if(order.NextOfKin != null)
                    {
                        await _wooOrderProductRepository.InsertNextOfKinAsync(order.NextOfKin);
                    }

                    // Its own insert: the first next of kin's one skips an
                    // order that already has a next of kin, so the second
                    // was never saved.
                    if (order.NextOfKin2 != null && !string.IsNullOrWhiteSpace(order.NextOfKin2.Name))
                    {
                        await _wooOrderProductRepository.InsertNextOfKin2Async(order.NextOfKin2);
                    }

                    if (order.MetaData != null)
                    {
                        await _wooOrderProductRepository.InsertMetaDataAsync(order.MetaData);
                    }
                }
            }
            catch (Exception)
            {

                return 0;
            }

            return 1;
        }

        private async Task DoCreateContractInfo(WooOrder order, MpesaRecord account, decimal termsInMonths)
        {
            if (!int.TryParse(account.AccountNo, out var accountId))
            {
                return;
            }

            decimal dailyRate = 0;
            decimal deposit = 0;
            if (order.DailySalePrice != null)
            {
                dailyRate = (decimal)order.DailySalePrice;
                deposit = RepaymentTerms.SalesDeposit(order.TotalAmount, dailyRate, order.DepositAmount);
            }
            else
            {
                dailyRate = _calculatorService.CalculateDailyRate(order.TotalAmount);
                deposit = _calculatorService.CalculateDeposit(order.TotalAmount);
            }
                
            
            var contract = new ContractInfo()
            {
                ID = accountId,
                Deposit = deposit,
                Daily = dailyRate,
                Weekly = 0,//_calculatorService.CalculateWeekleyRate(dailyRate),
                Monthly = 0, //_calculatorService.CalculateMonthlyRate(dailyRate),
                RePaymentIntervals = "Daily",
                TotalCost = _calculatorService.CalculateTotalCost(dailyRate, deposit, termsInMonths),
                TotalLoan = _calculatorService.CalculateTotalLoan(dailyRate, termsInMonths),
                FirstName = order.FirstName ?? "",
                TermInMonths = termsInMonths,
                BuyingPrice = order.Products.FirstOrDefault(p => p.BuyingPrice != null)?.BuyingPrice
            };

            await _kosePaymentsRepository.AddContractAsync(contract);
        }
        public async Task<List<string>> CreateContractsForEligibleOrders()
        {
            var accountsNos = new List<string>();
            //Get All eligible orders
            var eligible = await _wooOrderProductRepository.GetContractEligibleOrders();

            foreach (var order in eligible)
            {
                if (string.IsNullOrEmpty(order.FirstName) || !await AutoContractAllowedAsync(order))
                {
                    continue;
                }
                if (await CreateContractSingle(order))
                {
                    accountsNos.Add(order.AccountNo);
                }
            }

            return accountsNos;
        }

        // See DepositCodeGuard: a received deposit code isn't replaced by one
        // that isn't, nor by another customer's payment.
        private async Task<string?> DepositCodeToSaveAsync(string? existing, string? incoming, string? nationalId)
        {
            if (DepositCodeGuard.Same(existing, incoming))
            {
                return incoming;
            }

            var existingReceived = !string.IsNullOrWhiteSpace(existing)
                && await _wooOrderRepository.GetAccountDetailsByMpesa(existing.Trim()) != null;
            var incomingAccount = string.IsNullOrWhiteSpace(incoming)
                ? null
                : await _wooOrderRepository.GetPaymentAccountNoAsync(incoming.Trim());
            var incomingReceived = incomingAccount != null;
            return DepositCodeGuard.CodeToSave(existing, incoming, existingReceived, incomingReceived,
                DepositAccountRule.Matches(nationalId, incomingAccount));
        }

        // As soon as an enrolment is approved: that order's contract, if it
        // qualifies (deposit received, device on the account). Otherwise
        // false, and the scheduled run picks it up once it does.
        public async Task<bool> CreateContractForOrderAsync(long orderId)
        {
            var order = await _wooOrderProductRepository.GetContractEligibleOrder(orderId);
            return order != null && !string.IsNullOrEmpty(order.FirstName) && await AutoContractAllowedAsync(order) && await CreateContractSingle(order);
        }

        // Automatic contracts only go on the national ID on the application
        // (DepositAccountRule), from a deposit code no other customer's
        // active order carries (DepositCodeSharingRule). An admin adding a
        // contract by hand (ContractController) calls CreateContractSingle
        // directly and isn't held to these.
        private async Task<bool> AutoContractAllowedAsync(ContractCreateDto order) =>
            DepositAccountRule.Matches(order.NationalId, order.AccountNo)
            && (string.IsNullOrWhiteSpace(order.MpesaDepositRef)
                || !DepositCodeSharingRule.Blocks(
                    await _wooOrderProductRepository.GetOrdersWithDepositCodeAsync(order.MpesaDepositRef), order.OrderId, order.NationalId, order.AccountNo));

        // As soon as a payment comes in or is assigned to an account: any
        // order of that account's that now qualifies.
        public async Task<List<string>> CreateContractsForAccountAsync(long accountNo)
        {
            var accountsNos = new List<string>();
            foreach (var order in await _wooOrderProductRepository.GetContractEligibleOrdersForAccount(accountNo))
            {
                if (!string.IsNullOrEmpty(order.FirstName) && await AutoContractAllowedAsync(order) && await CreateContractSingle(order))
                {
                    accountsNos.Add(order.AccountNo);
                }
            }

            return accountsNos;
        }

        // false = not created: the account isn't a number or has no device.
        public async Task<bool> CreateContractSingle(ContractCreateDto order)
        {
            if (!int.TryParse(order.AccountNo, out var accountId))
            {
                return false;
            }

            decimal dailyRate = 0;
            decimal deposit = 0;
            if (order.DailySalePrice != null)
            {
                dailyRate = (decimal)order.DailySalePrice;
                deposit = RepaymentTerms.SalesDeposit(order.TotalAmount, dailyRate, order.DepositAmount);
            }
            else 
            {
                deposit = _calculatorService.CalculateDeposit(order.TotalAmount);
                dailyRate = _calculatorService.CalculateDailyRate365(order.TotalAmount, deposit);
                
            }
            
            var contract = new ContractInfo()
            {
                ID = accountId,
                Deposit = deposit,
                Daily = dailyRate,
                Weekly = 0,
                Monthly = 0,
                RePaymentIntervals = "Daily",
                TotalCost = _calculatorService.CalculateTotalCost(dailyRate, deposit, order.TermInMonths),
                TotalLoan = _calculatorService.CalculateTotalLoan(dailyRate, order.TermInMonths),
                FirstName = order.FirstName,
                TotalAmount = order.TotalAmount,
                TermInMonths = order.TermInMonths,
                BuyingPrice = order.BuyingPrice
            };

            var contractId = await _kosePaymentsRepository.AddContractAsync(contract);
            if (contractId == 0)
            {
                return false;
            }

            // The account's open contract may be another order's, or older
            // than this order: never put this order on it (ContractLinkRule).
            if (!ContractLinkRule.MayLink(await _kosePaymentsRepository.GetOrdersOnContractAsync(contractId), order.OrderId,
                    await _kosePaymentsRepository.GetContractCreatedAsync(contractId), order.OrderCreated))
            {
                return false;
            }

            //Update the Orders with Contract Id 
            await _kosePaymentsRepository.UpdateOrderContract(order.OrderId, contractId);
            return true;
        }

        public async Task<List<int>> UpdateImagesAsync(long orderId, List<ImagesMetadata> imagesForUpdate)
        {
            var resultIds = new List<int>();
            foreach (var image in imagesForUpdate)
            {
                var insertedId = await _wooOrderProductRepository.InsertImageDetailsAsync(orderId, image);

                resultIds.Add(insertedId);
            }

            return resultIds;
        }

        public async Task UpdateNextOfKeen(long orderId, Contact nextOfKin)
        {
            if (nextOfKin != null)
            {
                await _wooOrderProductRepository.InsertNextOfKinAsync(nextOfKin);
            }
        }

        public async Task LogLastSyncDetails(DataSyncLog log)
        {
            await _syncLogsRepository.InsertAsync(log);
        }

        public async Task<SyncPaymentsLog?> GetLastTransactionDateAsync()
        {
            return await _syncLogsRepository.GetLastPaymentLog();
        }

        public async Task LogLastPaymentSyncDetails(SyncPaymentsLog log)
        {
            await _syncLogsRepository.InsertPaymentLogAsync(log);
        }

        public async Task<int> CreateKosePaymentAsync(MpesaRecord record)
        {
            return await _kosePaymentsRepository.InsertAsync(record);
        }

        public async Task<List<string>> CreateKoseBatchPaymentAsync(Dictionary<string, List<MpesaRecord>> records)
        {
            return await _kosePaymentsRepository.SaveToDatabaseAsync(records);
        }

        public async Task CreateDevicesToDatabaseAsync(List<Device> groupedRecords)
        {
            var newDeviceList = new List<Device>();
            foreach (var device in groupedRecords)
            {
                var deviceExists = await _kosePaymentsRepository.GetDeviceByAccountId(device.Id);
                if(deviceExists == null)
                {
                    newDeviceList.Add(device);
                }
            }

            if (newDeviceList.Any())
            {
                await _kosePaymentsRepository.SaveDevicesToDatabaseAsync(newDeviceList);
            }
            
        }

        public async Task CreateDeviceToDatabaseAsync(Device device)
        {
            await _kosePaymentsRepository.SaveDeviceToDatabaseAsync(device);
        }

        public async Task UpdateDevicesToDatabaseAsync(List<Device> groupedRecords)
        {
            await _kosePaymentsRepository.UpdateDevicesToDatabaseAsync(groupedRecords);
        }

        public async Task UpdateDeviceToDatabaseAsync(Device device)
        {
            await _kosePaymentsRepository.UpdateDeviceToDatabaseAsync(device);
        }

        public async Task<Device?> GetLatestDeviceId()
        {
            return await _syncLogsRepository.GetLatestDeviceAsync();
        }

        public async Task<Device?> GetDeviceById(long deviceId)
        {
            return await _syncLogsRepository.GetDeviceByIdAsync(deviceId);
        }

        #region sync Services

        public async Task<List<WooOrder>> SyncWooOrders()
        {
            // Start from last sync date or fallback to 3 days ago
            var iso8601UtcDate = DateTime.UtcNow.AddDays(-30).Date.ToString("yyyy-MM-ddTHH:mm:ssZ");

            var lastLog = await GetLastSycnLogDetails();
            if (lastLog != null)
            {
                var lastOrderDate = lastLog.LastOrderCreatedDate.AddDays(-3);
                iso8601UtcDate = lastOrderDate.ToString("yyyy-MM-ddTHH:mm:ssZ");
            }

            DateTime lastSyncDate = DateTime.UtcNow;
            var mappedOrders = new List<WooOrder>();
            int page = 1;
            string recordsToSync;

            do
            {
                // Fetch paginated data
                recordsToSync = await SecuredApiGetRequestStringResponse(iso8601UtcDate, page);

                if (!string.IsNullOrWhiteSpace(recordsToSync) && recordsToSync.Trim() != "[]")
                {
                    var values = JArray.Parse(recordsToSync);
                    if (values.Count > 0)
                    {
                        var lastItem = values.Last;
                        lastSyncDate = lastItem["date_modified"]?.Value<DateTime?>() ?? lastSyncDate;

                        foreach (var value in values)
                        {
                            var mappedFromJson = MapOrderFromWoo(value);
                            mappedOrders.Add(mappedFromJson);
                        }
                    }
                }

                page++;

            } while (!string.IsNullOrWhiteSpace(recordsToSync) && recordsToSync.Trim() != "[]");

            // Save orders if any were fetched
            if (mappedOrders.Any())
            {
                var createdId = await CreateOrderAsync(mappedOrders);

                if (createdId == 1)
                {
                    var log = new DataSyncLog
                    {
                        LastOrderCreatedDate = lastSyncDate,
                        Status = SyncStatus.Success,
                        SyncDate = DateTime.UtcNow,
                        Type = SyncType.Orders
                    };

                    await LogLastSyncDetails(log);
                }

                //foreach (var mappedOrder in mappedOrders)
                //{
                //    var orderId = await UpdateImagesAsync(mappedOrder.OrderID, mappedOrder.ImagesMetadata);

                //    Debug.WriteLine(orderId);
                //}
            }

            return mappedOrders;
        }

        public async Task<List<string>> SyncPayments()
        {
            var allPayments = await SecuredApiGetRequestStringResponse();

            if (string.IsNullOrEmpty(allPayments))
            {
                return null;
            }

            List<MpesaRecord>? records = JsonConvert.DeserializeObject<List<MpesaRecord>>(allPayments);

            if (records == null)
            {
                return null;
            }

            //With these records we need check the last transaction date.
            DateTime? lastSyncDate = null;
            var lastTransactionDate = await GetLastTransactionDateAsync();

            if (lastTransactionDate != null)
            {
                lastSyncDate = lastTransactionDate.LastPaymentDate;
            }
            Dictionary<string, List<MpesaRecord>>? grouped = new Dictionary<string, List<MpesaRecord>>();

            if (lastSyncDate == null)
            {
                grouped = records
                .GroupBy(r => r.AccountNo)
                .ToDictionary(g => g.Key, g => g.ToList());
            }
            else
            {
                grouped = records.Where(x => x.PaymentDateValue > lastSyncDate)
                .GroupBy(r => r.AccountNo)
                .ToDictionary(g => g.Key, g => g.ToList());
            }

            //Write the lot to db
            var addedRecords = await CreateKoseBatchPaymentAsync(grouped);

            var lastRecord = records.LastOrDefault();

            var logRecord = new SyncPaymentsLog()
            {
                LastPaymentDate = lastRecord.PaymentDateValue,
                LastPaymentId = lastRecord.Id

            };
            await LogLastPaymentSyncDetails(logRecord);

            return addedRecords;
        }

        public async Task<List<Device>> DeviceUnlockPull()
        {
            int? currentPage = 1;
            var currentDevices = new List<Device>();
            while (currentPage != null)
            {
                var result = await SecuredApiGetDeviceLockingRequestStringResponse((int)currentPage);

                var device = JsonConvert.DeserializeObject<LockDevices>(result);

                if (device != null && device.Devices != null)
                {
                    currentDevices.AddRange(device.Devices);
                    currentPage = device.NextPage;
                }
                else
                {
                    currentPage = null;
                }
            }


            var devicesToCreate = new List<Device>();
            var latestDeviceId = await GetLatestDeviceId();

            if (latestDeviceId != null)
            {
                devicesToCreate = currentDevices;
                if (devicesToCreate.Any())
                {
                    await CreateDevicesToDatabaseAsync(devicesToCreate);
                }
            }

            //Lets update them all
            await UpdateDevicesToDatabaseAsync(currentDevices);

            return devicesToCreate;
        }

        public async Task<Device?> DevicePullSearch(string searchTerm)
        {
            var currentDevice = new Device();
           
                var result = await SecuredApiGetDeviceLockingRequestStringResponse(searchTerm);

                var device = JsonConvert.DeserializeObject<LockDevices>(result);

            if (device != null && device.Devices != null)
            {
                currentDevice = device.Devices.FirstOrDefault();

                if(currentDevice != null)
                {
                    var existingDevice = await GetDeviceById(currentDevice.Id);
                    if (existingDevice != null) 
                    {
                        await UpdateDeviceToDatabaseAsync(existingDevice);

                        return existingDevice;
                    }

                    await CreateDeviceToDatabaseAsync(currentDevice);

                    return currentDevice;
                }
            }

            return null;
        }

        public async Task<WooOrder> OrderById(int orderId)
        {
            var order = await SecuredApiGetSingleOrderRequestStringResponse(orderId);
            var mappedOrder = new WooOrder();
            if (string.IsNullOrEmpty(order))
            {
                return mappedOrder;
            }

            if (!string.IsNullOrWhiteSpace(order) && order.Trim() != "[]")
            {
                var value = JToken.Parse(order);

                var mappedFromJson = MapOrderFromWoo(value);
                mappedOrder = mappedFromJson;
            }

            return mappedOrder;
        }

        public async Task<List<int>> SyncUpdateImagesWooOrders()
        {
            var updatedOrders = new List<int>();
            // Start from last sync date or fallback to 3 days ago
            var iso8601UtcDate = DateTime.UtcNow.AddDays(-7).Date.ToString("yyyy-MM-ddTHH:mm:ssZ");

            var mappedOrders = new List<WooOrder>();
            int page = 1;
            string recordsToSync;

            do
            {
                // Fetch paginated data
                recordsToSync = await SecuredApiGetRequestStringResponse(iso8601UtcDate, page);

                if (!string.IsNullOrWhiteSpace(recordsToSync) && recordsToSync.Trim() != "[]")
                {
                    var values = JArray.Parse(recordsToSync);
                    if (values.Count > 0)
                    {
                        foreach (var value in values)
                        {
                            var mappedFromJson = MapOrderFromWoo(value);
                            mappedOrders.Add(mappedFromJson);
                        }
                    }
                }

                page++;

            } while (!string.IsNullOrWhiteSpace(recordsToSync) && recordsToSync.Trim() != "[]");

            if (mappedOrders.Any())
            {
                foreach (var mappedOrder in mappedOrders)
                {
                    var orderId = await UpdateImagesAsync(mappedOrder.OrderID, mappedOrder.ImagesMetadata);

                    updatedOrders.AddRange(orderId);
                }
            }

            return updatedOrders;
        }

        public async Task<List<int>> SyncUpdateNextOfKinWooOrders()
        {
            var updatedOrders = new List<int>();
            // Start from last sync date or fallback to 3 days ago
            var iso8601UtcDate = DateTime.UtcNow.AddDays(-7).Date.ToString("yyyy-MM-ddTHH:mm:ssZ");

            var mappedOrders = new List<WooOrder>();
            int page = 1;
            string recordsToSync;

            do
            {
                // Fetch paginated data
                recordsToSync = await SecuredApiGetRequestStringResponse(iso8601UtcDate, page);

                if (!string.IsNullOrWhiteSpace(recordsToSync) && recordsToSync.Trim() != "[]")
                {
                    var values = JArray.Parse(recordsToSync);
                    if (values.Count > 0)
                    {
                        foreach (var value in values)
                        {
                            var mappedFromJson = MapOrderFromWoo(value);
                            mappedOrders.Add(mappedFromJson);
                        }
                    }
                }

                page++;

            } while (!string.IsNullOrWhiteSpace(recordsToSync) && recordsToSync.Trim() != "[]");

            if (mappedOrders.Any())
            {
                foreach (var mappedOrder in mappedOrders)
                {
                    await UpdateNextOfKeen(mappedOrder.OrderID, mappedOrder.NextOfKin);
                }
            }

            return updatedOrders;
        }
        #endregion

        private async Task<string> SecuredApiGetRequestStringResponse(string iso8601UtcDate, int page = 1)
        {
            var consumerKey = OrderSyncConsumerKey;
            var consumerSecret = OrderSyncConsumerSecret;
            var baseUrl = "https://ranalocredit.com/wp-json/wc/v3";
            var client = new HttpClient();
            var retries = 0;
            const int maxRetries = 5;

            while (retries < maxRetries)
            {
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                var authToken = Encoding.ASCII.GetBytes($"{consumerKey}:{consumerSecret}");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authToken));

                // var iso8601UtcDate = DateTime.UtcNow.AddDays(-3).ToString("yyyy-MM-ddTHH:mm:ssZ"); ;

                var queryParams = new Dictionary<string, string>
            {
                { "per_page", "10" },
                { "page", page.ToString() },
                { "consumer_key", consumerKey },
                { "consumer_secret", consumerSecret },
                { "modified_after", iso8601UtcDate },
                { "orderby", "modified" },
                { "order", "asc" }
            };

                var queryString = await new FormUrlEncodedContent(queryParams).ReadAsStringAsync();
                var urlWithParams = $"{baseUrl}/orders?{queryString}";

                client.DefaultRequestHeaders.Add("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
                client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.5");
                client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
                client.DefaultRequestHeaders.Add("Connection", "keep-alive");
                client.DefaultRequestHeaders.Add("Upgrade-Insecure-Requests", "1");
                client.DefaultRequestHeaders.Add("Cache-Control", "no-cache");


                var response = await client.GetAsync(urlWithParams);

                if (response.IsSuccessStatusCode)
                {
                    
                    var content = await response.Content.ReadAsStringAsync();
                    if (content.Trim() == "[]")
                    {
                        // Empty result set
                        return "";
                    }
                    return content;
                }

                if (response.StatusCode == (HttpStatusCode)429)
                {
                    var retryAfter = response.Headers.RetryAfter?.Delta?.TotalSeconds ?? Math.Pow(2, retries);
                    await Task.Delay(TimeSpan.FromSeconds(retryAfter));
                    retries++;
                    continue;
                }
                response.EnsureSuccessStatusCode();
            }

            return "";

        }

        private async Task<string> SecuredApiGetSingleOrderRequestStringResponse(int orderId)
        {
            var consumerKey = "ck_0090896477d37b5ce6e006eabd7f579aacb1a97f";
            var consumerSecret = "cs_2969d990e2967d37aab8078572ee30020417467f";
            var baseUrl = "https://ranalocredit.com/wp-json/wc/v3";
            var client = new HttpClient();
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            var authToken = Encoding.ASCII.GetBytes($"{consumerKey}:{consumerSecret}");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authToken));

            // var iso8601UtcDate = DateTime.UtcNow.AddDays(-3).ToString("yyyy-MM-ddTHH:mm:ssZ"); ;

            var urlWithParams = $"{baseUrl}/orders/{orderId}";


            var response = await client.GetAsync(urlWithParams);

            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            if (content.Trim() == "[]")
            {
                // Empty result set
                return "";
            }
            return content;
        }

        private async Task<string> SecuredApiGetDeviceLockingRequestStringResponse(int page = 1)
        {
            var consumerKey = "Token 8efccf09d4874f88ba2a62f5db8d8efc";
            var baseUrl = "https://app.nuovopay.com/dm/api/v1/devices.json";
            var client = new HttpClient();
            var authToken = Encoding.ASCII.GetBytes(consumerKey);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            client.DefaultRequestHeaders.Add("Authorization", consumerKey);
            // var iso8601UtcDate = DateTime.UtcNow.AddDays(-3).ToString("yyyy-MM-ddTHH:mm:ssZ"); ;

            var queryParams = new Dictionary<string, string>
            {
                { "page", page.ToString() }
            };

            var queryString = await new FormUrlEncodedContent(queryParams).ReadAsStringAsync();
            var urlWithParams = $"{baseUrl}?{queryString}";


            var response = await client.GetAsync(urlWithParams);

            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            if (content.Trim() == "[]")
            {
                // Empty result set
                return "";
            }
            return content;
        }

        private async Task<string> SecuredApiGetDeviceLockingRequestStringResponse(string searchText)
        {
            var consumerKey = "Token 8efccf09d4874f88ba2a62f5db8d8efc";
            var baseUrl = "https://app.nuovopay.com/dm/api/v1/devices.json";
            var client = new HttpClient();
            var authToken = Encoding.ASCII.GetBytes(consumerKey);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            client.DefaultRequestHeaders.Add("Authorization", consumerKey);
            // var iso8601UtcDate = DateTime.UtcNow.AddDays(-3).ToString("yyyy-MM-ddTHH:mm:ssZ"); ;

            var queryParams = new Dictionary<string, string>
            {
                { "search_string", searchText }
            };

            var queryString = await new FormUrlEncodedContent(queryParams).ReadAsStringAsync();
            var urlWithParams = $"{baseUrl}?{queryString}";


            var response = await client.GetAsync(urlWithParams);

            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            if (content.Trim() == "[]")
            {
                // Empty result set
                return "";
            }
            return content;
        }

        private async Task<string> SecuredApiGetRequestStringResponse()
        {
            var baseUrl = "https://kosewefarms.com/malipo/Payment_Verification_API.php";
            var retries = 0;
            const int maxRetries = 5;
            var client = new HttpClient();
            var error = "";
            while (retries < maxRetries)
            {
                var response = await client.GetAsync(baseUrl);

                if (response.IsSuccessStatusCode)
                    return await response.Content.ReadAsStringAsync();

                if (response.StatusCode == (HttpStatusCode)429)
                {
                    var retryAfter = response.Headers.RetryAfter?.Delta?.TotalSeconds ?? Math.Pow(2, retries);
                    await Task.Delay(TimeSpan.FromSeconds(retryAfter));
                    retries++;
                    continue;
                }

                response.EnsureSuccessStatusCode(); // throws for non-2xx
            }
            return "";
        }

        public static string GetMpesaGroup(List<MpesaRecord> records, string mpesaCode)
        {
            var match = records.FirstOrDefault(r => r.MpesaCode == mpesaCode);
            return match != null ? $"Group-{match.AccountNo}" : "Unknown Group";
        }
        // The dealer picked at checkout ("Select a Dealer"): order meta
        // dealer_code, the dealer's reference (7639 = Lunich). It used to be
        // read from billing_referral_code, a different field ("Mercy"), so the
        // dealer chosen was ignored (order 19922, 2026-10-21). That field is
        // only used now for orders with no dealer_code.
        public static string DealerRefFromWoo(JToken order)
        {
            var chosen = (order["meta_data"] as JArray)?
                .FirstOrDefault(m => m["key"]?.ToString() is "dealer_code" or "_dealer_code")?["value"]?.ToString()
                ?? order["billing"]?["dealer_code"]?.ToString();
            return !string.IsNullOrWhiteSpace(chosen)
                ? chosen.Trim()
                : order["billing"]?["billing_referral_code"]?.Value<string?>() ?? "";
        }

        private WooOrder MapOrderFromWoo(JToken value)
        {
            var products = MapOrderProducts(value);
            return new WooOrder
            {
                //Id = value.Value<int>(),
                OrderID = value["id"]?.Value<int?>() ?? 0,
                Status = value["status"]?.Value<string?>() ?? "",
                DateCreated = value["date_created"]?.Value<DateTime?>() ?? null,
                DateModified = value["date_modified"]?.Value<DateTime?>() ?? null,
                TotalAmount = value["total"]?.Value<decimal?>() ?? 0,
                CustomerId = value["customer_id"]?.Value<long?>() ?? 0,
                FirstName = value["billing"]?["first_name"]?.Value<string?>() ?? "",
                LastName = value["billing"]?["last_name"]?.Value<string?>() ?? "",
                Address1 = value["billing"]?["address_1"]?.Value<string?>() ?? "",
                Email = value["billing"]?["email"]?.Value<string?>() ?? "",
                Phone = value["billing"]?["phone"]?.Value<string?>() ?? "",
                IMEI = value["billing"]?["billing_imei"]?.Value<string?>() ?? "",
                NationalId = value["billing"]?["billing_identification"]?.Value<string?>() ?? "",
                DOB = value["billing"]?["billing_date_of_birth"]?.Value<string?>() ?? "",
                DealerRef = DealerRefFromWoo(value),
                CustPhone = value["identity_verification"]?["owners_phone"]?.Value<string?>() ?? "",
                CustEmail = value["billing"]?["billing_email_of_your_next_of_kin"]?.Value<string?>() ?? "",
                MpesaDepositRef = (value["identity_verification"]?["mpesa_deposit_reference"]?.Value<string?>() ?? value["meta_data"]?["mpesa_deposit_reference"]?.Value<string?>())?.Trim(),
                Products = products,
                ImagesMetadata = ExtractDocumentMetadata(value["meta_data"].ToString()),
                NextOfKin = ExtractNextKin(value["id"]?.Value<int?>() ?? 0, value["meta_data"].ToString()),
                NextOfKin2 = ExtractNextKin2(value["id"]?.Value<int?>() ?? 0, value["meta_data"].ToString()),
                MetaData = ExtractAllMetadata(value),
                DailySalePrice = products.Select(p => p.DailySalePrice).FirstOrDefault(p => p.HasValue),
                DeviceAmount = products.Select(p => p.DeviceAmount).FirstOrDefault(p => p.HasValue),
                TermInMonths = products.Select(p => p.TermInMonths).FirstOrDefault(p => p.HasValue),
                DepositAmount = products.Select(p => p.DepositAmount).FirstOrDefault(p => p.HasValue)
            };
        }

        private UserMetaData ExtractAllMetadata(JToken value)
        {
            var orderId = value["id"]?.Value<long?>();

            var metaDataJson = value["meta_data"]?.ToString();
            var metaData = metaDataJson != null
                ? JsonConvert.DeserializeObject<List<MetaDataEntry>>(metaDataJson)
                : new List<MetaDataEntry>();

            return new UserMetaData
            {
                Id = Guid.NewGuid(),
                OrderId = orderId ?? 0,
                MetaData = metaData
            };
        }

        private Contact ExtractNextKin(long orderId, string jsonString)
        {
            var metaDataEntries = JsonConvert.DeserializeObject<List<MetaDataEntry>>(jsonString);

            var metaDataList = new List<MetaDataEntry>();
            
                try
                {
                    return MapFromMetaData(orderId, metaDataEntries);
                }
                catch (JsonReaderException)
                {
                    // Handle bad JSON inside value field (e.g. a non-object value)
                    //continue;
                }

            return null;
        }

        private Contact ExtractNextKin2(long orderId, string jsonString)
        {
            var metaDataEntries = JsonConvert.DeserializeObject<List<MetaDataEntry>>(jsonString);

            var metaDataList = new List<MetaDataEntry>();

            try
            {
                return MapFromNextOfKin2MetaData(orderId, metaDataEntries);
            }
            catch (JsonReaderException)
            {
                // Handle bad JSON inside value field (e.g. a non-object value)
                //continue;
            }

            return null;
        }

        public static Contact MapFromMetaData(long orderId, IEnumerable<MetaDataEntry> metaDataEntries)
        {
            var targetKeys = new[] {
                "billing_next_of_kin",
                "billing_next_of_kin_contacts",
                "billing_email_of_your_next_of_kin",
                "billing_next_of_kin_address"
            };

            var lookup = metaDataEntries
                .Where(m => targetKeys.Contains(m.Key))
                .ToDictionary(m => m.Key, m => m.Value);

            return new Contact
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                Name = lookup.GetValueOrDefault("billing_next_of_kin", string.Empty),
                Phone = lookup.GetValueOrDefault("billing_next_of_kin_contacts", string.Empty),
                Email = lookup.GetValueOrDefault("billing_email_of_your_next_of_kin", string.Empty),
                Address = lookup.GetValueOrDefault("billing_next_of_kin_address", string.Empty),
                IdNumber = lookup.GetValueOrDefault("billing_next_of_kin_id_number", string.Empty)
            };
        }

        public static Contact MapFromNextOfKin2MetaData(long orderId, IEnumerable<MetaDataEntry> metaDataEntries)
        {
            var targetKeys = new[] {
                "billing_next_of_kin_2",
                "billing_next_of_kin_contacts_2",
                "billing_email_of_your_next_of_kin_2",
                "billing_next_of_kin_address_2"
            };

            var lookup = metaDataEntries
                .Where(m => targetKeys.Contains(m.Key))
                .ToDictionary(m => m.Key, m => m.Value);

            return new Contact
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                Name = lookup.GetValueOrDefault("billing_next_of_kin_2", string.Empty),
                Phone = lookup.GetValueOrDefault("billing_next_of_kin_contacts_2", string.Empty),
                Email = lookup.GetValueOrDefault("billing_email_of_your_next_of_kin_2", string.Empty),
                Address = lookup.GetValueOrDefault("billing_next_of_kin_address_2", string.Empty),
                IdNumber = lookup.GetValueOrDefault("billing_next_of_kin_id_number_2", string.Empty)
            };
        }

        public static List<ImagesMetadata> ExtractDocumentMetadata(string jsonString)
        {
            var targetKeys = new[] {
                "national_id_front",
                "national_id_back",
                "photo_of_locked_phone",
                "photo_of_applicant",
                "photo_of_locked_device",
                "next_of_kin_1_national_id_front",
                "next_of_kin_1_national_id_back",
                "next_of_kin_2_national_id_front",
                "next_of_kin_2_national_id_back"
            };

            try
            {
                var metaDataEntries = JsonConvert.DeserializeObject<List<MetaDataEntry>>(jsonString);

                var results = new List<ImagesMetadata>();

                foreach (var entry in metaDataEntries)
                {
                    if (!targetKeys.Contains(entry.Key))
                        continue;

                    if (string.IsNullOrWhiteSpace(entry.Value) || !entry.Value.TrimStart().StartsWith("{"))
                        continue;

                    try
                    {
                        var parsedValue = JObject.Parse(entry.Value);

                        foreach (var prop in parsedValue.Properties())
                        {
                            var fileInfo = prop.Value.ToObject<JObject>();

                            results.Add(new ImagesMetadata
                            {
                                Id = entry.Id,
                                Key = entry.Key,
                                FileName = prop.Name,
                                Url = fileInfo["url"]?.ToString(),
                                File = fileInfo["file"]?.ToString(),
                                Type = fileInfo["type"]?.ToString(),
                                Size = fileInfo["size"]?.ToObject<int>() ?? 0
                            });
                        }
                    }
                    catch (JsonReaderException)
                    {
                        // Handle bad JSON inside value field (e.g. a non-object value)
                        continue;
                    }
                }

                return results;
            }
            catch (Exception)
            {
                var foo = jsonString;
                throw;
            }
            
        }

        // Current WooCommerce "Cost of goods" (built-in Cost of Goods Sold)
        // for each product, fetched in batches of 100. Variable products
        // keep the cost on each variation, so their variations are returned
        // with their attribute options (e.g. "8GB", "256GB") for matching.
        public async Task<List<WooProductCost>> GetProductCostsAsync(IEnumerable<long> productIds)
        {
            var results = new List<WooProductCost>();
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");

            foreach (var batch in productIds.Where(id => id > 0).Distinct().Chunk(100))
            {
                var products = JArray.Parse(await WooGetAsync(client, "products", new Dictionary<string, string>
                {
                    { "include", string.Join(",", batch) },
                    { "per_page", "100" },
                }));

                foreach (var product in products)
                {
                    var productId = product["id"]!.Value<long>();
                    results.Add(new WooProductCost
                    {
                        ProductId = productId,
                        Name = product["name"]?.ToString() ?? "",
                        Cost = ReadDefinedCost(product),
                    });

                    if (product["type"]?.ToString() != "variable")
                    {
                        continue;
                    }

                    var variations = JArray.Parse(await WooGetAsync(client, $"products/{productId}/variations", new Dictionary<string, string>
                    {
                        { "per_page", "100" },
                    }));
                    foreach (var variation in variations)
                    {
                        results.Add(new WooProductCost
                        {
                            ProductId = productId,
                            VariationId = variation["id"]!.Value<long>(),
                            Name = product["name"]?.ToString() ?? "",
                            Attributes = (variation["attributes"] as JArray ?? new JArray())
                                .Select(a => a["option"]?.ToString() ?? "")
                                .Where(o => o != "")
                                .ToList(),
                            Cost = ReadDefinedCost(variation),
                        });
                    }
                }
            }

            return results;
        }

        private static decimal? ReadDefinedCost(JToken productOrVariation)
        {
            var token = productOrVariation["cost_of_goods_sold"]?["total_value"];
            return token != null && token.Type != JTokenType.Null
                   && decimal.TryParse(token.ToString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var cost)
                   && cost > 0
                ? cost
                : null;
        }

        private static async Task<string> WooGetAsync(HttpClient client, string path, Dictionary<string, string> query)
        {
            query["consumer_key"] = OrderSyncConsumerKey;
            query["consumer_secret"] = OrderSyncConsumerSecret;
            var queryString = await new FormUrlEncodedContent(query).ReadAsStringAsync();
            var response = await client.GetAsync($"{WooApiBaseUrl}/{path}?{queryString}");
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        // WooCommerce's built-in Cost of Goods Sold (the product's "Cost of
        // goods" field) is exposed on each order line item as
        // cost_of_goods_sold.value -- the line total, i.e. unit cost x
        // quantity. Returns the unit cost, or null when the order was placed
        // before a cost was set (or the feature was off).
        private static decimal? ReadCostOfGoods(JToken item)
        {
            var token = item["cost_of_goods_sold"]?["value"]
                        ?? item["meta_data"]?.FirstOrDefault(x => x["key"]?.ToString() == "_cogs_value")?["value"];

            if (token == null || token.Type == JTokenType.Null
                || !decimal.TryParse(token.ToString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var lineCost)
                || lineCost <= 0)
            {
                return null;
            }

            var quantity = item["quantity"]?.Value<int?>() ?? 1;
            return Math.Round(quantity > 1 ? lineCost / quantity : lineCost, 2);
        }

        internal static List<OrderProduct> MapOrderProducts(JToken value)
        {
            var products = new List<OrderProduct>();
            var jarray = value["line_items"] as JArray ?? new JArray(); ;

            foreach (var item in jarray)
            {
                var productToAdd = new OrderProduct()
                {
                    //OrderId = orderId,
                    ProductName = item["name"]?.Value<string?>() ?? "",
                    ProductColor = item["meta_data"]?.FirstOrDefault(x => x["display_key"]?.ToString() == "Color")?["display_value"]?.ToString(),
                    ProductStorage = item["meta_data"]?.FirstOrDefault(x => x["display_key"]?.ToString() == "Storage")?["display_value"]?.ToString(),
                    ProductRam = item["meta_data"]?.FirstOrDefault(x => x["display_key"]?.ToString() == "RAM")?["display_value"]?.ToString(),
                    Quantity = item["quantity"]?.Value<int?>() ?? 0,
                    ProductId = item["product_id"]?.Value<long?>() ?? 0,
                    Sku = item["sku"]?.Value<string?>() ?? "",
                    BuyingPrice = ReadCostOfGoods(item),
                    TermInMonths = RepaymentTerms.ReadTerm(item),
                    DepositAmount = RepaymentTerms.ReadDecimalMeta(item, "_rc_deposit")
                };

                // WooCommerce's figures always come first (agreed 2026-10-14):
                // the contract takes the daily rate, deposit and total the
                // website quoted. The deposit formula is only a fallback for
                // old orders the website didn't price.
                {
                    var checkSaleDaily = item["meta_data"]?.FirstOrDefault(x => x["display_key"]?.ToString() == "_rc_daily")?["display_value"]?.Value<decimal>();
                    var deviceAmount = item["meta_data"]?.FirstOrDefault(x => x["display_key"]?.ToString() == "_rc_line_total")?["display_value"]?.Value<decimal>();
                    if (checkSaleDaily != null)
                    {
                        productToAdd.DailySalePrice = checkSaleDaily;
                        productToAdd.DeviceAmount = deviceAmount;
                    }
                }

                products.Add(productToAdd);
            }

            return products;
        }

        public async Task<List<int>> SyncUpdateMetaDataWooOrders()
        {
            var updatedOrders = new List<int>();
            // Start from last sync date or fallback to 3 days ago
            var iso8601UtcDate = DateTime.UtcNow.AddDays(-7).Date.ToString("yyyy-MM-ddTHH:mm:ssZ");

            var mappedOrders = new List<WooOrder>();
            int page = 1;
            string recordsToSync;

            do
            {
                // Fetch paginated data
                recordsToSync = await SecuredApiGetRequestStringResponse(iso8601UtcDate, page);

                if (!string.IsNullOrWhiteSpace(recordsToSync) && recordsToSync.Trim() != "[]")
                {
                    var values = JArray.Parse(recordsToSync);
                    if (values.Count > 0)
                    {
                        foreach (var value in values)
                        {
                            var mappedFromJson = MapOrderFromWoo(value);
                            mappedOrders.Add(mappedFromJson);
                        }
                    }
                }

                page++;

            } while (!string.IsNullOrWhiteSpace(recordsToSync) && recordsToSync.Trim() != "[]");

            if (mappedOrders.Any())
            {
                foreach (var mappedOrder in mappedOrders)
                {
                    await UpdateMatadata(mappedOrder.OrderID, mappedOrder.MetaData);
                }
            }

            return updatedOrders;
        }

        private async Task UpdateMatadata(long orderID, UserMetaData? metaData)
        {
            if (metaData != null)
            {
                await _wooOrderProductRepository.InsertMetaDataAsync(metaData);
            }
        }
    }
}
