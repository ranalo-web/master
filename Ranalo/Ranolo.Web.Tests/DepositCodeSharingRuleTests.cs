using Ranalo.Woocommece.Api.Services;

namespace Ranolo.Web.Tests
{
    // One deposit code belongs to one customer.
    public class DepositCodeSharingRuleTests
    {
        [Test]
        public void Code_on_another_customers_active_order_is_caught()
        {
            // 24 Dec 2026: Customer A's QKOAAAAA01 on Customer C's 20504 and his own 20507.
            var orders = new[]
            {
                new OrderWithCode(20504, "30000002", "approved"),
                new OrderWithCode(20507, "400000001", "approved"),
            };

            Assert.That(DepositCodeSharingRule.OtherCustomersOrders(orders, 20507, "400000001"), Is.EqualTo(new long[] { 20504 }));
            Assert.That(DepositCodeSharingRule.OtherCustomersOrders(orders, 20504, "30000002"), Is.EqualTo(new long[] { 20507 }));
        }

        [Test]
        public void The_same_customers_double_order_is_not_blocked()
        {
            // Orders 18271 and 18272: the form sent twice, one payment.
            var orders = new[]
            {
                new OrderWithCode(18271, "12345678", "approval-waiting"),
                new OrderWithCode(18272, "12345678", "approval-waiting"),
            };

            Assert.That(DepositCodeSharingRule.OtherCustomersOrders(orders, 18272, "12345678"), Is.Empty);
        }

        [Test]
        public void Cancelled_and_rejected_orders_do_not_count()
        {
            var orders = new[]
            {
                new OrderWithCode(1, "11111111", "cancelled"),
                new OrderWithCode(2, "22222222", "Rejected"),
                new OrderWithCode(3, "33333333", "failed"),
                new OrderWithCode(4, "44444444", "approved"),
            };

            Assert.That(DepositCodeSharingRule.OtherCustomersOrders(orders, 4, "44444444"), Is.Empty);
        }

        [Test]
        public void An_order_with_no_ID_counts_as_another_customer()
        {
            var orders = new[] { new OrderWithCode(1, null, "approved"), new OrderWithCode(2, "22222222", "approved") };
            Assert.That(DepositCodeSharingRule.OtherCustomersOrders(orders, 2, "22222222"), Is.EqualTo(new long[] { 1 }));
        }
    
        [Test]
        public void Only_the_order_the_payment_belongs_to_goes_ahead()
        {
            // Customer A's QKOAAAAA01 was paid to his ID 400000001.
            var orders = new[]
            {
                new OrderWithCode(20504, "30000002", "approved"),
                new OrderWithCode(20507, "400000001", "approved"),
            };

            Assert.That(DepositCodeSharingRule.Blocks(orders, 20507, "400000001", "400000001"), Is.False, "Customer A's own order");
            Assert.That(DepositCodeSharingRule.Blocks(orders, 20504, "30000002", "400000001"), Is.True, "Customer C's order");
        }

        [Test]
        public void Nobody_goes_ahead_when_no_order_or_two_orders_match_the_payment()
        {
            var orders = new[] { new OrderWithCode(1, "30000002", "approved"), new OrderWithCode(2, "3000000", "approved") };

            // Paid to 30000002: order 1's ID, and order 2's ID + one digit.
            Assert.That(DepositCodeSharingRule.Blocks(orders, 1, "30000002", "30000002"), Is.True);
            // Paid to someone else entirely.
            Assert.That(DepositCodeSharingRule.Blocks(orders, 1, "30000002", "7000001"), Is.True);
        }

        [Test]
        public void An_unshared_code_never_blocks()
        {
            var orders = new[] { new OrderWithCode(20507, "400000001", "approved") };
            Assert.That(DepositCodeSharingRule.Blocks(orders, 20507, "400000001", "7000001"), Is.False);
        }
    }
}
