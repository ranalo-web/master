using Ranalo.Services;

namespace Ranolo.Web.Tests
{
    // The single commission formula used by every commission page and card.
    public class CommissionCalculatorTests
    {
        private static CommissionInputs Account(
            decimal deposit = 4_000m, int days = 100, bool pastLock = false, decimal arrears = 0m,
            decimal totalPaid = 12_000m, decimal? buyingPrice = 10_000m, bool hasAgent = true,
            decimal agentPaid = 0m, decimal dealerPaid = 0m, bool hasWooOrder = true) => new()
        {
            HasWooOrder = hasWooOrder,
            Deposit = deposit,
            DaysSinceStart = days,
            IsPastLockDate = pastLock,
            Arrears = arrears,
            TotalPaid = totalPaid,
            BuyingPrice = buyingPrice,
            HasAgent = hasAgent,
            AgentPaid = agentPaid,
            DealerPaid = dealerPaid,
        };

        [Test]
        public void BeforeNinetyDays_AgentGetsUpfrontOnly()
        {
            var c = CommissionCalculator.Calculate(Account(days: 60));

            Assert.That(c.AgentUpfront, Is.EqualTo(2_000m));
            Assert.That(c.AgentBonus, Is.EqualTo(0m));
            Assert.That(c.BonusEarned, Is.False);
            Assert.That(c.DaysToBonus, Is.EqualTo(30));
        }

        [Test]
        public void AfterNinetyDaysAndPerforming_AgentGetsBonus()
        {
            var c = CommissionCalculator.Calculate(Account(days: 100));

            Assert.That(c.AgentEarned, Is.EqualTo(3_000m));
            Assert.That(c.BonusEarned, Is.True);
            Assert.That(c.BonusAtRisk, Is.False);
        }

        [Test]
        public void PastLockDate_BonusHeld_ArrearsNeverTouchTheSaleCommission()
        {
            var c = CommissionCalculator.Calculate(Account(days: 100, pastLock: true, arrears: -800m, totalPaid: 20_000m));

            Assert.That(c.BonusEarned, Is.False);
            Assert.That(c.BonusAtRisk, Is.True);
            Assert.That(c.AgentEarned, Is.EqualTo(2_000m));
            Assert.That(c.AgentArrearsDeducted, Is.EqualTo(800m));
            // No bonus earned, so nothing to take the arrears from: the 50% sale commission stands.
            Assert.That(c.AgentArrearsWithheld, Is.EqualTo(0m));
            Assert.That(c.AgentNet, Is.EqualTo(2_000m));
            // Dealer base = 20,000 - 10,000 - 2,000 = 8,000 -> 30% = 2,400, minus 800 arrears.
            Assert.That(c.DealerCommission, Is.EqualTo(2_400m));
            Assert.That(c.DealerArrearsDeducted, Is.EqualTo(800m));
            Assert.That(c.DealerNet, Is.EqualTo(1_600m));
        }

        [Test]
        public void Arrears_ComeOffTheBonusOnly()
        {
            // Deposit 4,000: upfront 2,000 + bonus 1,000. Behind by 600 (lock
            // date still ahead, so the bonus is earned).
            var small = CommissionCalculator.Calculate(Account(days: 100, arrears: -600m));
            Assert.That(small.AgentBonusEarned, Is.EqualTo(1_000m));
            Assert.That(small.AgentArrearsWithheld, Is.EqualTo(600m));
            Assert.That(small.AgentNet, Is.EqualTo(2_400m));

            // Behind by 5,000: only the 1,000 bonus is held, the 2,000 upfront is kept.
            var big = CommissionCalculator.Calculate(Account(days: 100, arrears: -5_000m));
            Assert.That(big.AgentArrearsDeducted, Is.EqualTo(5_000m));
            Assert.That(big.AgentArrearsWithheld, Is.EqualTo(1_000m));
            Assert.That(big.AgentNet, Is.EqualTo(2_000m));
            // The dealer still carries the whole shortfall.
            Assert.That(big.DealerArrearsDeducted, Is.EqualTo(5_000m));
        }

        [Test]
        public void PoolAgent_ArrearsComeOffBonusesOnAllAccounts_NeverTheUpfront()
        {
            // A: 100 days, bonus earned, not behind. B: 30 days, behind by 1,500.
            var a = CommissionCalculator.Calculate(Account(days: 100));
            var b = CommissionCalculator.Calculate(Account(days: 30, arrears: -1_500m));

            var pool = CommissionCalculator.PoolAgent(new[] { a, b });

            // Earned 3,000 + 2,000; only A's 1,000 bonus can be held.
            Assert.That(pool.Earned, Is.EqualTo(5_000m));
            Assert.That(pool.Withheld, Is.EqualTo(1_000m));
            Assert.That(pool.Owed, Is.EqualTo(4_000m));
        }

        [Test]
        public void PoolDealer_StillDeductsFromTheWholeCommission()
        {
            var pool = CommissionCalculator.Pool(new[] { (2_000m, 1_500m, 0m) });
            Assert.That(pool.Withheld, Is.EqualTo(1_500m));
            Assert.That(pool.Owed, Is.EqualTo(500m));
        }

        [Test]
        public void ShortfallBeforeLockDate_IsStillDeducted()
        {
            // Behind, but the lock date is still ahead: lock dates aren't a
            // reliable sign of being behind, so the whole shortfall comes off.
            var c = CommissionCalculator.Calculate(Account(pastLock: false, arrears: -800m));

            Assert.That(c.AgentArrearsDeducted, Is.EqualTo(800m));
            Assert.That(c.DealerArrearsDeducted, Is.EqualTo(800m));
            Assert.That(c.IsBehind, Is.True);
        }

        [Test]
        public void NoWooOrder_BonusHeldButUpfrontPaid()
        {
            var c = CommissionCalculator.Calculate(Account(days: 100, hasWooOrder: false));

            Assert.That(c.AgentUpfront, Is.EqualTo(2_000m));
            Assert.That(c.BonusEarned, Is.False);
            Assert.That(c.BonusAtRisk, Is.True);
            Assert.That(c.BonusHeldNoWooOrder, Is.True);
            Assert.That(c.AgentEarned, Is.EqualTo(2_000m));
        }

        [Test]
        public void NoWooOrder_BeforeNinetyDays_IsNotYetHeld()
        {
            var c = CommissionCalculator.Calculate(Account(days: 60, hasWooOrder: false));

            Assert.That(c.BonusAtRisk, Is.False);
            Assert.That(c.BonusHeldNoWooOrder, Is.False);
        }

        [Test]
        public void DealerCommission_GrowsWithEachPaymentAndNeverGoesNegative()
        {
            var early = CommissionCalculator.Calculate(Account(totalPaid: 12_000m));
            var later = CommissionCalculator.Calculate(Account(totalPaid: 20_000m));

            // 12,000 - 10,000 - 3,000 = -1,000 -> nothing yet.
            Assert.That(early.DealerBase, Is.EqualTo(-1_000m));
            Assert.That(early.DealerCommission, Is.EqualTo(0m));
            // 20,000 - 10,000 - 3,000 = 7,000 -> 30% = 2,100.
            Assert.That(later.DealerCommission, Is.EqualTo(2_100m));
        }

        [Test]
        public void MissingBuyingPrice_NoDealerCommissionOrDeduction()
        {
            var c = CommissionCalculator.Calculate(Account(buyingPrice: null, pastLock: true, arrears: -500m));

            Assert.That(c.DealerCommission, Is.Null);
            Assert.That(c.DealerBalance, Is.Null);
            Assert.That(c.DealerArrearsDeducted, Is.EqualTo(0m));
            Assert.That(c.AgentArrearsDeducted, Is.EqualTo(500m));
        }

        [Test]
        public void DirectSale_NoAgentPayoutButAgentCommissionStillCostsTheDealer()
        {
            var c = CommissionCalculator.Calculate(Account(hasAgent: false, totalPaid: 20_000m));

            Assert.That(c.AgentEarned, Is.EqualTo(0m));
            Assert.That(c.AgentNet, Is.EqualTo(0m));
            Assert.That(c.DealerCommission, Is.EqualTo(2_100m));
        }

        [Test]
        public void Pool_CapsWithheldAndFloorsOwed()
        {
            var pool = CommissionCalculator.Pool(new[]
            {
                (Earned: 3_000m, Deducted: 0m, Paid: 1_000m),
                (Earned: 1_000m, Deducted: 5_000m, Paid: 0m),
            });

            Assert.That(pool.Earned, Is.EqualTo(4_000m));
            Assert.That(pool.Withheld, Is.EqualTo(4_000m));
            Assert.That(pool.Owed, Is.EqualTo(0m));
        }
    }
}
