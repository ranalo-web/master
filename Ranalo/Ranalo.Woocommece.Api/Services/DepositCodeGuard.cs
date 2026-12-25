namespace Ranalo.Woocommece.Api.Services
{
    // The order sync re-reads changed WooCommerce orders every 5 minutes and
    // used to overwrite the deposit M-Pesa code with WooCommerce's every
    // time. Order 19928 was enrolled with its deposit found (UJPEOBI5XU) and
    // later held UJPEOB15XU, a code nobody paid, so no contract was made and
    // the phone would have relocked (2026-10-26). A code we've received a
    // payment for is now kept over one we haven't.
    //
    // Nor over another customer's payment: on 24 Dec 2026 Customer C's
    // enrolled order 20504 (ID 30000002) was edited on the website to Customer A
    // Customer A's deposit, paid to his ID 400000001, and the sync took it. A
    // received code is now only replaced by a received code paid to the
    // national ID on the application (DepositAccountRule); a correction to
    // the customer's own payment still goes through.
    public static class DepositCodeGuard
    {
        // The code to save on an order already in our database.
        // incomingOnApplicantsId: the incoming code was paid to the order's
        // national ID (after Assign Payments); only looked at when both
        // codes have been received.
        public static string? CodeToSave(string? existing, string? incoming, bool existingReceived, bool incomingReceived,
            bool incomingOnApplicantsId = true)
        {
            if (Same(existing, incoming))
            {
                return incoming;
            }

            if (existingReceived && !incomingReceived)
            {
                return existing;
            }

            return existingReceived && !incomingOnApplicantsId ? existing : incoming;
        }

        // The website's code when the sync kept a different one, else null
        // (they agree, or the website sent none).
        public static string? Refused(string? saved, string? website) =>
            string.IsNullOrWhiteSpace(website) || Same(saved, website) ? null : website.Trim();

        public static bool Same(string? a, string? b) =>
            string.Equals(a?.Trim() ?? "", b?.Trim() ?? "", StringComparison.OrdinalIgnoreCase);
    }
}
