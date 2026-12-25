using Ranalo.Models;

namespace Ranalo.Services
{
    // The single commission formula for the whole app. Every commission
    // figure (dashboard cards, dashboard Commissions section, Account
    // Commissions page, and the admin Commissions pages) goes through
    // Calculate below, so changing a rate or rule here changes it everywhere.
    //
    // Agent commission (two separate parts)
    //   Sale commission (Upfront) = 50% of the deposit, earned at the sale
    //             and always paid: arrears never come off it, and a
    //             suspension or a collections handover never holds it.
    //   Performance commission (Bonus) = 25% of the deposit, only once the
    //             contract is 90+ days old AND the account is performing (not
    //             past its lock date) AND the contract has a WooCommerce order
    //             (Woo_Orders.ContractId). Otherwise it is held, and paid once
    //             the account qualifies.
    //   Arrears deducted = the account's whole shortfall (amount due to date
    //             minus total paid -- the Balance on Account Details) whenever
    //             it is behind, whatever its lock date, written off or not.
    //             Lock dates are not a reliable sign of being behind: badly
    //             behind accounts can still show a lock date in the future.
    //             It comes off performance commission only: pooled across
    //             all the agent's accounts (PoolAgent), never more than the
    //             performance commission they've earned.
    //   Net     = upfront + bonus - arrears withheld (at most the bonus) - paid.
    //
    // Dealer commission
    //   Base    = total paid - buying price - agent commission (upfront + bonus).
    //             The agent commission is subtracted even on direct sales with no
    //             agent, so unassigning an agent can never inflate the dealer's share.
    //   Commission = 30% of the base, never below 0. It grows with every payment.
    //   Arrears deducted = the same shortfall as above.
    //   Net     = commission - arrears deducted; Balance = net - paid to the dealer.
    //   No buying price recorded: no dealer commission at all until it is entered.
    //
    // In collections (CommissionInputs.Collections set; see CollectionsRules)
    //   Arrears deducted = the frozen handover amount (plus collection costs
    //             and any new shortfall once returned), for agent and dealer.
    //   Agent bonus     = only what was already paid; the rest is cancelled.
    //   Dealer base     = counts only payments made outside collections.
    //
    // No commission (CommissionInputs.Exclusion set; legacy accounts etc.)
    //   Nothing is earned by the agent or the dealer, and what was paid under
    //   the old rules is left out of every total (kept only for display).
    //   Recover arrears on: the shortfall is still deducted from the dealer,
    //   so it reduces what the dealer is owed on their other accounts. The
    //   pool never takes more than the dealer earned.
    public static class CommissionCalculator
    {
        public const decimal AgentUpfrontRate = 0.50m;
        public const decimal AgentBonusRate = 0.25m;
        public const decimal DealerRate = 0.30m;
        public const int BonusDays = 90;

        public static CommissionBreakdown Calculate(CommissionInputs i)
        {
            if (i.Exclusion != null)
            {
                return NoCommission(i, i.Exclusion);
            }

            var trueArrears = i.Arrears < 0 ? -i.Arrears : 0;
            var terms = i.Collections;
            var inCollections = terms != null;
            var bonusDue = i.DaysSinceStart >= BonusDays;
            var bonusEarned = !inCollections && bonusDue && !i.IsPastLockDate && i.HasWooOrder;
            var upfront = i.Deposit * AgentUpfrontRate;
            var bonus = inCollections
                ? CollectionsRules.AgentBonusKept(i.Deposit * AgentBonusRate, i.AgentBonusPaid)
                : bonusEarned ? i.Deposit * AgentBonusRate : 0;
            var agentCommission = upfront + bonus;

            var deduction = inCollections ? CollectionsRules.Deduction(terms!, trueArrears) : trueArrears;
            var countedPaid = inCollections ? CollectionsRules.DealerCountedPaid(terms!, i.TotalPaid) : i.TotalPaid;
            var agentDeducted = i.HasAgent ? deduction : 0;
            var agentEarned = i.HasAgent ? agentCommission : 0;
            var agentBonusEarned = i.HasAgent ? bonus : 0;
            var agentWithheld = Math.Min(agentDeducted, agentBonusEarned);

            decimal? dealerBase = null, dealerCommission = null, dealerNet = null, dealerBalance = null;
            decimal dealerDeducted = 0;
            if (i.BuyingPrice.HasValue)
            {
                dealerBase = countedPaid - i.BuyingPrice.Value - agentCommission;
                dealerCommission = Math.Max(0, dealerBase.Value) * DealerRate;
                dealerDeducted = deduction;
                dealerNet = dealerCommission.Value - dealerDeducted;
                dealerBalance = dealerNet.Value - i.DealerPaid;
            }

            return new CommissionBreakdown
            {
                IsPastLockDate = i.IsPastLockDate,
                HasWooOrder = i.HasWooOrder,
                TrueArrears = trueArrears,
                AgentUpfront = upfront,
                AgentBonus = bonus,
                BonusEarned = bonusEarned,
                BonusAtRisk = !inCollections && bonusDue && !bonusEarned,
                BonusHeldNoWooOrder = !inCollections && bonusDue && !i.HasWooOrder,
                DaysToBonus = inCollections ? 0 : Math.Max(0, BonusDays - i.DaysSinceStart),
                InCollections = inCollections,
                CollectionsReturned = terms?.IsReturned ?? false,
                AgentCommission = agentCommission,
                AgentEarned = agentEarned,
                AgentArrearsDeducted = agentDeducted,
                AgentBonusEarned = agentBonusEarned,
                AgentArrearsWithheld = agentWithheld,
                AgentPaid = i.AgentPaid,
                AgentNet = i.HasAgent ? agentEarned - agentWithheld - i.AgentPaid : 0,
                DealerBase = dealerBase,
                DealerCommission = dealerCommission,
                DealerArrearsDeducted = dealerDeducted,
                DealerPaid = i.DealerPaid,
                DealerNet = dealerNet,
                DealerBalance = dealerBalance,
            };
        }

        // The dealer commission the account will have earned once the
        // customer has paid the whole contract: 30% of (contract value -
        // buying price - the agent's full upfront + bonus). Null when the
        // buying price or contract value isn't known. The cap on advances.
        public static decimal? ProjectedDealerCommission(decimal deposit, decimal? contractValue, decimal? buyingPrice)
        {
            if (!contractValue.HasValue || !buyingPrice.HasValue)
            {
                return null;
            }

            var agentFull = deposit * (AgentUpfrontRate + AgentBonusRate);
            return Math.Max(0, contractValue.Value - buyingPrice.Value - agentFull) * DealerRate;
        }

        private static CommissionBreakdown NoCommission(CommissionInputs i, CommissionExclusion x)
        {
            var trueArrears = i.Arrears < 0 ? -i.Arrears : 0;
            var terms = i.Collections;
            var deducted = !x.RecoverArrears ? 0
                : terms != null ? CollectionsRules.Deduction(terms, trueArrears) : trueArrears;

            return new CommissionBreakdown
            {
                IsPastLockDate = i.IsPastLockDate,
                HasWooOrder = i.HasWooOrder,
                TrueArrears = trueArrears,
                InCollections = terms != null,
                CollectionsReturned = terms?.IsReturned ?? false,
                NoCommission = true,
                NoCommissionReason = x.Reason,
                RecoverArrears = x.RecoverArrears,
                AgentPaidBeforeRules = i.AgentPaid,
                DealerPaidBeforeRules = i.DealerPaid,
                DealerCommission = 0,
                DealerArrearsDeducted = deducted,
                DealerNet = -deducted,
                DealerBalance = -deducted,
            };
        }

        // Totals for one agent's or one dealer's accounts. Arrears on one
        // account reduce what is owed on the others; Withheld is capped at
        // what was earned and Owed is floored at 0 for the group as a whole.
        public static CommissionPool Pool(IEnumerable<(decimal Earned, decimal Deducted, decimal Paid)> accounts) =>
            Pool(accounts.Select(a => (a.Earned, a.Deducted, a.Paid, a.Earned)));

        // Deductible is the part of Earned that arrears may come off: all of
        // it for dealers, only the performance commission (bonus) for agents.
        public static CommissionPool Pool(IEnumerable<(decimal Earned, decimal Deducted, decimal Paid, decimal Deductible)> accounts)
        {
            decimal earned = 0, deducted = 0, paid = 0, deductible = 0;
            foreach (var a in accounts)
            {
                earned += a.Earned;
                deducted += a.Deducted;
                paid += a.Paid;
                deductible += a.Deductible;
            }

            var withheld = Math.Min(deducted, Math.Min(deductible, earned));
            return new CommissionPool
            {
                Earned = earned,
                Deducted = deducted,
                Withheld = withheld,
                Paid = paid,
                Owed = Math.Max(0, earned - withheld - paid),
            };
        }

        // An agent's arrears, on any of their accounts, come off their
        // performance commission only; the sale commission is never touched.
        public static CommissionPool PoolAgent(IEnumerable<CommissionBreakdown> accounts) =>
            Pool(accounts.Select(b => (b.AgentEarned, b.AgentArrearsDeducted, b.AgentPaid, b.AgentBonusEarned)));

        public static CommissionPool PoolDealer(IEnumerable<CommissionBreakdown> accounts) =>
            Pool(accounts.Select(b => (b.DealerCommission ?? 0, b.DealerArrearsDeducted, b.DealerPaid)));
    }

    public class CommissionInputs
    {
        public decimal Deposit { get; set; }
        public int DaysSinceStart { get; set; }
        public bool IsPastLockDate { get; set; }

        // Total paid minus amount due to date; negative means a shortfall.
        public decimal Arrears { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal? BuyingPrice { get; set; }
        public bool HasAgent { get; set; }
        public decimal AgentPaid { get; set; }
        public decimal DealerPaid { get; set; }

        // The contract has a WooCommerce order. Without one the bonus is held.
        public bool HasWooOrder { get; set; }

        // Of AgentPaid, what was paid against the bonus -- kept if the
        // account goes to collections.
        public decimal AgentBonusPaid { get; set; }

        // Set when the contract has been in collections: its latest case.
        public CollectionTerms? Collections { get; set; }

        // Set when the contract earns no commission (legacy etc.).
        public CommissionExclusion? Exclusion { get; set; }
    }

    public class CommissionBreakdown
    {
        public bool IsPastLockDate { get; set; }
        public bool HasWooOrder { get; set; }

        // The customer's shortfall; all of it is deducted.
        public decimal TrueArrears { get; set; }
        public bool IsBehind => TrueArrears > 0;

        public decimal AgentUpfront { get; set; }
        public decimal AgentBonus { get; set; }
        public bool BonusEarned { get; set; }
        // 90+ days old but the bonus is held: past the lock date and/or no
        // WooCommerce order (BonusHeldNoWooOrder says which).
        public bool BonusAtRisk { get; set; }
        public bool BonusHeldNoWooOrder { get; set; }
        public int DaysToBonus { get; set; }

        // Handed to collections (and maybe returned since): the deductions
        // are the collections figures, not TrueArrears.
        public bool InCollections { get; set; }
        public bool CollectionsReturned { get; set; }

        // Upfront + bonus at the standard rate, whether or not an agent is
        // assigned. Used as a cost in the dealer base.
        public decimal AgentCommission { get; set; }

        // Agent side; all 0 on a direct sale with no agent.
        public decimal AgentEarned { get; set; }
        // The customer's shortfall charged to the agent. It comes off
        // performance commission only, pooled across the agent's accounts.
        public decimal AgentArrearsDeducted { get; set; }
        // The 25% performance commission earned on this account (0 with no agent).
        public decimal AgentBonusEarned { get; set; }
        // This account's own arrears that come off its own performance
        // commission: min(AgentArrearsDeducted, AgentBonusEarned). The rest
        // comes off performance commission on the agent's other accounts.
        public decimal AgentArrearsWithheld { get; set; }
        public decimal AgentPaid { get; set; }
        public decimal AgentNet { get; set; }

        // Dealer side; the nullable values are null when no buying price is recorded.
        public decimal? DealerBase { get; set; }
        public decimal? DealerCommission { get; set; }
        public decimal DealerArrearsDeducted { get; set; }
        public decimal DealerPaid { get; set; }
        public decimal? DealerNet { get; set; }
        public decimal? DealerBalance { get; set; }

        // No commission for anyone (legacy etc.): every earned and paid
        // figure above is 0. With RecoverArrears the dealer arrears are
        // still deducted. The *BeforeRules figures are what was paid under
        // the old rules, for display only.
        public bool NoCommission { get; set; }
        public string? NoCommissionReason { get; set; }
        public bool RecoverArrears { get; set; }
        public decimal AgentPaidBeforeRules { get; set; }
        public decimal DealerPaidBeforeRules { get; set; }
    }

    public class CommissionPool
    {
        public decimal Earned { get; set; }
        public decimal Deducted { get; set; }
        public decimal Withheld { get; set; }
        public decimal Paid { get; set; }
        public decimal Owed { get; set; }
    }
}
