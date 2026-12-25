using Humans.EarlyEntry.Contracts;
using Humans.EarlyEntry.Models;
using Humans.Base.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.EarlyEntry.Controllers;

[Route("Shifts/Admin/EarlyEntry")]
[Authorize(Policy = EarlyEntryPolicies.Roster)]
internal sealed class EarlyEntryRosterController(
    IEarlyEntryService earlyEntryService,
    EarlyEntryRosterXlsxBuilder xlsxBuilder,
    IUserService userService) : HumansControllerBase(userService)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(
        LocalDate? from, LocalDate? to, EarlyEntrySourceKind? kind = null, string? group = null)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        return View(await BuildPageAsync(from, to, kind, group));
    }

    [Authorize(Policy = EarlyEntryPolicies.Manage)]
    [HttpGet("Xlsx")]
    public async Task<IActionResult> Xlsx(
        LocalDate? from, LocalDate? to, EarlyEntrySourceKind? kind = null, string? group = null)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        if (await GetCurrentUserInfoAsync() is null)
            return Unauthorized();

        var export = await xlsxBuilder.BuildAsync(await BuildPageAsync(from, to, kind, group));
        return File(export.Content, export.ContentType, export.FileName);
    }

    private async Task<EarlyEntryRosterPageVm> BuildPageAsync(
        LocalDate? from, LocalDate? to, EarlyEntrySourceKind? kind, string? group)
    {
        var roster = await earlyEntryService.GetRosterAsync();
        bool Matches(EarlyEntryGrant g) => (kind is null || g.Kind == kind)
            && (group is null || string.Equals(g.GroupName, group, StringComparison.Ordinal));
        var rows = kind is null && group is null ? roster : [.. roster.Where(r => r.Grants.Any(Matches))];
        bool InRange(LocalDate d) => (from is null || d >= from) && (to is null || d <= to);

        // On-site counts run over every matching human before the range is applied: earlier arrivals are still there.
        var days = EarlyEntryArrivals.ByDay(rows.Select(r => r.EarliestEntryDate))
            .Where(d => InRange(d.Date))
            .ToList();

        // Burner name renders from UserId via <vc:human>; only the page's legal name is read here.
        var vms = new List<EarlyEntryRosterRowVm>();
        foreach (var r in rows.Where(r => InRange(r.EarliestEntryDate)).OrderBy(r => r.EarliestEntryDate).ThenBy(r => r.UserId))
        {
            var info = await FindUserInfoByIdAsync(r.UserId);
            vms.Add(new EarlyEntryRosterRowVm(r.UserId, info?.FullName ?? string.Empty,
                r.EarliestEntryDate, r.Sources, r.HasMultiple));
        }

        var groupNames = roster.SelectMany(r => r.Grants).Select(g => g.GroupName)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase).ToList();
        return new EarlyEntryRosterPageVm(from, to, kind, group, groupNames, days, vms);
    }
}
