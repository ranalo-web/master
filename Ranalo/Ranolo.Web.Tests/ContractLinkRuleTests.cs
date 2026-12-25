using Ranalo.Woocommece.Api.Services;

namespace Ranolo.Web.Tests
{
    // An order is never put on a contract another order holds.
    public class ContractLinkRuleTests
    {
        [Test]
        public void A_new_contract_can_be_linked()
        {
            Assert.That(ContractLinkRule.MayLink(new long[0], 20507), Is.True);
        }

        [Test]
        public void The_same_order_can_be_linked_again()
        {
            Assert.That(ContractLinkRule.MayLink(new long[] { 20507 }, 20507), Is.True);
        }

        [Test]
        public void Another_customers_contract_is_never_reused()
        {
            // 24 Dec 2026: contract 102 belonged to Customer B's order 17981;
            // Customer A's order 20507 was attached to it.
            Assert.That(ContractLinkRule.MayLink(new long[] { 17981 }, 20507), Is.False);
            Assert.That(ContractLinkRule.MayLink(new long[] { 17981, 20507 }, 20507), Is.False);
        }
    
        [Test]
        public void A_contract_made_for_this_order_is_linked()
        {
            // Customer C: order 13:22 Kenya time, contract 818 created 10:58 UTC.
            Assert.That(ContractLinkRule.MayLink(new long[0], 20504,
                new DateTime(2026, 12, 24, 10, 58, 10), new DateTime(2026, 12, 24, 13, 22, 8)), Is.True);
        }

        [Test]
        public void An_older_contract_with_no_order_is_never_reused()
        {
            // An open contract from before the order came in, no order linked.
            Assert.That(ContractLinkRule.MayLink(new long[0], 20507,
                new DateTime(2025, 5, 7, 17, 32, 0), new DateTime(2026, 12, 24, 17, 50, 32)), Is.False);
        }

        [Test]
        public void A_contract_with_no_creation_date_is_never_reused()
        {
            // Contract 102 has no Created date.
            Assert.That(ContractLinkRule.MayLink(new long[0], 20507, null, new DateTime(2026, 12, 24, 17, 50, 32)), Is.False);
        }

        [Test]
        public void A_few_minutes_of_clock_drift_is_allowed()
        {
            var orderKenya = new DateTime(2026, 12, 24, 13, 22, 0);
            Assert.That(ContractLinkRule.MayLink(new long[0], 1, orderKenya.AddHours(-3).AddMinutes(-9), orderKenya), Is.True);
            Assert.That(ContractLinkRule.MayLink(new long[0], 1, orderKenya.AddHours(-3).AddMinutes(-11), orderKenya), Is.False);
        }

        [Test]
        public void An_admin_adding_by_hand_is_only_held_to_the_other_order_rule()
        {
            Assert.That(ContractLinkRule.MayLink(new long[0], 20507, null, null), Is.True);
            Assert.That(ContractLinkRule.MayLink(new long[] { 17981 }, 20507, null, null), Is.False);
        }
    }
}
