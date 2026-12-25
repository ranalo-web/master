using Ranalo.Services;

namespace Ranolo.Web.Tests
{
    // The red box on the order page that explains a held order.
    public class OrderDepositWarningsTests
    {
        private static RelatedOrder O(long id, string nid, string? code = null, int? contract = null, string status = "approved") =>
            new() { OrderId = id, NationalId = nid, MpesaDepositRef = code, ContractId = contract, Status = status };

        [Test]
        public void Clean_order_has_no_warnings()
        {
            var related = new[] { O(20507, "400000001", "QKOAAAAA01", 819) };
            Assert.That(OrderDepositWarnings.For(20507, "400000001", "QKOAAAAA01", "400000001", related), Is.Empty);
        }

        [Test]
        public void CustomerAs_order_as_it_was_shows_every_problem()
        {
            // Order 20507 with Customer B's repayment code, on Customer B's
            // contract 102, next to the duplicate 20506.
            var related = new[]
            {
                O(20507, "400000001", "QKOCCCCC03", 102),
                O(17981, "60000006", "QKOEEEEE05", 102),
            };

            var w = OrderDepositWarnings.For(20507, "400000001", "QKOCCCCC03", "7000001", related);

            Assert.That(w, Has.Some.Contains("was paid to account 7000001, not this customer's ID 400000001"));
            Assert.That(w, Has.Some.Contains("contract 102, which also belongs to order #17981"));
        }

        [Test]
        public void CustomerCs_order_with_CustomerAs_code_shows_the_shared_code()
        {
            var related = new[]
            {
                O(20504, "30000002", "QKOAAAAA01", 818),
                O(20507, "400000001", "QKOAAAAA01"),
            };

            var w = OrderDepositWarnings.For(20504, "30000002", "QKOAAAAA01", "400000001", related);

            Assert.That(w, Has.Some.Contains("paid to account 400000001"));
            Assert.That(w, Has.Some.Contains("also on order #20507 for another customer. This order can't be enrolled"));
        }

        [Test]
        public void Open_duplicate_order_for_the_same_ID_is_pointed_out()
        {
            var related = new[]
            {
                O(20507, "400000001", "QKOAAAAA01"),
                O(20506, "400000001"),
            };

            var w = OrderDepositWarnings.For(20507, "400000001", "QKOAAAAA01", "400000001", related);

            Assert.That(w, Has.Some.Contains("Order #20506 for the same ID is also open with no contract"));
        }

        [Test]
        public void Repeat_customer_with_a_contract_is_not_a_duplicate()
        {
            // An earlier phone already on contract: not a duplicate.
            var related = new[]
            {
                O(20600, "400000001", "ABCDEF1234"),
                O(20507, "400000001", "QKOAAAAA01", 819),
            };

            Assert.That(OrderDepositWarnings.For(20600, "400000001", "ABCDEF1234", "4000000011", related), Is.Empty);
        }

        [Test]
        public void Cancelled_orders_are_ignored()
        {
            var related = new[]
            {
                O(20507, "400000001", "QKOAAAAA01"),
                O(20506, "400000001", status: "rejected"),
                O(20504, "30000002", "QKOAAAAA01", status: "cancelled"),
            };

            Assert.That(OrderDepositWarnings.For(20507, "400000001", "QKOAAAAA01", "400000001", related), Is.Empty);
        }
    
        [Test]
        public void Refused_website_code_explains_why_the_app_kept_its_own()
        {
            // Customer C's order: the website was edited to Customer A's deposit.
            var related = new[] { O(20504, "30000002", "QKOBBBBB02", 818) };

            var w = OrderDepositWarnings.For(20504, "30000002", "QKOBBBBB02", "30000002", related,
                refusedCode: "QKOAAAAA01", refusedPaidTo: "400000001");

            Assert.That(w, Has.Count.EqualTo(1));
            Assert.That(w[0], Does.StartWith("The website has M-Pesa QKOAAAAA01 on this order, but it was paid to account 400000001, not this customer's ID 30000002, so the app kept QKOBBBBB02."));
        }

        [Test]
        public void Refused_code_not_received_says_check_it()
        {
            var related = new[] { O(20504, "30000002", "QKOBBBBB02", 818) };

            var w = OrderDepositWarnings.For(20504, "30000002", "QKOBBBBB02", "30000002", related, refusedCode: "QK0BBBBB02");

            Assert.That(w[0], Does.Contain("hasn't been received"));
        }
    
        [Test]
        public void An_older_contract_on_the_account_explains_why_no_contract()
        {
            // A repeat customer paid a second phone's deposit to their ID,
            // where their first loan (order 19000, 2025) is still open.
            var related = new[] { O(20600, "400000001", "ABCDEF1234") };
            var open = new OpenContractOnAccount
            {
                ContractId = 700, StartDate = new DateTime(2025, 6, 1), Created = new DateTime(2025, 6, 1), OrderIds = new List<long> { 19000 },
            };

            var w = OrderDepositWarnings.For(20600, "400000001", "ABCDEF1234", "400000001", related,
                openContract: open, orderCreatedKenya: new DateTime(2026, 12, 26, 10, 0, 0));

            Assert.That(w, Has.Some.Contains("Account 400000001 already has open contract 700 (started 01 Jun 2025), which belongs to order #19000"));
        }

        [Test]
        public void A_contract_made_for_this_order_is_not_warned_about()
        {
            var related = new[] { O(20504, "30000002", "QKOBBBBB02") };
            var open = new OpenContractOnAccount { ContractId = 818, Created = new DateTime(2026, 12, 24, 10, 58, 10) };

            var w = OrderDepositWarnings.For(20504, "30000002", "QKOBBBBB02", "30000002", related,
                openContract: open, orderCreatedKenya: new DateTime(2026, 12, 24, 13, 22, 8));

            Assert.That(w, Is.Empty);
        }
    
        [Test]
        public void Dealers_get_what_to_fix_but_never_another_customers_details()
        {
            // Customer C's order seen by her dealer: Customer A's code, paid to his ID, on it too.
            var related = new[]
            {
                O(20504, "30000002", "QKOAAAAA01"),
                O(20507, "400000001", "QKOAAAAA01"),
            };

            var w = OrderDepositWarnings.For(20504, "30000002", "QKOAAAAA01", "400000001", related,
                refusedCode: "ULOXXXXXXX", refusedPaidTo: "7000001", staff: false);

            Assert.That(w, Has.Count.EqualTo(3));
            Assert.That(w, Has.Some.Contains("wasn't paid to this customer's ID number"));
            Assert.That(w, Has.Some.Contains("also on another customer's order"));
            foreach (var line in w)
            {
                Assert.That(line, Does.Not.Contain("20507").And.Not.Contain("400000001").And.Not.Contain("7000001"));
            }
        }

        [Test]
        public void The_payments_owner_dealer_sees_nothing_to_fix()
        {
            var related = new[] { O(20504, "30000002", "QKOAAAAA01"), O(20507, "400000001", "QKOAAAAA01") };

            var w = OrderDepositWarnings.For(20507, "400000001", "QKOAAAAA01", "400000001", related, staff: false);

            Assert.That(w, Is.Empty);
        }
    }
}
