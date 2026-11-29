using Ranalo.DataStore;

namespace Ranalo.Services
{
    // A closed dealer: one that stopped trading (never took off, company
    // book merged into Ranalo Credit, ...). It is closed by adding
    // " (closed)" to its name on the Dealers table. Closing is for good -- a
    // dealer who comes back is registered again as a new dealer -- so there
    // is no reopen and no extra column.
    //
    // Closed dealers are left out of every list where a dealer is chosen for
    // something new (enrolment, Move to dealer, stock and repo phones, user
    // logins, dealer filters). Reports and history still show them by name.
    public static class DealerRules
    {
        public const string ClosedSuffix = "(closed)";

        public static bool IsClosed(string? companyName) =>
            companyName != null && companyName.TrimEnd().EndsWith(ClosedSuffix, StringComparison.OrdinalIgnoreCase);

        public static List<Dealer> Open(IEnumerable<Dealer>? dealers) =>
            (dealers ?? Enumerable.Empty<Dealer>()).Where(d => !IsClosed(d.CompanyName)).ToList();

        // Ranalo Credit, the company's own dealer: company sales and the book
        // of a closed dealer go here.
        public const string CompanyReference = "0000";

        // The dealer a sale goes to. A phone can still be on a dealer that
        // has since closed (a stock phone moved to Ronald Oty before he
        // became an agent, sold 27 Nov 2026 under the closed dealer, so no
        // commission): it goes to Ranalo Credit instead. null company = keep.
        public static Dealer? SaleDealer(Dealer? dealer, Dealer? company) =>
            dealer != null && IsClosed(dealer.CompanyName) && company != null ? company : dealer;
    }
}
