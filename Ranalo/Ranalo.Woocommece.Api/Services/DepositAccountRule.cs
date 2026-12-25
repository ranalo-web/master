namespace Ranalo.Woocommece.Api.Services
{
    // A contract is set up automatically only when the deposit was paid to
    // the national ID number on the application (or to that ID with one
    // extra digit 1-9, the account of a customer's second, third... Knox
    // phone). Assign Payments counts: a deposit moved onto the ID qualifies.
    //
    // On 24 Dec 2026 order 20507 (Customer A, ID 400000001) was given the
    // M-Pesa code of Customer B's daily repayment to his own account
    // 7000001, and the sync attached the new order to Customer B's 2025
    // contract 102. With this rule the codes don't match the ID, so no
    // contract is made and an admin sorts it out (an admin can still add a
    // contract by hand on any account).
    public static class DepositAccountRule
    {
        public static bool Matches(string? nationalId, string? accountNo)
        {
            var id = Normalise(nationalId);
            var account = Normalise(accountNo);
            if (id.Length == 0 || account.Length == 0)
            {
                return false;
            }

            if (account == id)
            {
                return true;
            }

            return account.Length == id.Length + 1
                && account.StartsWith(id, StringComparison.Ordinal)
                && account[^1] is >= '1' and <= '9';
        }

        // The same national ID, written the same or not. Two blanks aren't the same person.
        public static bool SameId(string? a, string? b)
        {
            var x = Normalise(a);
            return x.Length > 0 && x == Normalise(b);
        }

        // Digits only, no leading zeros: " 0400 000001" and "400000001" are the same ID.
        private static string Normalise(string? value) =>
            new string((value ?? "").Where(char.IsDigit).ToArray()).TrimStart('0');
    }
}
