using System.Globalization;
using Ranalo.Woocommece.Api.Services;

namespace Ranalo.Services
{
    // An order related to the one on screen: it shares its deposit code,
    // its national ID or its contract. Loaded by
    // DeviceLockRepository.GetRelatedOrdersAsync.
    public class RelatedOrder
    {
        public long OrderId { get; set; }
        public string? NationalId { get; set; }
        public string? Status { get; set; }
        public string? MpesaDepositRef { get; set; }
        public int? ContractId { get; set; }
    }

    // The open contract already on the account a deposit was paid to.
    public class OpenContractOnAccount
    {
        public int ContractId { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? Created { get; set; }
        public List<long> OrderIds { get; set; } = new();
    }

    // Red warnings on the order page and the enrolment screen. They explain why an order is held
    // by the deposit checks added after the 24 Dec 2026 mix-up (Customer A,
    // Customer B, Customer C): DepositAccountRule,
    // DepositCodeSharingRule and ContractLinkRule. No I/O.
    //
    // staff = admins and approvers: the full story, with the other
    // customer's order, account and contract. Everyone else (dealers,
    // agents, anyone enrolling) gets what to fix, never another customer's
    // name, ID, account or order.
    public static class OrderDepositWarnings
    {
        // refusedCode / refusedPaidTo: a website code the sync refused to
        // take (DepositCodeGuard) and the account it was paid to (null if
        // it hasn't been received).
        public static List<string> For(long orderId, string? nationalId, string? depositCode, string? depositPaidTo,
            IReadOnlyCollection<RelatedOrder> related, string? refusedCode = null, string? refusedPaidTo = null,
            OpenContractOnAccount? openContract = null, DateTime? orderCreatedKenya = null, bool staff = true)
        {
            var warnings = new List<string>();

            if (!string.IsNullOrWhiteSpace(refusedCode))
            {
                var why = refusedPaidTo == null
                    ? "that code hasn't been received (check it: letter O, not zero)"
                    : $"it was paid to account {refusedPaidTo}, not this customer's ID {nationalId}";
                var kept = string.IsNullOrWhiteSpace(depositCode) ? "no code" : depositCode.Trim();
                warnings.Add(staff
                    ? $"The website has M-Pesa {refusedCode.Trim()} on this order, but {why}, so the app kept {kept}. "
                        + "If the website's code is right, move that payment to the customer's ID with Assign Payments, then save the order on the website again."
                    : $"The M-Pesa code {refusedCode.Trim()} entered on the website for this order wasn't accepted: "
                        + (refusedPaidTo == null ? "it hasn't been received (check it: letter O, not zero)." : "it wasn't paid to this customer's ID number.")
                        + " Check the code with the customer, then contact Ranalo.");
            }
            var code = string.IsNullOrWhiteSpace(depositCode) ? null : depositCode.Trim();
            var self = related.FirstOrDefault(o => o.OrderId == orderId);
            var others = related.Where(o => o.OrderId != orderId && DepositCodeSharingRule.IsActive(o.Status)).ToList();

            if (code != null && depositPaidTo != null && !DepositAccountRule.Matches(nationalId, depositPaidTo))
            {
                warnings.Add(staff
                    ? $"M-Pesa {code} was paid to account {depositPaidTo}, not this customer's ID {nationalId}. "
                        + "No contract will be set up from it. Check the code is this customer's, or move the payment to their ID with Assign Payments."
                    : $"The deposit M-Pesa code {code} wasn't paid to this customer's ID number. "
                        + "Check the code with the customer. No contract can be set up until Ranalo confirms the payment.");
            }

            if (code != null)
            {
                var shared = DepositCodeSharingRule.OtherCustomersOrders(
                    others.Where(o => SameCode(o.MpesaDepositRef, code))
                        .Select(o => new OrderWithCode(o.OrderId, o.NationalId, o.Status)),
                    orderId, nationalId);
                if (shared.Count > 0)
                {
                    var owner = depositPaidTo != null && DepositAccountRule.Matches(nationalId, depositPaidTo);
                    if (staff)
                    {
                        warnings.Add(owner
                            ? $"M-Pesa {code} is also on {Orders(shared)} for another customer. It was paid to this customer's ID, so this order can go ahead: correct the code on the other order."
                            : $"M-Pesa {code} is also on {Orders(shared)} for another customer. This order can't be enrolled or get a contract from it until its code is corrected.");
                    }
                    else if (!owner)
                    {
                        // The owner's order goes ahead: nothing for its dealer to fix.
                        warnings.Add($"The deposit M-Pesa code {code} is also on another customer's order. "
                            + "Check the code with the customer. This order can't be enrolled until it's corrected.");
                    }
                }
            }

            if (self?.ContractId is int contractId)
            {
                var onContract = others
                    .Where(o => o.ContractId == contractId && !DepositAccountRule.SameId(o.NationalId, nationalId))
                    .Select(o => o.OrderId).OrderBy(o => o).ToList();
                if (onContract.Count > 0)
                {
                    warnings.Add(staff
                        ? $"This order is on contract {contractId}, which also belongs to {Orders(onContract)} for another customer. One of them is on the wrong contract."
                        : "This order's contract needs checking by Ranalo before going further.");
                }
            }

            // No contract yet, but the account already has an older open
            // contract the app won't add this sale to (ContractLinkRule).
            if (self?.ContractId == null && openContract != null && depositPaidTo != null
                && DepositAccountRule.Matches(nationalId, depositPaidTo)
                && !ContractLinkRule.MayLink(openContract.OrderIds, orderId, openContract.Created, orderCreatedKenya))
            {
                var started = openContract.StartDate.HasValue ? $" (started {openContract.StartDate:dd MMM yyyy})" : "";
                var owner = openContract.OrderIds.Count > 0 ? $", which belongs to {Orders(openContract.OrderIds.OrderBy(o => o).ToList())}" : "";
                warnings.Add(staff
                    ? $"Account {depositPaidTo} already has open contract {openContract.ContractId}{started}{owner}. "
                        + "The app won't add this new sale to an older contract. If it's the customer's second phone, move the deposit to their second account (their ID with one more digit) with Assign Payments."
                    : "This customer already has an open loan on their ID number, so no new contract can be set up on it. "
                        + "For a second phone the deposit must go to their second account (their ID number with one more digit). Contact Ranalo.");
            }

            // A second open order for the same ID with no contract: probably
            // the form sent twice (Customer A's 20506 next to 20507).
            var duplicates = others
                .Where(o => o.ContractId == null && self?.ContractId == null
                    && DepositAccountRule.SameId(o.NationalId, nationalId)
                    && (string.IsNullOrWhiteSpace(o.MpesaDepositRef) || code == null || SameCode(o.MpesaDepositRef, code)))
                .Select(o => o.OrderId).OrderBy(o => o).ToList();
            if (duplicates.Count > 0)
            {
                warnings.Add(staff
                    ? $"{Orders(duplicates, capital: true)} for the same ID {(duplicates.Count == 1 ? "is" : "are")} also open with no contract. If it's a duplicate, cancel it so nobody enrols against it."
                    : $"This customer has another open order ({string.Join(", ", duplicates.Select(i => "#" + i.ToString(CultureInfo.InvariantCulture)))}) with no contract. If it's a duplicate, ask Ranalo to cancel it.");
            }

            return warnings;
        }

        private static bool SameCode(string? a, string b) =>
            string.Equals(a?.Trim(), b, StringComparison.OrdinalIgnoreCase);

        private static string Orders(IReadOnlyCollection<long> ids, bool capital = false) =>
            (ids.Count == 1 ? (capital ? "Order" : "order") : (capital ? "Orders" : "orders")) + " "
            + string.Join(", ", ids.Select(i => "#" + i.ToString(CultureInfo.InvariantCulture)));
    }
}
