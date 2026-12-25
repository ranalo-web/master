namespace Ranalo.Woocommece.Api.Services
{
    // An order may only be linked to a contract that was made for it.
    //
    // KosePaymentsRepository.AddContractAsync hands back the account's open
    // contract when it has one -- needed because a new order's contract can
    // be created on first sync and linked by a later run. On 24 Dec 2026 it
    // also put Customer A's new order 20507 on contract 102, Customer B's
    // loan from May 2025. Now an existing contract is only reused when
    //   - no other order holds it, and
    //   - it was created after this order came in (146 open contracts had no
    //     order linked on 25 Dec 2026, some from 2023; they're never reused).
    // Otherwise the order gets no contract and an admin sorts it out.
    public static class ContractLinkRule
    {
        // Woo order times are Kenya time; contracts are stamped in UTC.
        public static readonly TimeSpan KenyaOffset = TimeSpan.FromHours(3);

        // A contract a few minutes older than the order (clock drift) still counts.
        public static readonly TimeSpan Slack = TimeSpan.FromMinutes(10);

        // ordersOnContract: the Woo order numbers already linked to it.
        // contractCreatedUtc: Contract_Info.Created (null on old contracts).
        // orderCreatedKenya: Woo_Orders.DateCreated, or null when an admin
        // adds a contract by hand (only the first condition applies then).
        public static bool MayLink(IEnumerable<long> ordersOnContract, long orderId,
            DateTime? contractCreatedUtc = null, DateTime? orderCreatedKenya = null)
        {
            var orders = ordersOnContract.ToList();
            if (orders.Any(o => o != orderId))
            {
                return false;
            }

            if (orders.Contains(orderId) || orderCreatedKenya == null)
            {
                return true;
            }

            return contractCreatedUtc.HasValue
                && contractCreatedUtc.Value >= orderCreatedKenya.Value - KenyaOffset - Slack;
        }
    }
}
