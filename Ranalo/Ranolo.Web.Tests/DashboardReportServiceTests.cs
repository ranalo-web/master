using Ranalo.DataStore;
using Ranalo.Models;

namespace Ranolo.Web.Tests
{
    // Fake repository standing in for the DB-backed DashboardReportRepository so
    // these tests exercise DashboardReportService's mapping/fallback logic
    // without needing SQL Server (the rollup tables aren't applied anywhere
    // reachable from this test run yet -- see Database/Dashboard/001_create_dashboard_tables.sql).
    public class FakeDashboardReportRepository : IDashboardReportRepository
    {
        public DashboardSnapshotRow? SnapshotToReturn { get; set; }
        public List<DashboardMonthlyTrendPoint> TrendToReturn { get; set; } = new();
        public Dictionary<string, List<DashboardWatchlistEntryRow>> WatchlistsToReturn { get; set; } = new();
        public Dictionary<string, List<DashboardPerformanceEntryRow>> PerformanceToReturn { get; set; } = new();
        public List<DashboardDeviceStockRow> DeviceStockToReturn { get; set; } = new();
        public List<DashboardCompletedContractRow> CompletedContractsToReturn { get; set; } = new();
        public List<DashboardKpiRollupRow> KpiRollupToReturn { get; set; } = new();
        public List<DashboardPortfolioRollupRow> PortfolioRollupToReturn { get; set; } = new();
        public List<DashboardCommissionRollupRow> CommissionRollupToReturn { get; set; } = new();
        public string? DealerNameToReturn { get; set; }
        public DashboardRevenuePeriodRow RevenuePeriodToReturn { get; set; } = new();
        public DashboardLockClassificationRow LockClassificationToReturn { get; set; } = new();
        public Dictionary<string, DashboardLockClassificationRow> DeviceLockClassificationToReturn { get; set; } = new();
        public DashboardArrearsClassificationRow ArrearsClassificationToReturn { get; set; } = new();
        public decimal CommissionPaidForPeriodToReturn { get; set; }
        public decimal DealerCommissionPaidForPeriodToReturn { get; set; }
        public List<DashboardAccountDetailRow> AccountDetailsToReturn { get; set; } = new();
        public List<(DashboardScope Scope, int? CommissionAccountCount, decimal? CommissionWithheldForArrears)> UpsertedCommissionAccountStats { get; } = new();
        public List<(DashboardScope Scope, int? DealerCommissionAccountCount)> UpsertedDealerCommissionAccountCounts { get; } = new();
        public List<(DashboardScope Scope, decimal? RevenueThisMonth, decimal? RevenueGrowthPct, int? NewThisMonth, int? TotalAccounts)> UpsertedSnapshots { get; } = new();
        public List<(DashboardScope Scope, decimal? GoodPct, decimal? SlowPct, decimal? ArrearsPct, decimal? NonPayingPct, decimal? ArrearsTotal, decimal? ArrearsChangePct, int? InDefault, decimal? DefaultRatePct, decimal? ActivePct)> UpsertedPortfolios { get; } = new();
        public List<(DashboardScope Scope, decimal? CommissionReceived, decimal? CommissionPaidToAgents, decimal? CommissionOutstanding)> UpsertedCommissions { get; } = new();

        public Task<DashboardSnapshotRow?> GetSnapshotAsync(DashboardScope scope) => Task.FromResult(SnapshotToReturn);

        public Task<string?> GetDealerNameAsync(int dealerId) => Task.FromResult(DealerNameToReturn);

        public Task<DashboardRevenuePeriodRow> GetDealerRevenueForPeriodAsync(
            int? dealerId, DateTime periodStart, DateTime periodEndExclusive, DateTime priorPeriodStart, DateTime priorPeriodEndExclusive, int? agentUserId = null) =>
            Task.FromResult(RevenuePeriodToReturn);

        public Task<DashboardLockClassificationRow> GetDealerLockClassificationAsync(int? dealerId, int? agentUserId = null) =>
            Task.FromResult(LockClassificationToReturn);

        public Task<Dictionary<string, DashboardLockClassificationRow>> GetDealerDeviceLockClassificationAsync(int dealerId) =>
            Task.FromResult(DeviceLockClassificationToReturn);

        public Task<DashboardArrearsClassificationRow> GetDealerArrearsClassificationAsync(int? dealerId, int? agentUserId = null) =>
            Task.FromResult(ArrearsClassificationToReturn);

        public Task<decimal> GetDealerAgentCommissionPaidForPeriodAsync(int? dealerId, DateTime periodStart, DateTime periodEndExclusive, int? agentUserId = null) =>
            Task.FromResult(CommissionPaidForPeriodToReturn);

        public Task<List<DashboardAccountDetailRow>> GetDealerAccountDetailsAsync(int? dealerId, int? agentUserId = null) =>
            Task.FromResult(AccountDetailsToReturn);

        public (int Count, int OldestPendingDays) OrdersAwaitingApprovalSummaryToReturn { get; set; } = (0, 0);

        public Task<(int Count, int OldestPendingDays)> GetOrdersAwaitingApprovalSummaryAsync() =>
            Task.FromResult(OrdersAwaitingApprovalSummaryToReturn);

        public Task UpsertCommissionAccountStatsAsync(DashboardScope scope, int? commissionAccountCount, decimal? commissionWithheldForArrears)
        {
            UpsertedCommissionAccountStats.Add((scope, commissionAccountCount, commissionWithheldForArrears));
            return Task.CompletedTask;
        }

        public Task UpsertDealerCommissionAccountCountAsync(DashboardScope scope, int? dealerCommissionAccountCount)
        {
            UpsertedDealerCommissionAccountCounts.Add((scope, dealerCommissionAccountCount));
            return Task.CompletedTask;
        }

        public List<(DashboardScope Scope, int? DealerCommissionMissingCostCount, decimal? DealerCommissionWithheldForArrears)> UpsertedDealerCommissionCostFlags { get; } = new();

        public Task UpsertDealerCommissionCostFlagsAsync(DashboardScope scope, int? dealerCommissionMissingCostCount, decimal? dealerCommissionWithheldForArrears)
        {
            UpsertedDealerCommissionCostFlags.Add((scope, dealerCommissionMissingCostCount, dealerCommissionWithheldForArrears));
            return Task.CompletedTask;
        }

        public Task<decimal> GetDealerCommissionPaidForPeriodAsync(int? dealerId, DateTime periodStart, DateTime periodEndExclusive) =>
            Task.FromResult(DealerCommissionPaidForPeriodToReturn);

        public Task<List<DashboardMonthlyTrendPoint>> GetMonthlyTrendAsync(DashboardScope scope, int months = 8) =>
            Task.FromResult(TrendToReturn);

        public Task<List<DashboardWatchlistEntryRow>> GetWatchlistAsync(DashboardScope scope, string watchlistType, int take = 20) =>
            Task.FromResult(WatchlistsToReturn.TryGetValue(watchlistType, out var rows) ? rows : new List<DashboardWatchlistEntryRow>());

        public Task<List<DashboardPerformanceEntryRow>> GetPerformanceAsync(DashboardScope scope, string entryType, int take = 20) =>
            Task.FromResult(PerformanceToReturn.TryGetValue(entryType, out var rows) ? rows : new List<DashboardPerformanceEntryRow>());

        public Task<List<DashboardDeviceStockRow>> GetDeviceStockAsync(DashboardScope scope, int take = 20) =>
            Task.FromResult(DeviceStockToReturn);

        public Task<List<DashboardCompletedContractRow>> GetCompletedContractsAsync(DashboardScope scope, int take = 20) =>
            Task.FromResult(CompletedContractsToReturn);

        public Task<List<DashboardKpiRollupRow>> ComputeKpiRollupAsync() => Task.FromResult(KpiRollupToReturn);

        public List<DashboardDealerRevenueRow> RevenueByDealerToReturn { get; set; } = new();

        public Task<List<DashboardDealerRevenueRow>> GetRevenueThisMonthByDealerAsync() => Task.FromResult(RevenueByDealerToReturn);

        public List<DashboardDealerCommissionRow> CommissionByDealerToReturn { get; set; } = new();

        public Task<List<DashboardDealerCommissionRow>> GetDealerCommissionPaidThisMonthByDealerAsync() => Task.FromResult(CommissionByDealerToReturn);

        public List<DashboardMonthAmountRow> RevenueByMonthToReturn { get; set; } = new();
        public List<DashboardMonthAmountRow> CommissionsByMonthToReturn { get; set; } = new();
        public decimal AllTimeRevenueToReturn { get; set; }
        public decimal AllTimeCommissionsPaidToReturn { get; set; }
        public (decimal DealerOutstanding, decimal AgentOutstanding) CommissionsOutstandingToReturn { get; set; }

        public Task<List<DashboardMonthAmountRow>> GetRevenueByMonthAsync(int months, DateTime? lastMonth = null) => Task.FromResult(RevenueByMonthToReturn);
        public Task<List<DashboardMonthAmountRow>> GetCommissionsPaidByMonthAsync(int months, DateTime? lastMonth = null) => Task.FromResult(CommissionsByMonthToReturn);
        public Task<decimal> GetAllTimeRevenueAsync() => Task.FromResult(AllTimeRevenueToReturn);
        public Task<decimal> GetAllTimeCommissionsPaidAsync() => Task.FromResult(AllTimeCommissionsPaidToReturn);
        // Revenue for a date window: RevenueForPeriod when a test sets it,
        // otherwise the per-dealer revenue rows summed.
        public Func<DateTime?, DateTime?, decimal>? RevenueForPeriod { get; set; }
        public Task<decimal> GetRevenueForPeriodAsync(DateTime? fromDate, DateTime? toDateExclusive) =>
            Task.FromResult(RevenueForPeriod?.Invoke(fromDate, toDateExclusive) ?? RevenueByDealerToReturn.Sum(r => r.RevenueThisMonth));
        public Task<decimal> GetCommissionsPaidForPeriodAsync(DateTime? fromDate, DateTime? toDateExclusive) => Task.FromResult(CommissionByDealerToReturn.Sum(c => c.CommissionPaidThisMonth));
        public List<DashboardDeviceCostRow> DeviceCostsToReturn { get; set; } = new();
        public Task<List<DashboardDeviceCostRow>> GetDeviceCostsAsync() => Task.FromResult(DeviceCostsToReturn);
        public List<ContractLossCostRow> LossCostsToReturn { get; set; } = new();
        public Task<List<ContractLossCostRow>> GetContractLossCostsAsync() => Task.FromResult(LossCostsToReturn);
        public Task<(decimal DealerOutstanding, decimal AgentOutstanding)> GetTotalCommissionsOutstandingAsync() => Task.FromResult(CommissionsOutstandingToReturn);

        public Task UpsertSnapshotKpiAsync(DashboardScope scope, decimal? revenueThisMonth, decimal? revenueGrowthPct, int? newThisMonth, int? totalAccounts)
        {
            UpsertedSnapshots.Add((scope, revenueThisMonth, revenueGrowthPct, newThisMonth, totalAccounts));
            return Task.CompletedTask;
        }

        public Task<List<DashboardPortfolioRollupRow>> ComputePortfolioClassificationRollupAsync() => Task.FromResult(PortfolioRollupToReturn);

        public Task UpsertSnapshotPortfolioAsync(
            DashboardScope scope,
            decimal? portfolioGoodPct,
            decimal? portfolioSlowPct,
            decimal? portfolioArrearsPct,
            decimal? portfolioNonPayingPct,
            decimal? arrearsTotal,
            decimal? arrearsChangePct,
            int? inDefault,
            decimal? defaultRatePct,
            decimal? activePct)
        {
            UpsertedPortfolios.Add((scope, portfolioGoodPct, portfolioSlowPct, portfolioArrearsPct, portfolioNonPayingPct, arrearsTotal, arrearsChangePct, inDefault, defaultRatePct, activePct));
            return Task.CompletedTask;
        }

        public int RefreshCompletedContractsCallCount { get; private set; }

        public Task<int> RefreshCompletedContractsAsync(int topNPerScope = 20)
        {
            RefreshCompletedContractsCallCount++;
            return Task.FromResult(CompletedContractsToReturn.Count);
        }

        public int RefreshDeviceStockCallCount { get; private set; }

        public Task<int> RefreshDeviceStockAsync(int topNPerScope = 20)
        {
            RefreshDeviceStockCallCount++;
            return Task.FromResult(DeviceStockToReturn.Count);
        }

        public Task<List<DashboardCommissionRollupRow>> ComputeCommissionSnapshotRollupAsync() => Task.FromResult(CommissionRollupToReturn);

        public (decimal CommissionOutstanding, int CommissionAccountCount, decimal CommissionWithheldForArrears) AgentCommissionSummaryToReturn { get; set; } = (0m, 0, 0m);

        public Task<(decimal CommissionOutstanding, int CommissionAccountCount, decimal CommissionWithheldForArrears)> GetAgentCommissionSummaryAsync(int dealerId, int agentUserId) =>
            Task.FromResult(AgentCommissionSummaryToReturn);

        public (decimal CommissionPaidLifetime, int BonusEarnedAccountCount, int BonusAtRiskAccountCount, int BonusUpcomingAccountCount) AgentBonusTrackerToReturn { get; set; } = (0m, 0, 0, 0);

        public Task<(decimal CommissionPaidLifetime, int BonusEarnedAccountCount, int BonusAtRiskAccountCount, int BonusUpcomingAccountCount)> GetAgentBonusTrackerAsync(int dealerId, int agentUserId) =>
            Task.FromResult(AgentBonusTrackerToReturn);

        public Task UpsertSnapshotCommissionAsync(DashboardScope scope, decimal? commissionReceived, decimal? commissionPaidToAgents, decimal? commissionOutstanding)
        {
            UpsertedCommissions.Add((scope, commissionReceived, commissionPaidToAgents, commissionOutstanding));
            return Task.CompletedTask;
        }

        public List<(DashboardScope Scope, decimal? DealerCommissionOutstanding)> UpsertedDealerCommissionOutstanding { get; } = new();

        public Task UpsertDealerCommissionOutstandingAsync(DashboardScope scope, decimal? dealerCommissionOutstanding)
        {
            UpsertedDealerCommissionOutstanding.Add((scope, dealerCommissionOutstanding));
            return Task.CompletedTask;
        }

        public List<DashboardAccountCommissionRow> AccountCommissionsToReturn { get; set; } = new();

        public Task<List<DashboardAccountCommissionRow>> GetAccountCommissionsAsync(int? dealerId, int? agentUserId = null) =>
            Task.FromResult(AccountCommissionsToReturn);

        public List<CommissionAccount> CommissionAccountsToReturn { get; set; } = new();

        public Task<List<CommissionAccount>> GetCommissionAccountsAsync(int? dealerId, int? agentUserId = null, bool live = false) =>
            Task.FromResult(CommissionAccountsToReturn);

        public Task<DateTime> RefreshCommissionSnapshotAsync() => Task.FromResult(DateTime.UtcNow);

        public Task<Dictionary<long, Ranalo.Services.CollectionTerms>> GetCollectionTermsAsync() =>
            Task.FromResult(new Dictionary<long, Ranalo.Services.CollectionTerms>());
    }

    // Fake standing in for the DB-backed OperatingExpenseRepository, same
    // reasoning as FakeDashboardReportRepository above.
    public class FakeOperatingExpenseRepository : IOperatingExpenseRepository
    {
        public (List<OperatingExpense> Expenses, int TotalRecords, decimal MonthTotal) PagedToReturn { get; set; } = (new(), 0, 0);
        public List<OperatingExpenseMonthlyTotal> MonthlyTotalsToReturn { get; set; } = new();

        public Task<(List<OperatingExpense> Expenses, int TotalRecords, decimal MonthTotal)> GetPagedAsync(
            DateTime monthStart, DateTime monthEndExclusive, int page, int pageSize) => Task.FromResult(PagedToReturn);

        public Task AddAsync(DateTime expenseDate, string category, string? description, decimal amount, int addedByUserId) =>
            Task.CompletedTask;

        public Task<bool> RemoveAsync(int id, int removedByUserId) => Task.FromResult(true);

        public Task<decimal> GetTotalAsync(DateTime? fromDate, DateTime? toDateExclusive) => Task.FromResult(PagedToReturn.MonthTotal);

        public Task<List<OperatingExpenseMonthlyTotal>> GetMonthlyTotalsAsync(int months, DateTime? lastMonth = null) => Task.FromResult(MonthlyTotalsToReturn);
    }

    public class DashboardReportServiceTests
    {
        [Test]
        public async Task GetDealerDashboardAsync_WithNoRollupRow_FallsBackToZeroNotSampleData()
        {
            // A dealer with no rollup data yet should see 0s/empty lists, not
            // a fabricated business making KES 412,300/month -- see
            // GetDealerDashboardAsync's comment on why the base model
            // changed from DealerDashboardSampleData.Build() to a bare
            // DealerDashboardViewModel().
            var fakeRepo = new FakeDashboardReportRepository(); // no snapshot, no trend
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            Assert.That(result.RevenueThisMonth, Is.EqualTo(0m));
            Assert.That(result.TotalAccounts, Is.EqualTo(0));
            Assert.That(result.GrowthMonths, Is.Empty);
            Assert.That(result.RevenueByMonth, Is.Empty);
            Assert.That(result.NonPayers, Is.Empty);
            Assert.That(result.CommissionReceived, Is.EqualTo(0m));
        }

        [Test]
        public async Task GetDealerDashboardAsync_WithRollupRow_OverlaysKpiAndTrendOnly()
        {
            var fakeRepo = new FakeDashboardReportRepository
            {
                RevenuePeriodToReturn = new DashboardRevenuePeriodRow { RevenueThisPeriod = 640m },
                SnapshotToReturn = new DashboardSnapshotRow
                {
                    DealerId = 42,
                    RevenueThisMonth = 999_000m,
                    TotalAccounts = 321,
                    ActivePct = 88.5m,
                    // Deliberately different from ArrearsClassificationToReturn
                    // below -- ArrearsTotal is no longer snapshot-sourced for
                    // the Dealer scope (see GetDealerArrearsClassificationAsync),
                    // this proves the live value wins, not this one.
                    ArrearsTotal = 5_000m,
                },
                ArrearsClassificationToReturn = new DashboardArrearsClassificationRow { TrueArrearsTotal = 1_200m },
                TrendToReturn = new List<DashboardMonthlyTrendPoint>
                {
                    new() { YearMonth = "2026-07", Revenue = 100m, AccountsCount = 10 },
                    new() { YearMonth = "2026-08", Revenue = 200m, AccountsCount = 20 },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            // Revenue and total accounts are live now (period query / account
            // rows), not the day-old snapshot.
            Assert.That(result.RevenueThisMonth, Is.EqualTo(640m));
            Assert.That(result.TotalAccounts, Is.EqualTo(0));
            Assert.That(result.ActivePct, Is.EqualTo(88.5m));
            Assert.That(result.ArrearsTotal, Is.EqualTo(1_200m));

            // AvgPerAccount is derived from the live RevenueThisMonth/TotalAccounts (0 accounts here).
            Assert.That(result.AvgPerAccount, Is.EqualTo(0m));
            // Fields the snapshot row leaves unset (null) fall back to 0, not
            // sample data -- this is what makes partial refresh job coverage
            // safe.
            Assert.That(result.BadDebtThisMonth, Is.EqualTo(0m));
            Assert.That(result.GrowthMonths, Is.EqualTo(new List<string> { "Jul", "Aug" }));
            Assert.That(result.RevenueByMonth, Is.EqualTo(new List<decimal> { 100m, 200m }));
            Assert.That(result.AccountsByMonth, Is.EqualTo(new List<int> { 10, 20 }));

            // Sections not yet wired should be empty, not sample data.
            Assert.That(result.NonPayers, Is.Empty);
            Assert.That(result.DeviceStock, Is.Empty);
        }

        [Test]
        public async Task GetDealerDashboardAsync_WithAccountDetailRows_ClassifiesIntoWatchlistsAndAgentPerformance()
        {
            // Non-Payers/Slow-Payers/Good-Payers and Agent Performance are no
            // longer rollup-backed (GetWatchlistAsync/GetPerformanceAsync(Agent)
            // -- see ScheduledDashboardRollup's class comment on why) -- they're
            // built live from GetDealerAccountDetailsAsync using the same
            // Good(<=0)/Slow(1-7)/Arrears(>7 days past lock) split as the
            // Paying-vs-Non-Paying top card.
            var now = DateTime.Now;
            var fakeRepo = new FakeDashboardReportRepository
            {
                AccountDetailsToReturn = new()
                {
                    new()
                    {
                        AccountId = 1, CustomerName = "Non Payer", AssignedAgentId = 7, AgentName = "Test Agent",
                        NextLockDateRaw = now.AddDays(-30).ToString("yyyy-MM-dd HH:mm:ss"),
                    },
                    new()
                    {
                        AccountId = 2, CustomerName = "Slow Payer", AssignedAgentId = 7, AgentName = "Test Agent",
                        NextLockDateRaw = now.AddDays(-3).ToString("yyyy-MM-dd HH:mm:ss"),
                    },
                    new()
                    {
                        AccountId = 3, CustomerName = "Good Payer", AssignedAgentId = 7, AgentName = "Test Agent",
                        NextLockDateRaw = now.AddDays(30).ToString("yyyy-MM-dd HH:mm:ss"),
                    },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            Assert.That(result.NonPayers, Has.Count.EqualTo(1));
            Assert.That(result.NonPayers[0].CustomerName, Is.EqualTo("Non Payer"));
            Assert.That(result.NonPayers[0].Detail, Does.Contain("days overdue"));

            Assert.That(result.SlowPayers, Has.Count.EqualTo(1));
            Assert.That(result.SlowPayers[0].CustomerName, Is.EqualTo("Slow Payer"));

            Assert.That(result.GoodPayers, Has.Count.EqualTo(1));
            Assert.That(result.GoodPayers[0].CustomerName, Is.EqualTo("Good Payer"));

            // Agent Performance groups all three accounts under their shared
            // AssignedAgentId: ActivePct excludes the Slow account from its
            // denominator (Good/(Good+Arrears) = 1/2), PctOfTarget includes
            // it (whole book not in default = 2/3).
            Assert.That(result.AgentPerformance, Has.Count.EqualTo(1));
            Assert.That(result.AgentPerformance[0].AgentName, Is.EqualTo("Test Agent"));
            Assert.That(result.AgentPerformance[0].Accounts, Is.EqualTo(3));
            Assert.That(result.AgentPerformance[0].ActivePct, Is.EqualTo(50m));
            Assert.That(result.AgentPerformance[0].PctOfTarget, Is.EqualTo(66.7m));
        }

        [Test]
        public async Task GetDealerDashboardAsync_WithNoAccountDetailRows_WatchlistsAndAgentPerformanceStayEmpty()
        {
            var fakeRepo = new FakeDashboardReportRepository();
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            Assert.That(result.NonPayers, Is.Empty);
            Assert.That(result.SlowPayers, Is.Empty);
            Assert.That(result.GoodPayers, Is.Empty);
            Assert.That(result.AgentPerformance, Is.Empty);
            Assert.That(result.Contracts, Is.Empty);
            Assert.That(result.ContractsEndingSoon, Is.Empty);
        }

        [Test]
        public async Task ContractsEndingSoon_LeavesOutPaidOffContracts()
        {
            var lockDate = DateTime.Now.AddDays(30).ToString("yyyy-MM-dd HH:mm:ss");
            var fakeRepo = new FakeDashboardReportRepository
            {
                AccountDetailsToReturn = new()
                {
                    new() { AccountId = 1, CustomerName = "Nearly there", NextLockDateRaw = lockDate, FullContractValue = 10000m, TotalPaid = 8500m },
                    new() { AccountId = 2, CustomerName = "Paid off", NextLockDateRaw = lockDate, FullContractValue = 10000m, TotalPaid = 10000m },
                    new() { AccountId = 3, CustomerName = "Paid off, rounding", NextLockDateRaw = lockDate, FullContractValue = 10000m, TotalPaid = 9999.5m },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var rows = await service.GetDealerContractsEndingSoonAsync(42);

            Assert.That(rows.Select(r => r.CustomerName), Is.EqualTo(new[] { "Nearly there" }));
        }

        [Test]
        public async Task GetAdminDashboardAsync_WithNoData_ShowsZeroNotSampleData()
        {
            var fakeRepo = new FakeDashboardReportRepository();
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetAdminDashboardAsync();

            // No made-up sample figures: with no data everything is 0/empty,
            // and figures with no source yet are null (hidden by the view).
            Assert.That(result.RevenueThisMonth, Is.EqualTo(0m));
            Assert.That(result.TotalCustomers, Is.EqualTo(0));
            Assert.That(result.ProductPerformance, Is.Empty);
            Assert.That(result.CompletedContractsThisMonth, Is.EqualTo(0));
            Assert.That(result.RepeatCustomerRatePct, Is.Null);
            Assert.That(result.ChurnRatePct, Is.Null);
            Assert.That(result.CommissionsChangePct, Is.Null);
            Assert.That(result.RevenueByMonth, Is.All.EqualTo(0m));
            Assert.That(result.GoodAccounts, Is.EqualTo(0));
            Assert.That(result.DealerPerformance, Is.Empty);
        }

        [Test]
        public async Task GetAdminDashboardAsync_WithRollupRow_OverlaysAdminOnlyFieldsCorrectly()
        {
            var fakeRepo = new FakeDashboardReportRepository
            {
                SnapshotToReturn = new DashboardSnapshotRow
                {
                    RevenueThisMonth = 1_000_000m,
                    TotalAccounts = 5000,
                    NonPayingChange = -25,
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetAdminDashboardAsync();

            // Everything is live: the stale nightly snapshot is not used at all.
            Assert.That(result.RevenueThisMonth, Is.EqualTo(0m));
            Assert.That(result.TotalAccounts, Is.EqualTo(0));
            Assert.That(result.NonPayingAccountsChange, Is.Null);
        }

        [Test]
        public async Task GetAdminDashboardAsync_ComputesTotalAccountsAndNewThisMonthLive()
        {
            // TotalAccounts/NewThisMonth are no longer snapshot-sourced --
            // TotalAccounts is derived from the same live lock classification
            // as GoodAccounts/BadAccounts (guaranteeing the Total Accounts
            // card's headline always agrees with its own Good/Bad breakdown),
            // and NewThisMonth reuses the same monthRevenueRow the
            // period-filter dropdown's "Month" AJAX option already computes,
            // so the initial page load and a manual "Month" selection always
            // show the same number.
            // TotalAccounts is the active (not paid off) accounts.
            var fakeRepo = new FakeDashboardReportRepository
            {
                SnapshotToReturn = new DashboardSnapshotRow { TotalAccounts = 5000 },
                AccountDetailsToReturn = Enumerable.Range(1, 6)
                    .Select(i => new DashboardAccountDetailRow { AccountId = i, FullContractValue = 10_000m, TotalPaid = 1_000m })
                    .Append(new DashboardAccountDetailRow { AccountId = 7, FullContractValue = 10_000m, TotalPaid = 10_000m })
                    .ToList(),
                RevenuePeriodToReturn = new DashboardRevenuePeriodRow
                {
                    NewAccountsInPeriod = 4,
                    NewAccountsPriorPeriod = 2,
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetAdminDashboardAsync();

            Assert.That(result.TotalAccounts, Is.EqualTo(6));
            Assert.That(result.NewThisMonth, Is.EqualTo(4));
            Assert.That(result.NewThisMonthChangePct, Is.EqualTo(100.0m));
        }

        [Test]
        public async Task GetAdminDashboardAsync_ComputesRevenueTargetAndGrowthLiveForCurrentMonth()
        {
            // RevenueTargetThisMonth/RevenueGrowthPct are no longer
            // snapshot-sourced -- both are recomputed live for the current
            // month on every page load (same call the top-of-page period
            // filter's AJAX endpoint already uses), matching the Dealer/
            // Approver Dashboards' own default-view behavior.
            var fakeRepo = new FakeDashboardReportRepository
            {
                RevenuePeriodToReturn = new DashboardRevenuePeriodRow
                {
                    RevenueThisPeriod = 110_000m,
                    RevenueLastPeriod = 100_000m,
                    TargetRevenue = 150_000m,
                },
                // Growth uses the Financials revenue for this month vs last.
                RevenueForPeriod = (from, _) => from.HasValue && from.Value.Month == DateTime.Now.Month ? 110_000m : 100_000m,
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetAdminDashboardAsync();

            Assert.That(result.RevenueTargetThisMonth, Is.EqualTo(150_000m));
            Assert.That(result.RevenueGrowthPct, Is.EqualTo(10.0m));
        }

        [Test]
        public async Task GetAdminDashboardAsync_WithAccountDetailRows_ClassifiesIntoWatchlistsAndPerformance()
        {
            // Non-Payers/Slow-Payers/Good-Payers, Dealer Performance, Agent
            // Performance, and GoodAccounts/BadAccounts/PayingAccounts/
            // NonPayingAccounts are all live-recomputed from
            // GetDealerAccountDetailsAsync + GetDealerLockClassificationAsync
            // now (same source/rule as the Approver Dashboard), not the old
            // rollup-backed GetWatchlistAsync/GetPerformanceAsync(Dealer/Agent)
            // path, which the nightly job never populates.
            var now = DateTime.Now;
            var fakeRepo = new FakeDashboardReportRepository
            {
                LockClassificationToReturn = new DashboardLockClassificationRow { GoodCount = 1, ArrearsCount = 1 },
                AccountDetailsToReturn = new()
                {
                    new()
                    {
                        AccountId = 1, CustomerName = "Non Payer", AssignedAgentId = 7, AgentName = "Test Agent",
                        DealerName = "Test Dealer", NextLockDateRaw = now.AddDays(-30).ToString("yyyy-MM-dd HH:mm:ss"),
                    },
                    new()
                    {
                        AccountId = 2, CustomerName = "Good Payer", AssignedAgentId = 7, AgentName = "Test Agent",
                        DealerName = "Test Dealer", NextLockDateRaw = now.AddDays(30).ToString("yyyy-MM-dd HH:mm:ss"),
                    },
                },
                RevenueByDealerToReturn = new() { new() { DealerName = "Test Dealer", RevenueThisMonth = 50000m } },
                CommissionByDealerToReturn = new() { new() { DealerName = "Test Dealer", CommissionPaidThisMonth = 1000m } },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetAdminDashboardAsync();

            Assert.That(result.GoodAccounts, Is.EqualTo(1));
            Assert.That(result.BadAccounts, Is.EqualTo(1));
            Assert.That(result.PayingAccounts, Is.EqualTo(1));
            Assert.That(result.NonPayingAccounts, Is.EqualTo(1));

            Assert.That(result.NonPayers, Has.Count.EqualTo(1));
            Assert.That(result.NonPayers[0].CustomerName, Is.EqualTo("Non Payer"));
            Assert.That(result.NonPayers[0].DealerName, Is.EqualTo("Test Dealer"));

            Assert.That(result.GoodPayers, Has.Count.EqualTo(1));
            Assert.That(result.GoodPayers[0].CustomerName, Is.EqualTo("Good Payer"));

            Assert.That(result.DealerPerformance, Has.Count.EqualTo(1));
            Assert.That(result.DealerPerformance[0].DealerName, Is.EqualTo("Test Dealer"));
            Assert.That(result.DealerPerformance[0].OpenCount + result.DealerPerformance[0].CompletedCount, Is.EqualTo(result.DealerPerformance[0].Accounts));
            Assert.That(result.DealerPerformance[0].Revenue, Is.EqualTo(50000m));
            Assert.That(result.DealerPerformance[0].CommissionPaid, Is.EqualTo(1000m));
            // Due is the dealer's live payable (CommissionPayees), not a copy of Paid; no commission accounts here.
            Assert.That(result.DealerPerformance[0].CommissionDue, Is.EqualTo(0m));

            Assert.That(result.AgentPerformance, Has.Count.EqualTo(1));
            Assert.That(result.AgentPerformance[0].AgentName, Is.EqualTo("Test Agent"));
            Assert.That(result.AgentPerformance[0].DealerName, Is.EqualTo("Test Dealer"));
        }

        [Test]
        public async Task GetAdminDashboardAsync_WithAccountDetailRows_ComputesCostOfDevicesThisMonthFromBuyingPrice()
        {
            var now = DateTime.Now;
            // Every device's cost (dealer-mapped or not), by contract start.
            var fakeRepo = new FakeDashboardReportRepository
            {
                DeviceCostsToReturn = new()
                {
                    new() { StartDate = now, BuyingPrice = 15000m },
                    new() { StartDate = now.AddMonths(-1).AddDays(-now.Day), BuyingPrice = 20000m },
                },
                AccountDetailsToReturn = new()
                {
                    new() { AccountId = 3, CustomerName = "No Cost Recorded", DealerName = "Test Dealer", StartDate = now, BuyingPrice = null },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetAdminDashboardAsync();

            Assert.That(result.CostOfDevicesThisMonth, Is.EqualTo(15000m));
            Assert.That(result.Profit.CostOfDevices, Is.EqualTo(15000m));
            Assert.That(result.MissingDeviceCostCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GetAdminDashboardAsync_SplitsRestructuredOutOfArrears()
        {
            var now = DateTime.Now;
            string Lock(int daysAgo) => now.AddDays(-daysAgo).ToString("yyyy-MM-dd HH:mm:ss");
            var fakeRepo = new FakeDashboardReportRepository
            {
                AccountDetailsToReturn = new()
                {
                    // 20 days late, 2,000 behind -- arrears.
                    new() { AccountId = 1, NextLockDateRaw = Lock(20), ArrearsAmount = -2_000m, FullContractValue = 20_000m, TotalPaid = 5_000m },
                    // 120 days late -- arrears and bad.
                    new() { AccountId = 2, NextLockDateRaw = Lock(120), ArrearsAmount = -6_000m, FullContractValue = 20_000m, TotalPaid = 1_000m },
                    // Manually restructured and late -- restructured only, paid last week.
                    new() { AccountId = 3, NextLockDateRaw = Lock(40), ArrearsAmount = -3_000m, FullContractValue = 20_000m, TotalPaid = 8_000m, IsManuallyRestructured = true, LastPaymentDate = now.AddDays(-7) },
                    // Paid off -- not active.
                    new() { AccountId = 4, NextLockDateRaw = Lock(200), ArrearsAmount = 0m, FullContractValue = 20_000m, TotalPaid = 20_000m },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetAdminDashboardAsync();

            Assert.That(result.ActiveAccounts, Is.EqualTo(3));
            Assert.That(result.ArrearsTrueCount, Is.EqualTo(2));
            Assert.That(result.ArrearsTotal, Is.EqualTo(8_000m));
            Assert.That(result.BadDebtCount, Is.EqualTo(1));
            Assert.That(result.RestructuredCount, Is.EqualTo(1));
            Assert.That(result.RestructuredBehind, Is.EqualTo(3_000m));
            Assert.That(result.RestructuredBalance, Is.EqualTo(12_000m));
            Assert.That(result.RestructuredPayingCount, Is.EqualTo(1));
            Assert.That(result.CompletedContracts, Is.Empty, "paid off with no last payment date is not listed");
        }

        [Test]
        public async Task GetDealerDashboardAsync_WithDeviceStockAndCompletedContractRows_OverlaysThemOnly()
        {
            var fakeRepo = new FakeDashboardReportRepository
            {
                // Device Performance is built from the (scoped) account rows now.
                AccountDetailsToReturn = new()
                {
                    new() { AccountId = 1, DeviceName = "Test Phone", TotalPaid = 9_000m, ArrearsAmount = -1_000m, DailyBlendedRate = 100m, FullContractValue = 20_000m, StartDate = new DateTime(2026, 1, 1) },
                    new() { AccountId = 2, DeviceName = "Test Phone", TotalPaid = 10_000m, ArrearsAmount = 0m, DailyBlendedRate = 100m, FullContractValue = 20_000m, StartDate = new DateTime(2026, 1, 1) },
                },
                CompletedContractsToReturn = new()
                {
                    new() { CustomerName = "Test Customer", ProductName = "Test Phone", CompletedDate = new DateTime(2026, 8, 9), TotalPaid = 15000, DurationMonths = 6 },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            Assert.That(result.DeviceStock, Has.Count.EqualTo(1));
            Assert.That(result.DeviceStock[0].Device, Is.EqualTo("Test Phone"));
            Assert.That(result.DeviceStock[0].Units, Is.EqualTo(2));
            // Collected = 19,000 paid / 20,000 due; account 1 is 1,000 behind (over a week at 100/day).
            Assert.That(result.DeviceStock[0].CollectedPct, Is.EqualTo(95m));
            Assert.That(result.DeviceStock[0].BehindCount, Is.EqualTo(1));
            Assert.That(result.CompletedContracts, Has.Count.EqualTo(1));
            Assert.That(result.CompletedContracts[0].CompletedDate, Is.EqualTo("Aug 9"));
        }

        [Test]
        public async Task GetAdminDashboardAsync_PaidOffAccounts_ListedLiveAsCompleted()
        {
            var fakeRepo = new FakeDashboardReportRepository
            {
                AccountDetailsToReturn = new()
                {
                    new() { AccountId = 1, CustomerName = "Test Customer", DealerName = "Test Dealer", DeviceName = "Test Phone", FullContractValue = 19000, TotalPaid = 19000,
                            StartDate = new DateTime(2026, 1, 1), LastPaymentDate = new DateTime(2026, 8, 28) },
                    new() { AccountId = 2, CustomerName = "Still Paying", FullContractValue = 19000, TotalPaid = 9000, LastPaymentDate = new DateTime(2026, 8, 28) },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetAdminDashboardAsync();

            Assert.That(result.CompletedContracts, Has.Count.EqualTo(1));
            Assert.That(result.CompletedContracts[0].DealerName, Is.EqualTo("Test Dealer"));
            Assert.That(result.CompletedContracts[0].CompletedDate, Is.EqualTo("Aug 28"));
            Assert.That(result.CompletedContracts[0].DurationMonths, Is.EqualTo(8));
        }

        [Test]
        public async Task GetDealerDashboardAsync_WithUpsellTargetRow_MapsStatusAndNullCompletedDate()
        {
            var fakeRepo = new FakeDashboardReportRepository
            {
                CompletedContractsToReturn = new()
                {
                    new()
                    {
                        CustomerName = "Test Customer",
                        ProductName = "Test Phone",
                        CompletedDate = null,
                        TotalPaid = 16000,
                        DurationMonths = 6,
                        Status = DashboardCompletedContractStatus.UpsellTarget,
                        PctComplete = 85.5m,
                    },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            Assert.That(result.CompletedContracts, Has.Count.EqualTo(1));
            Assert.That(result.CompletedContracts[0].Status, Is.EqualTo(DashboardCompletedContractStatus.UpsellTarget));
            Assert.That(result.CompletedContracts[0].PctComplete, Is.EqualTo(85.5m));
            Assert.That(result.CompletedContracts[0].CompletedDate, Is.EqualTo("In progress"));
        }

        // bonus = the part of earned that is performance commission (arrears come off it only).
        private static CommissionAccount AgentAccount(long id, int agentId, decimal earned, decimal deducted, decimal paid, double daysPastLock = 0, decimal bonus = 0) => new()
        {
            AccountId = id,
            ContractId = id.ToString(),
            AgentId = agentId,
            AgentName = $"Agent {agentId}",
            DealerId = 42,
            DealerName = "Dealer 42",
            DaysPastLock = daysPastLock,
            Commission = new Ranalo.Services.CommissionBreakdown
            {
                AgentUpfront = earned - bonus,
                AgentBonus = bonus,
                AgentBonusEarned = bonus,
                BonusEarned = bonus > 0,
                AgentCommission = earned,
                AgentEarned = earned,
                AgentArrearsDeducted = deducted,
                AgentArrearsWithheld = Math.Min(deducted, bonus),
                AgentPaid = paid,
                AgentNet = earned - Math.Min(deducted, bonus) - paid,
            },
        };

        [Test]
        public async Task GetDealerDashboardAsync_CommissionCards_AreLiveNotSnapshot()
        {
            // The nightly snapshot lags a day; the cards come from the live
            // per-account figures instead.
            var fakeRepo = new FakeDashboardReportRepository
            {
                SnapshotToReturn = new DashboardSnapshotRow
                {
                    DealerId = 42,
                    CommissionReceived = 55_000m,
                    CommissionOutstanding = 4_500m,
                },
                CommissionAccountsToReturn = new() { AgentAccount(1, 3, 2_000m, 0m, 500m) },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            Assert.That(result.CommissionOutstanding, Is.EqualTo(1_500m));
            Assert.That(result.CommissionAccountCount, Is.EqualTo(1));
            Assert.That(result.CommissionsChangePct, Is.EqualTo(0m));
        }

        [Test]
        public async Task GetDealerDashboardAsync_CommissionSection_PoolsPerAgentAndListsEachAccount()
        {
            var fakeRepo = new FakeDashboardReportRepository
            {
                CommissionAccountsToReturn = new()
                {
                    AgentAccount(1, 3, 5000m, 0m, 5000m),
                    // Upfront 2000 + bonus 1000.
                    AgentAccount(2, 4, 3000m, 0m, 1000m, bonus: 1000m),
                    // Behind by 2500 with no bonus of its own: comes off agent 4's
                    // bonus on account 2, never off either upfront.
                    AgentAccount(3, 4, 1000m, 2500m, 0m),
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            Assert.That(result.CommissionSummary.Agents, Is.EqualTo(2));
            Assert.That(result.CommissionSummary.Accounts, Is.EqualTo(3));
            Assert.That(result.CommissionSummary.Earned, Is.EqualTo(9000m));
            Assert.That(result.CommissionSummary.Paid, Is.EqualTo(6000m));
            // Agent 3 owes 0; agent 4: 4000 earned - 1000 withheld (all the bonus) - 1000 paid = 2000.
            Assert.That(result.CommissionSummary.Owed, Is.EqualTo(2000m));
            Assert.That(result.CommissionSummary.Payable, Is.EqualTo(2000m));
            Assert.That(result.CommissionSummary.Withheld, Is.EqualTo(1000m));

            Assert.That(result.CommissionAccounts, Has.Count.EqualTo(3));
            Assert.That(result.CommissionAccounts.Single(c => c.AccountId == 1).Status, Is.EqualTo("Paid"));
            Assert.That(result.CommissionAccounts.Single(c => c.AccountId == 2).Status, Is.EqualTo("Owed"));
            // Account 3 has no bonus to hold: its upfront is owed in full.
            Assert.That(result.CommissionAccounts.Single(c => c.AccountId == 3).Status, Is.EqualTo("Owed"));
            Assert.That(result.CommissionAccounts.Single(c => c.AccountId == 3).Net, Is.EqualTo(1000m));
        }

        [Test]
        public async Task GetDealerDashboardAsync_SuspendedAgent_BonusHeld_UpfrontStillPayable()
        {
            // Agent 5: both accounts 10 days past lock date -> 100% default rate, suspended.
            var fakeRepo = new FakeDashboardReportRepository
            {
                CommissionAccountsToReturn = new()
                {
                    // Upfront 1500 + bonus 500.
                    AgentAccount(1, 5, 2000m, 0m, 0m, daysPastLock: 10, bonus: 500m),
                    AgentAccount(2, 5, 1000m, 0m, 0m, daysPastLock: 10),
                    AgentAccount(3, 6, 1500m, 0m, 0m),
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            // Agent 5 still gets their 2500 upfront; only the 500 bonus is held.
            Assert.That(result.CommissionSummary.Owed, Is.EqualTo(4500m));
            Assert.That(result.CommissionSummary.Payable, Is.EqualTo(4000m));
            Assert.That(result.CommissionSummary.SuspendedAgents, Is.EqualTo(1));
            Assert.That(result.CommissionSummary.HeldSuspended, Is.EqualTo(500m));
            Assert.That(result.CommissionOutstanding, Is.EqualTo(4000m));
            Assert.That(result.AgentsSuspendedCount, Is.EqualTo(1));
            Assert.That(result.AgentCommissionHeld, Is.EqualTo(500m));
        }

        [Test]
        public async Task GetDealerDashboardAsync_Contracts_OnlyOnTrackWhenNotBehind()
        {
            string LockIn(int days) => DateTime.Now.AddDays(days).ToString("dd/MM/yyyy'T'HH:mm:ss");
            var fakeRepo = new FakeDashboardReportRepository
            {
                AccountDetailsToReturn = new()
                {
                    // Paid up, next lock date ahead.
                    new() { AccountId = 1, CustomerName = "OnTrack", ArrearsAmount = 0m, DailyBlendedRate = 100m, NextLockDateRaw = LockIn(5), StartDate = new DateTime(2026, 1, 1) },
                    // Restructured and paying on the new plan (lock date ahead) -- not green.
                    new() { AccountId = 2, CustomerName = "Restructured", ArrearsAmount = -5_000m, DailyBlendedRate = 100m, IsManuallyRestructured = true, NextLockDateRaw = LockIn(5), StartDate = new DateTime(2026, 1, 1) },
                    // A few days past the lock date, small shortfall.
                    new() { AccountId = 3, CustomerName = "Slightly", ArrearsAmount = -300m, DailyBlendedRate = 100m, NextLockDateRaw = LockIn(-3), StartDate = new DateTime(2026, 1, 1) },
                    // Weeks past the lock date.
                    new() { AccountId = 4, CustomerName = "Behind", ArrearsAmount = -4_000m, DailyBlendedRate = 100m, NextLockDateRaw = LockIn(-20), StartDate = new DateTime(2026, 1, 1) },
                },
            };
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            string StatusOf(string name) => result.Contracts.Single(c => c.CustomerName == name).Status;
            Assert.That(StatusOf("OnTrack"), Is.EqualTo("On track"));
            Assert.That(StatusOf("Restructured"), Is.EqualTo("Restructured · on plan"));
            Assert.That(StatusOf("Slightly"), Is.EqualTo("Slightly behind"));
            Assert.That(StatusOf("Behind"), Is.EqualTo("Behind"));
        }

        [Test]
        public async Task GetDealerDashboardAsync_WithNoCommissionAccounts_StaysEmpty()
        {
            var fakeRepo = new FakeDashboardReportRepository();
            var service = new Ranalo.Services.DashboardReportService(fakeRepo, new FakeOperatingExpenseRepository());

            var result = await service.GetDealerDashboardAsync(dealerId: 42);

            Assert.That(result.CommissionAccounts, Is.Empty);
            Assert.That(result.CommissionSummary.Owed, Is.EqualTo(0m));
        }
    }
}
