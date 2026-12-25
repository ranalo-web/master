using Ranalo.Woocommece.Api.Services;

namespace Ranolo.Web.Tests
{
    // An automatic contract only goes on the national ID on the application.
    public class DepositAccountRuleTests
    {
        [Test]
        public void Deposit_paid_to_the_applicants_ID_matches()
        {
            // Customer A paid QKOAAAAA01 to his own ID.
            Assert.That(DepositAccountRule.Matches("400000001", "400000001"), Is.True);
            // Customer C, QKOBBBBB02.
            Assert.That(DepositAccountRule.Matches("30000002", "30000002"), Is.True);
        }

        [Test]
        public void Someone_elses_payment_does_not_match()
        {
            // 24 Dec 2026: Customer A's order carried Customer B's repayment
            // to account 7000001, and was attached to Customer B's contract 102.
            Assert.That(DepositAccountRule.Matches("400000001", "7000001"), Is.False);
            // Customer C's order carried Customer A's deposit.
            Assert.That(DepositAccountRule.Matches("30000002", "400000001"), Is.False);
        }

        [Test]
        public void A_Nuovo_device_number_does_not_match()
        {
            // Order 19806: contract 800 on Nuovo device 9000001, ID 50000005.
            Assert.That(DepositAccountRule.Matches("50000005", "9000001"), Is.False);
        }

        [Test]
        public void The_ID_with_one_extra_digit_matches_a_second_phone()
        {
            Assert.That(DepositAccountRule.Matches("30000002", "300000021"), Is.True);
            Assert.That(DepositAccountRule.Matches("30000002", "300000029"), Is.True);
        }

        [Test]
        public void Other_lookalikes_do_not_match()
        {
            Assert.That(DepositAccountRule.Matches("30000002", "300000020"), Is.False, "extra digit 0");
            Assert.That(DepositAccountRule.Matches("30000002", "3000000212"), Is.False, "two extra digits");
            Assert.That(DepositAccountRule.Matches("30000002", "3000000"), Is.False, "a digit short");
            Assert.That(DepositAccountRule.Matches("30000002", "130000002"), Is.False, "digit in front");
        }

        [Test]
        public void Spaces_and_leading_zeros_are_ignored()
        {
            Assert.That(DepositAccountRule.Matches(" 30000002 ", "30000002"), Is.True);
            Assert.That(DepositAccountRule.Matches("030000002", "30000002"), Is.True);
            Assert.That(DepositAccountRule.Matches("30 000 002", "30000002"), Is.True);
        }

        [Test]
        public void Missing_ID_or_account_never_matches()
        {
            Assert.That(DepositAccountRule.Matches(null, "30000002"), Is.False);
            Assert.That(DepositAccountRule.Matches("", "30000002"), Is.False);
            Assert.That(DepositAccountRule.Matches("30000002", null), Is.False);
            Assert.That(DepositAccountRule.Matches("000", "0"), Is.False);
        }
    }
}
