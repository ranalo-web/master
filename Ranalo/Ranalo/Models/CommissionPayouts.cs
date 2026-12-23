using Ranalo.Services;

namespace Ranalo.Models
{
    public static class CommissionPayeeType
    {
        public const string Agent = "Agent";
        public const string Dealer = "Dealer";

        // Paid 20% of what they recover (Services.CollectionsRules).
        public const string Collector = "Collector";

        public static string? Normalize(string? value) =>
            string.Equals(value, Agent, StringComparison.OrdinalIgnoreCase) ? Agent
            : string.Equals(value, Dealer, StringComparison.OrdinalIgnoreCase) ? Dealer
            : string.Equals(value, Collector, StringComparison.OrdinalIgnoreCase) ? Collector
            : null;
    }

    public static class CommissionPayoutMethod
    {
        public static readonly string[] All = { "M-Pesa", "Bank", "Cash", "Other" };
    }

    // One dealer or agent on the Pay Commissions list.
    public class CommissionPayeeSummary
    {
        public string PayeeType { get; set; } = "";
        public int PayeeId { get; set; }
        public string Name { get; set; } = "";
        public string? DealerName { get; set; }
        public int Accounts { get; set; }
        public int AccountsInArrears { get; set; }
        public decimal DefaultRatePct { get; set; }
        public bool IsSuspended { get; set; }
        public CommissionPool Pool { get; set; } = new();

        // What can be paid today: the pooled Owed. While suspended, 0 for a
        // dealer and only the sale commission (upfront) for an agent.
        public decimal Payable { get; set; }

        // Agents, pooled: the sale commission still unpaid (never reduced by
        // arrears) and the performance commission still unpaid after arrears.
        public decimal SaleOwed { get; set; }
        public decimal PerformanceOwed { get; set; }

        // Agents: the 50% upfront and 25% bonus still due (before arrears),
        // and how many bonuses are held (past lock date / no WooCommerce order).
        public decimal UpfrontDue { get; set; }
        public decimal BonusDue { get; set; }
        public int BonusHeldCount { get; set; }
        public int BonusHeldNoWooOrderCount { get; set; }

        // Dealers: accounts with no buying price, so no dealer commission yet.
        public int MissingBuyingPriceCount { get; set; }

        // Dealers: the most that can be advanced now (0 while suspended), and
        // what has been paid ahead of earnings and is still to be earned back.
        public decimal AdvancePayable { get; set; }
        public decimal PaidAhead { get; set; }

        // Accounts that matched the search box, if any.
        public List<CommissionMatchedAccount> MatchedAccounts { get; set; } = new();

        // Every account behind this payee's totals, newest first: shown when
        // the Accounts count on Pay Commissions is clicked. Includes a
        // dealer's no-commission accounts whose arrears are being recovered.
        public List<CommissionPayeeAccountLine> AccountLines { get; set; } = new();
    }

    // One account's share of a payee's commission (CommissionPayees.Summarize).
    public class CommissionPayeeAccountLine
    {
        public long AccountId { get; set; }
        public long ContractId { get; set; }
        public string CustomerName { get; set; } = "";
        public string? AgentName { get; set; }
        public DateTime StartDate { get; set; }

        // More than 7 days past the lock date (counts toward the default rate).
        public bool InArrears { get; set; }
        public int DaysPastLock { get; set; }

        // Earns nothing (legacy etc.); listed only while arrears are recovered.
        public bool NoCommission { get; set; }

        public decimal Earned { get; set; }
        public decimal Deducted { get; set; }
        public decimal Paid { get; set; }

        // This account on its own: earned less arrears less paid. Negative
        // when paid ahead or behind by more than it earned.
        public decimal Balance => Earned - Deducted - Paid;
    }

    public class CommissionMatchedAccount
    {
        public long AccountId { get; set; }
        public long ContractId { get; set; }
        public string CustomerName { get; set; } = "";
    }

    public class CommissionPayeesViewModel
    {
        public string? PayeeTypeFilter { get; set; }
        public string? Search { get; set; }
        public List<CommissionPayeeSummary> Payees { get; set; } = new();
    }

    // One of the payee's accounts on the Pay screen.
    public class CommissionPayAccountRow
    {
        public long ContractId { get; set; }
        public long AccountId { get; set; }
        public string CustomerName { get; set; } = "";
        public string? AgentName { get; set; }
        public DateTime StartDate { get; set; }
        public int DaysSinceStart { get; set; }
        public bool InArrears { get; set; }
        public bool MissingBuyingPrice { get; set; }
        public decimal Earned { get; set; }
        public decimal Deducted { get; set; }
        public decimal Paid { get; set; }
        public decimal Unpaid { get; set; }
        public decimal OwnNet { get; set; }

        // Agents: the 50% upfront and 25% bonus, each with what is paid and still due.
        public decimal Upfront { get; set; }
        public decimal UpfrontPaid { get; set; }
        public decimal UpfrontDue { get; set; }
        public decimal BonusEarned { get; set; }
        public decimal BonusPaid { get; set; }
        public decimal BonusDue { get; set; }

        // Dealers: commission projected once paid in full, what can still be
        // advanced, or why nothing can be.
        public decimal? Projected { get; set; }
        public decimal AdvanceRoom { get; set; }
        public string? AdvanceBlockedReason { get; set; }

        // Expandable detail panel (display only).
        public string? ProductName { get; set; }
        public string? Imei { get; set; }
        public decimal Deposit { get; set; }
        public decimal? BuyingPrice { get; set; }
        public decimal? ContractValue { get; set; }
        public decimal TotalPaid { get; set; }
        public int DaysPastLock { get; set; }
        public CommissionBreakdown Breakdown { get; set; } = new();
        public List<CommissionAccountPayment> Payments { get; set; } = new();
    }

    public class CommissionPayViewModel
    {
        public CommissionPayeeSummary Payee { get; set; } = new();
        public List<CommissionPayAccountRow> Accounts { get; set; } = new();
        public List<CommissionPayoutRecord> RecentPayouts { get; set; } = new();
        public List<long> PreselectedContractIds { get; set; } = new();
    }

    // One payment line on one account.
    public class CommissionAccountPayment
    {
        public long ContractId { get; set; }
        public DateTime? PaidDate { get; set; }
        public decimal Amount { get; set; }
        public string? Method { get; set; }
        public string? Reference { get; set; }

        // Upfront | Bonus for agent lines; null for dealer lines and older rows.
        public string? Part { get; set; }
    }

    // A saved payout with its details, for the history list.
    public class CommissionPayoutRecord
    {
        public int Id { get; set; }
        public string PayeeType { get; set; } = "";
        public int? DealerId { get; set; }
        public int? AgentUserId { get; set; }
        public int? CollectorUserId { get; set; }
        public string PayeeName { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime PaidDate { get; set; }
        public string Method { get; set; } = "";
        public string? Reference { get; set; }
        public string? Notes { get; set; }
        public string? RecordedByName { get; set; }
        public DateTime RecordedAtUtc { get; set; }
        public DateTime? ReceiptConfirmedAtUtc { get; set; }
        public string? ReceiptConfirmedByName { get; set; }
        public int AccountCount { get; set; }

        // Upfront | Bonus | Auto for agents, Commission for dealers (null before 004).
        public string? PaymentType { get; set; }
    }

    public class CommissionPayoutHistoryViewModel
    {
        public bool IsAdminView { get; set; }
        public List<CommissionPayoutRecord> Payouts { get; set; } = new();
    }

    public class NewCommissionPayout
    {
        public string PayeeType { get; set; } = "";
        public int? DealerId { get; set; }
        public int? AgentUserId { get; set; }
        public decimal Amount { get; set; }
        public DateTime PaidDate { get; set; }
        public string Method { get; set; } = "";
        public string? Reference { get; set; }
        public string? Notes { get; set; }
        public int RecordedByUserId { get; set; }
        public string PaymentType { get; set; } = CommissionPart.Commission;
        public List<PayoutLine> Lines { get; set; } = new();

        // Collector payouts: paid per collections case, not per contract.
        public int? CollectorUserId { get; set; }
        public List<CollectorPayoutLine> CollectorLines { get; set; } = new();
    }

    public record CollectorPayoutLine(int CaseId, decimal Amount);

    // Pay screen for one collector: what they earned on each case.
    public class CollectorPayViewModel
    {
        public CommissionPayeeSummary Payee { get; set; } = new();
        public List<CollectorCaseEarning> Cases { get; set; } = new();
        public List<CommissionPayoutRecord> RecentPayouts { get; set; } = new();
        public List<int> PreselectedCaseIds { get; set; } = new();
    }
}
