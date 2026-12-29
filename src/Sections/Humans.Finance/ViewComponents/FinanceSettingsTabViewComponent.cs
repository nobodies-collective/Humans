using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Holded.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Finance.ViewComponents;

/// <summary>No check here: the tab is contributed with FinancePolicies.Manage, so composition already hides it.</summary>
internal sealed class FinanceSettingsTabViewComponent(
    FinanceOverviewService overview, PleoBooking pleo, IHoldedService holded) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var (ledger, stripeAccounts, links) = await overview.GetStripeLinkSettingsAsync();
        var (pleoContact, pleoTreasury) = await pleo.GetSettingsAsync();
        var contacts = await holded.GetContactsAsync();
        var treasuries = await holded.GetTreasuryAccountsAsync();
        return View(new FinanceSettingsViewModel(
            [.. ledger.OrderBy(a => a.Number).Select((a, i) => new FinanceStripeLinkRow(i, a.Number, a.Name, links.GetValueOrDefault(a.Number)))],
            [.. stripeAccounts.OrderBy(a => a.Label, StringComparer.Ordinal)],
            new FinancePicker("contactId", "Supplier in Holded", pleoContact, contacts.LastSyncAt is null ? null :
                [.. contacts.Contacts.Where(c => c.Name is not null).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(c => new FinanceChoice(c.Id, c.Name!, c.SupplierAccountNum))]),
            new FinancePicker("treasuryId", "Bank account in Holded", pleoTreasury, treasuries is null ? null :
                // Reconciliation reads this one account. Holded may leave the number out; the name then decides.
                [.. treasuries.Where(t => t.LedgerAccountNum is null or PleoBooking.PleoTreasury)
                    .OrderBy(t => t.LedgerAccountNum is null).ThenBy(t => t.Name, StringComparer.Ordinal)
                    .Select(t => new FinanceChoice(t.Id, t.Name, t.LedgerAccountNum))])));
    }
}
