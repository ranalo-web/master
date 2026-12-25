namespace Ranalo.Woocommece.Api.Services
{
    public record OrderWithCode(long OrderId, string? NationalId, string? Status);

    // One deposit code belongs to one customer. On 24 Dec 2026 Customer A's
    // deposit QKOAAAAA01 sat on Customer C's order 20504 as well as his
    // own 20507. When a code is on active orders of different national IDs,
    // the order whose ID the payment went into (Customer A's) goes ahead; the
    // others get no contract and can't be enrolled until their code is
    // fixed. If no order's ID, or more than one, matches the payment, all
    // of them are held.
    //
    // The same customer's own double order (the form sent twice, e.g. 18271
    // and 18272 with one code) is not blocked: same ID, one payment.
    public static class DepositCodeSharingRule
    {
        // Orders that no longer count.
        public static readonly string[] InactiveStatuses =
            { "cancelled", "rejected", "failed", "refunded", "trash", "checkout-draft" };

        public static bool IsActive(string? status) =>
            !InactiveStatuses.Contains((status ?? "").Trim(), StringComparer.OrdinalIgnoreCase);

        // Whether this order is held because another customer's order
        // carries the same code. paidTo: the account the payment went into
        // (after Assign Payments).
        public static bool Blocks(IEnumerable<OrderWithCode> ordersWithCode, long orderId, string? nationalId, string? paidTo)
        {
            var list = ordersWithCode.ToList();
            var others = list.Where(o => o.OrderId != orderId && IsActive(o.Status) && !DepositAccountRule.SameId(o.NationalId, nationalId)).ToList();
            if (others.Count == 0)
            {
                return false;
            }

            var isOwner = DepositAccountRule.Matches(nationalId, paidTo);
            var anotherOwner = others.Any(o => DepositAccountRule.Matches(o.NationalId, paidTo));
            return !isOwner || anotherOwner;
        }

        // Other active orders carrying the code for a different customer.
        public static List<long> OtherCustomersOrders(IEnumerable<OrderWithCode> ordersWithCode, long orderId, string? nationalId) =>
            ordersWithCode
                .Where(o => o.OrderId != orderId && IsActive(o.Status) && !DepositAccountRule.SameId(o.NationalId, nationalId))
                .Select(o => o.OrderId)
                .Distinct()
                .OrderBy(o => o)
                .ToList();
    }
}
