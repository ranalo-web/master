namespace Ranalo.Services
{
    // Rules for paying commissions out, on top of CommissionCalculator's
    // per-account figures. Kept free of I/O so they can be unit tested.
    //
    // Suspension
    //   Default rate = accounts more than 7 days past their lock date
    //   (the dashboards' Arrears tier) / all of the payee's accounts.
    //   (Arrears deductions, by contrast, use the payment shortfall.)
    //   Above 30% nothing is payable to a dealer, and only the sale commission
    //   (upfront) to an agent: their performance commission (bonus) is held.
    //   Commission keeps accruing and becomes payable again once the rate is
    //   back at 30% or below. A dealer and each agent are judged on their own
    //   accounts only.
    //
    // Payable
    //   Arrears on every one of the payee's accounts are deducted, not just
    //   the ones being paid: payable = min(the payee's pooled Owed, what is
    //   still unpaid on the accounts selected for the chosen payment type).
    //   Agents: arrears come off the pooled performance commission only, so
    //   the upfront still unpaid is always payable, and a bonus payment is
    //   capped at the pooled bonus left after arrears (PerformanceOwed).
    //
    // Payment type (agents)
    //   Upfront: pays only the 50% upfront still unpaid on each account.
    //   Bonus:   pays only the 25% bonus earned and still unpaid.
    //   Auto:    upfronts first (oldest account first), then bonuses.
    //   Each payment line records which part it paid (CommissionPart), so
    //   every account keeps its own upfront-paid and bonus-paid totals --
    //   needed when a device is moved, repossessed or written off. Older
    //   lines with no part count toward the upfront first. Dealer commission
    //   has no parts and is paid oldest account first. Anything left over (an
    //   override, e.g. recording a payment made earlier) lands on the newest
    //   account, as the chosen part.
    //
    // Advance (dealers only, admin only -- Pay Commissions is admin-only)
    //   Commission paid before the customer has paid for it. It is recorded
    //   like any dealer payment (PaymentType "Advance"), so it counts as paid:
    //   the dealer's later commission pays it back before any new cash goes
    //   out, and arrears or a collections handover on that account come off
    //   their other accounts through the pool, like any other overpayment.
    //   Cap: what has been paid on an account (advances included) may not go
    //   above the commission projected once the customer has paid in full
    //   (CommissionCalculator.ProjectedDealerCommission), less the account's
    //   arrears. Across the dealer the same holds for all accounts together.
    //   Not while the dealer is suspended, with no "already made" override.
    //   Accounts that can't be advanced on: no buying price or contract value,
    //   no-commission (legacy), in collections, or more than 7 days past the
    //   lock date. A dealer who leaves forfeits the commission still to come,
    //   so an advance not yet earned back is simply not recovered.
    public static class CommissionPayoutRules
    {
        public const decimal SuspensionThresholdPct = 30m;

        public const int LockToleranceDays = 7;

        // Counts toward the default rate: more than 7 days past the lock date.
        public static bool IsInDefault(double daysPastLock) => daysPastLock > LockToleranceDays;

        public static decimal DefaultRatePct(int accounts, int accountsInArrears) =>
            accounts > 0 ? Math.Round(accountsInArrears * 100m / accounts, 1) : 0m;

        public static bool IsSuspended(decimal defaultRatePct) => defaultRatePct > SuspensionThresholdPct;

        public static decimal Unpaid(PayoutAccount a) => Math.Max(0, a.Earned - a.Paid);

        public static decimal OwnNet(PayoutAccount a) => Math.Max(0, a.Earned - a.Deducted - a.Paid);

        public static decimal UnpaidUpfront(PayoutAccount a) => Math.Max(0, Math.Min(a.Upfront, a.Earned) - a.UpfrontPaid);

        public static decimal UnpaidBonus(PayoutAccount a) => Math.Max(0, Math.Max(0, a.Earned - a.Upfront) - a.BonusPaid);

        // What the chosen payment type can still pay on one account.
        public static decimal Room(PayoutAccount a, string paymentType) => paymentType switch
        {
            CommissionPart.Upfront => UnpaidUpfront(a),
            CommissionPart.Bonus => UnpaidBonus(a),
            CommissionPart.Auto => Math.Min(Unpaid(a), UnpaidUpfront(a) + UnpaidBonus(a)),
            CommissionPart.Advance => AdvanceRoom(a),
            _ => Unpaid(a),
        };

        // What can still be advanced on one account: projected commission
        // less arrears less everything already paid on it.
        public static decimal AdvanceRoom(PayoutAccount a) =>
            a.Projected.HasValue ? Math.Max(0, a.Projected.Value - a.Deducted - a.Paid) : 0;

        // The most that can be advanced on the selected accounts: never more
        // than the dealer's whole book is projected to still pay them (accounts
        // that can't be advanced on count at what they've earned so far).
        public static decimal AdvancePayable(IReadOnlyCollection<PayoutAccount> allAccounts, IEnumerable<long> selectedContractIds, bool suspended)
        {
            if (suspended)
            {
                return 0;
            }

            var selected = selectedContractIds.ToHashSet();
            var projectedOverall = Math.Max(0, allAccounts.Sum(a => Math.Max(a.Projected ?? 0, a.Earned) - a.Deducted - a.Paid));
            var selectedRoom = allAccounts.Where(a => selected.Contains(a.ContractId)).Sum(AdvanceRoom);
            return Math.Min(projectedOverall, selectedRoom);
        }

        // Paid ahead of what has been earned after arrears: advances (and any
        // other overpayment) still to be earned back.
        public static decimal PaidAhead(CommissionPool pool) => Math.Max(0, pool.Paid - (pool.Earned - pool.Withheld));

        // Arrears may come off all of a dealer's commission but only off an
        // agent's performance commission (the bonus part of Earned).
        public static decimal Deductible(PayoutAccount a) =>
            a.ArrearsOffBonusOnly ? Math.Max(0, a.Earned - a.Upfront) : a.Earned;

        public static CommissionPool PoolOf(IEnumerable<PayoutAccount> accounts) =>
            CommissionCalculator.Pool(accounts.Select(a => (a.Earned, a.Deducted, a.Paid, Deductible(a))));

        // Agents: the sale commission (upfront) still unpaid across all their
        // accounts. Arrears never come off it.
        public static decimal SaleOwed(IReadOnlyCollection<PayoutAccount> allAccounts) =>
            Math.Max(0, allAccounts.Sum(a => Math.Min(a.Upfront, a.Earned)) - allAccounts.Sum(a => a.UpfrontPaid));

        // Agents: the performance commission (bonus) still unpaid across all
        // their accounts, after arrears on any of them.
        public static decimal PerformanceOwed(IReadOnlyCollection<PayoutAccount> allAccounts)
        {
            var pool = PoolOf(allAccounts);
            return Math.Max(0, allAccounts.Sum(Deductible) - pool.Withheld - allAccounts.Sum(a => a.BonusPaid));
        }

        // What the payee can be paid now across all their accounts. A
        // suspended dealer gets nothing; a suspended agent only the upfront.
        public static decimal PayableNow(IReadOnlyCollection<PayoutAccount> allAccounts, bool isAgent, bool suspended)
        {
            var owed = PoolOf(allAccounts).Owed;
            if (!suspended)
            {
                return owed;
            }

            return isAgent ? Math.Min(owed, SaleOwed(allAccounts)) : 0;
        }

        public static decimal Payable(IReadOnlyCollection<PayoutAccount> allAccounts, IEnumerable<long> selectedContractIds, bool suspended,
            string paymentType = CommissionPart.Commission)
        {
            var selected = selectedContractIds.ToHashSet();
            var picked = allAccounts.Where(a => selected.Contains(a.ContractId)).ToList();
            var owedOverall = PoolOf(allAccounts).Owed;

            if (!CommissionPart.AgentTypes.Contains(paymentType))
            {
                return suspended ? 0 : Math.Min(owedOverall, picked.Sum(a => Room(a, paymentType)));
            }

            // Agents: upfront is never held; the bonus is held while suspended
            // and only what's left of the pooled bonus after arrears is paid.
            var upfront = Math.Min(SaleOwed(allAccounts), picked.Sum(UnpaidUpfront));
            var bonus = suspended ? 0 : Math.Min(PerformanceOwed(allAccounts), picked.Sum(UnpaidBonus));
            var room = paymentType switch
            {
                CommissionPart.Upfront => upfront,
                CommissionPart.Bonus => bonus,
                _ => Math.Min(picked.Sum(Unpaid), upfront + bonus),
            };
            return Math.Min(owedOverall, room);
        }

        public static List<PayoutLine> Allocate(IEnumerable<PayoutAccount> selectedAccounts, decimal amount,
            string paymentType = CommissionPart.Commission)
        {
            var ordered = selectedAccounts.OrderBy(a => a.StartDate).ThenBy(a => a.ContractId).ToList();
            var lines = new List<PayoutLine>();
            var remaining = Math.Round(amount, 2);

            void Fill(string? part, Func<PayoutAccount, decimal> cap)
            {
                foreach (var a in ordered)
                {
                    if (remaining <= 0)
                    {
                        return;
                    }

                    var take = Math.Min(Math.Round(cap(a), 2), remaining);
                    if (take > 0)
                    {
                        lines.Add(new PayoutLine(a.ContractId, part, take));
                        remaining -= take;
                    }
                }
            }

            switch (paymentType)
            {
                case CommissionPart.Upfront:
                    Fill(CommissionPart.Upfront, UnpaidUpfront);
                    break;
                case CommissionPart.Bonus:
                    Fill(CommissionPart.Bonus, UnpaidBonus);
                    break;
                case CommissionPart.Auto:
                    Fill(CommissionPart.Upfront, UnpaidUpfront);
                    Fill(CommissionPart.Bonus, UnpaidBonus);
                    break;
                case CommissionPart.Advance:
                    Fill(null, AdvanceRoom);
                    break;
                default:
                    Fill(null, Unpaid);
                    break;
            }

            if (remaining > 0 && ordered.Count > 0)
            {
                var overflowPart = paymentType switch
                {
                    CommissionPart.Bonus => CommissionPart.Bonus,
                    CommissionPart.Upfront or CommissionPart.Auto => CommissionPart.Upfront,
                    _ => null,
                };
                lines.Add(new PayoutLine(ordered[^1].ContractId, overflowPart, remaining));
            }

            // One line per account and part.
            return lines
                .GroupBy(l => (l.ContractId, l.Part))
                .Select(g => new PayoutLine(g.Key.ContractId, g.Key.Part, g.Sum(l => l.Amount)))
                .ToList();
        }
    }

    public static class CommissionPart
    {
        public const string Upfront = "Upfront";
        public const string Bonus = "Bonus";
        public const string Auto = "Auto";

        // Dealer payments: no upfront/bonus split.
        public const string Commission = "Commission";

        // Dealer payment ahead of earnings (see Advance above).
        public const string Advance = "Advance";

        public static readonly string[] AgentTypes = { Upfront, Bonus, Auto };
    }

    // One payment line: this much paid on this account, for this part (null for dealers).
    public record PayoutLine(long ContractId, string? Part, decimal Amount);

    // One account's commission from the payee's side (agent or dealer).
    public class PayoutAccount
    {
        public long ContractId { get; set; }
        public DateTime StartDate { get; set; }
        public decimal Earned { get; set; }

        // The agent's 50% upfront. For dealers it equals Earned.
        public decimal Upfront { get; set; }
        public decimal Deducted { get; set; }
        public decimal Paid { get; set; }

        // Agents: arrears come off the bonus part of Earned only.
        public bool ArrearsOffBonusOnly { get; set; }

        // Of Paid, what was recorded against the bonus; the rest counts
        // toward the upfront (older lines have no part).
        public decimal BonusPaid { get; set; }
        public decimal UpfrontPaid => Paid - BonusPaid;

        // Dealers: commission projected once the customer has paid in full,
        // or null when the account can't be advanced on.
        public decimal? Projected { get; set; }
    }
}
