using Ranalo.Services;
using Ranalo.Woocommece.Api.Services;

namespace Ranolo.Web.Tests
{
    // The line under the enrolment page's M-Pesa box.
    public class DepositLookupTests
    {
        private static readonly DepositPaymentInfo CustomerAsDeposit = new()
        {
            MpesaCode = "QKOAAAAA01", PaidTo = "400000001", PayerName = "CUSTOMER A", Amount = 3400m, PaidAt = new DateTime(2026, 12, 24, 17, 14, 0),
        };

        private static readonly DepositPaymentInfo CustomerBsRepayment = new()
        {
            MpesaCode = "QKOCCCCC03", PaidTo = "7000001", PayerName = "CUSTOMER A", Amount = 2600m, PaidAt = new DateTime(2026, 12, 24, 17, 52, 0),
        };

        [Test]
        public void Own_deposit_is_green()
        {
            var r = DepositLookup.For("QKOAAAAA01", null, "400000001", CustomerAsDeposit, Array.Empty<OrderWithCode>(), 20507, showDetail: false);

            Assert.That(r.OnCustomersId, Is.True);
            Assert.That(r.Message, Is.EqualTo("QKOAAAAA01: KES 3,400 on 24 Dec 5:14 PM · CUSTOMER A. Paid to this customer's ID."));
        }

        [Test]
        public void Someone_elses_payment_on_the_order_is_red_and_says_so()
        {
            // Customer A's order 20507 as it came from the website.
            var r = DepositLookup.For(null, "QKOCCCCC03", "400000001", CustomerBsRepayment, Array.Empty<OrderWithCode>(), 20507, showDetail: false);

            Assert.That(r.FromOrder, Is.True);
            Assert.That(r.OnCustomersId, Is.False);
            Assert.That(r.Message, Does.StartWith("The order's code QKOCCCCC03: KES 2,600"));
            Assert.That(r.Message, Does.Contain("Paid to a different account"));
        }

        [Test]
        public void A_dealer_never_sees_who_paid_or_the_other_account()
        {
            var r = DepositLookup.For(null, "QKOCCCCC03", "400000001", CustomerBsRepayment, Array.Empty<OrderWithCode>(), 20507, showDetail: false);

            Assert.That(r.Message, Does.Not.Contain("7000001"));
            Assert.That(r.Message, Does.Not.Contain("CUSTOMER A"));
            Assert.That(r.PaidTo, Is.Null);
            Assert.That(r.Payer, Is.Null);
        }

        [Test]
        public void An_admin_sees_who_paid_and_where()
        {
            var r = DepositLookup.For(null, "QKOCCCCC03", "400000001", CustomerBsRepayment, Array.Empty<OrderWithCode>(), 20507, showDetail: true);

            Assert.That(r.Message, Does.Contain("CUSTOMER A · to 7000001"));
        }

        [Test]
        public void A_code_also_on_another_customers_order_names_it()
        {
            var orders = new[] { new OrderWithCode(20504, "30000002", "approved"), new OrderWithCode(20507, "400000001", "approved") };

            var r = DepositLookup.For("QKOAAAAA01", null, "400000001", CustomerAsDeposit, orders, 20507, showDetail: true);

            // Customer A's own order: it's his payment, so it can go ahead (green),
            // and staff see the other order to correct.
            Assert.That(r.SharedWith, Is.EqualTo(new long[] { 20504 }));
            Assert.That(r.OnCustomersId, Is.True);
            Assert.That(r.Message, Does.Contain("It's also on order #20504: that order's code needs correcting."));
        }

        [Test]
        public void A_dealer_never_sees_the_other_customers_order()
        {
            var orders = new[] { new OrderWithCode(20504, "30000002", "approved"), new OrderWithCode(20507, "400000001", "approved") };

            var r = DepositLookup.For("QKOAAAAA01", null, "400000001", CustomerAsDeposit, orders, 20507, showDetail: false);

            Assert.That(r.OnCustomersId, Is.True);
            Assert.That(r.Message, Does.EndWith("Paid to this customer's ID. You can go ahead."));
            Assert.That(r.Message, Does.Not.Contain("20504"));
        }

        [Test]
        public void A_code_not_received_says_check_it()
        {
            var r = DepositLookup.For("QK0AAAAA01", null, "400000001", null, Array.Empty<OrderWithCode>(), 20507, showDetail: false);

            Assert.That(r.Received, Is.False);
            Assert.That(r.Message, Does.Contain("hasn't been received"));
        }

        [Test]
        public void No_code_anywhere_asks_for_one()
        {
            var r = DepositLookup.For(null, null, "400000001", null, Array.Empty<OrderWithCode>(), 20507, showDetail: false);
            Assert.That(r.HasCode, Is.False);
        }
    
        [Test]
        public void A_dealer_sees_the_payers_name_only_when_its_on_the_customers_id()
        {
            var onId = DepositLookup.For("QKOAAAAA01", null, "400000001", CustomerAsDeposit, Array.Empty<OrderWithCode>(), 20507, showDetail: false);
            Assert.That(onId.Message, Does.Contain("· CUSTOMER A"));
            Assert.That(onId.Message, Does.Not.Contain("400000001"));

            // Customer B's repayment, typed on Customer A's order: no name, no account.
            var customerB = new DepositPaymentInfo { MpesaCode = "QKOCCCCC03", PaidTo = "7000001", PayerName = "CUSTOMER B", Amount = 2600m, PaidAt = new DateTime(2026, 12, 24, 17, 52, 0) };
            var wrong = DepositLookup.For("QKOCCCCC03", null, "400000001", customerB, Array.Empty<OrderWithCode>(), 20507, showDetail: false);
            Assert.That(wrong.Message, Does.Not.Contain("CUSTOMER B").And.Not.Contain("7000001"));
            Assert.That(wrong.Payer, Is.Null);
        }

        [Test]
        public void The_line_says_the_deposit_needed_and_flags_a_short_one()
        {
            var enough = DepositLookup.For("QKOAAAAA01", null, "400000001", CustomerAsDeposit, Array.Empty<OrderWithCode>(), 20507, showDetail: false, requiredDeposit: 3400m);
            Assert.That(enough.Short, Is.False);
            Assert.That(enough.Message, Does.EndWith("Deposit needed: KES 3,400."));

            var shortOne = DepositLookup.For("QKOAAAAA01", null, "400000001", CustomerAsDeposit, Array.Empty<OrderWithCode>(), 20507, showDetail: false, requiredDeposit: 4000m);
            Assert.That(shortOne.Short, Is.True);
            Assert.That(shortOne.Message, Does.Contain("Deposit needed: KES 4,000, so it's KES 600 short."));
        }
    }
}
