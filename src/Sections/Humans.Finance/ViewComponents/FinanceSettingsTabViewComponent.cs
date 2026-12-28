using System.Globalization;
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
            new FinancePicker("contactId", "Holded contact (supplier)", pleoContact, contacts.LastSyncAt is null ? null :
                [.. contacts.Contacts.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(c => new FinanceChoice(c.Id, WithNumber(c.Name ?? c.TradeName ?? c.Id, c.SupplierAccountNum)))]),
            new FinancePicker("treasuryId", "Holded bank account", pleoTreasury, treasuries is null ? null :
                [.. treasuries.OrderBy(t => t.LedgerAccountNum).ThenBy(t => t.Name, StringComparer.Ordinal)
                    .Select(t => new FinanceChoice(t.Id, WithNumber(t.Name, t.LedgerAccountNum)))])));
    }

    private static string WithNumber(string name, int? account) =>
        account is { } number ? string.Create(CultureInfo.InvariantCulture, $"{name} ({number})") : name;
}
