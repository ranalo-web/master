using System.Globalization;
using Ranalo.Woocommece.Api.Services;

namespace Ranalo.Services
{
    // One received M-Pesa payment, as the enrolment page's deposit check
    // looks it up (DepositSafeguardsRepository.GetDepositPaymentAsync).
    public class DepositPaymentInfo
    {
        public string MpesaCode { get; set; } = "";
        // The account it belongs to: Assign Payments if moved, else as typed on M-Pesa.
        public string? PaidTo { get; set; }
        public string? PayerName { get; set; }
        public decimal Amount { get; set; }
        public DateTime PaidAt { get; set; }
    }

    // What the enrolment page shows under the M-Pesa box for the code that
    // will be used: the one typed, else the order's own (the website's).
    // Added after 24 Dec 2026, when two payments from customers with the same first name, minutes apart were
    // put on the wrong orders. Dealers and agents see amount, time and
    // whether it was paid to this customer's ID, plus the payer's name when
    // it was (their own customer's name); only admins and approvers see who
    // paid a payment on another account, and the account (never another
    // customer's name or ID to a dealer). With the order's required deposit
    // the line also says how much is needed and turns red when it's short.
    public static class DepositLookup
    {
        public record Result(
            bool HasCode,
            string? Code,
            bool FromOrder,
            bool Received,
            string? Amount,
            string? PaidAt,
            bool OnCustomersId,
            string? PaidTo,
            string? Payer,
            List<long> SharedWith,
            string Message,
            bool Short = false);

        public static Result For(string? typedCode, string? orderCode, string? customerId, DepositPaymentInfo? payment,
            IEnumerable<OrderWithCode> ordersWithCode, long orderId, bool showDetail, decimal? requiredDeposit = null)
        {
            var typed = Clean(typedCode);
            var code = typed ?? Clean(orderCode);
            var fromOrder = typed == null && code != null;
            if (code == null)
            {
                return new Result(false, null, false, false, null, null, false, null, null, new List<long>(),
                    "No deposit code yet: type it or tap one of the payments above.");
            }

            var source = fromOrder ? "The order's code " : "";
            if (payment == null)
            {
                return new Result(true, code, fromOrder, false, null, null, false, null, null, new List<long>(),
                    $"{source}{code} hasn't been received. Check the code (letter O, not zero).");
            }

            var onId = DepositAccountRule.Matches(customerId, payment.PaidTo);
            var shared = DepositCodeSharingRule.OtherCustomersOrders(ordersWithCode, orderId, customerId);
            var amount = "KES " + payment.Amount.ToString("N0", CultureInfo.InvariantCulture);
            var paidAt = payment.PaidAt.ToString("dd MMM h:mm tt", CultureInfo.InvariantCulture);
            var payer = string.IsNullOrWhiteSpace(payment.PayerName) ? "" : $" · {payment.PayerName.Trim()}";
            var detail = showDetail ? $"{payer} · to {payment.PaidTo?.Trim()}" : onId ? payer : "";

            var held = DepositCodeSharingRule.Blocks(ordersWithCode, orderId, customerId, payment.PaidTo);
            // Dealers and agents never see the other customer's order number.
            var others = showDetail ? $"order {string.Join(", ", shared.Select(o => "#" + o))}" : "another order";
            var message = !onId
                ? $"{source}{code}: {amount} on {paidAt}{detail}. Paid to a different account, not this customer's ID. Check it's this customer's payment."
                : shared.Count > 0 && held
                    ? $"{source}{code}: {amount} on {paidAt}{detail}. It's also on {others} for another customer whose ID matches too. "
                        + (showDetail ? "An admin must sort it out." : "Contact Ranalo before enrolling.")
                    : shared.Count > 0
                        ? $"{source}{code}: {amount} on {paidAt}{detail}. Paid to this customer's ID. "
                            + (showDetail ? $"It's also on {others}: that order's code needs correcting." : "You can go ahead.")
                        : $"{source}{code}: {amount} on {paidAt}{detail}. Paid to this customer's ID.";
            if (held)
            {
                onId = false; // shown red, like the enrolment check
            }

            var isShort = false;
            if (requiredDeposit is > 0)
            {
                var needed = "KES " + requiredDeposit.Value.ToString("N0", CultureInfo.InvariantCulture);
                isShort = payment.Amount < requiredDeposit.Value;
                message += isShort
                    ? $" Deposit needed: {needed}, so it's KES {(requiredDeposit.Value - payment.Amount).ToString("N0", CultureInfo.InvariantCulture)} short. Only an admin can approve a short deposit."
                    : $" Deposit needed: {needed}.";
            }

            return new Result(true, code, fromOrder, true, amount, paidAt, onId,
                showDetail ? payment.PaidTo?.Trim() : null, showDetail || onId ? payment.PayerName?.Trim() : null, shared, message, isShort);
        }

        private static string? Clean(string? code) =>
            string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();
    }
}
