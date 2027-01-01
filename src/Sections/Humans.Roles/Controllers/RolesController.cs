using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Base.Controllers;
using Humans.Base.Extensions;
using Humans.Base.Interfaces;
using Humans.Roles.Contracts;
using Humans.Roles.Domain;
using Humans.Roles.Models;
using Humans.Roles.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NodaTime;

namespace Humans.Roles.Controllers;

[Authorize]
[Route("Roles")]
internal sealed class RolesController(
    IRoleManagementService roles,
    IRoleStepDownService stepDowns,
    IRoleTextService texts,
    IUserService userService,
    IStringLocalizer<RolesResource> localizer,
    IClock clock,
    IOrgTimeZone orgTimeZone,
    ILogger<RolesController> logger) : HumansControllerBase(userService)
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var owners = await roles.GetOwnersAsync();
        var byOwner = owners.ToDictionary(o => o.Owner);
        var rows = (await roles.GetVisibleRolesAsync(CurrentUserId))
            .Where(r => r.OpenCount > 0 && byOwner.GetValueOrDefault(r.Owner) is { IsListed: true })
            .Select(r =>
            {
                var owner = byOwner[r.Owner];
                return new BoardRow(OwnerLabel(owner, owners), owner.Url, new RoleRow(r, RoleUrl(owner, r)));
            })
            .OrderBy(b => b.Row.NeedRank)
            .ThenBy(b => b.Owner, StringComparer.OrdinalIgnoreCase)
            .ThenBy(b => b.Row.Role.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return View(new BoardViewModel(rows, rows.Sum(b => b.Row.OpenCount), rows.Sum(b => b.Row.CriticalCount)));
    }

    [HttpGet("Admin")]
    [Authorize(Policy = RolesPolicies.Read)]
    public async Task<IActionResult> Admin()
    {
        var owners = await roles.GetOwnersAsync();
        var all = await roles.GetRolesAsync();
        // Board reads but doesn't manage, so its links go to the team's own page instead of the manage page.
        var manageable = (await roles.GetManagedOwnersAsync(CurrentUserId)).Select(o => o.Owner).ToHashSet();
        var rows = owners
            .Where(o => o.IsActive && o.IsListed)
            .Select(o =>
            {
                var here = all.Where(r => r.Owner == o.Owner).ToList();
                return new AdminOwnerRow(
                    OwnerLabel(o, owners),
                    manageable.Contains(o.Owner) ? Url.Action(nameof(Owner), new { kind = o.Owner.Kind, key = o.Key })! : o.Url,
                    [.. here.Where(r => r.IsCoordinator).SelectMany(r => r.Holders).Select(h => h.UserId).Distinct()],
                    here.Count,
                    here.Sum(r => r.OpenCount),
                    o.IsHidden);
            })
            .OrderBy(r => r.Owner, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return View(rows);
    }

    [HttpGet("{kind}/{key}")]
    public async Task<IActionResult> Owner(string kind, string key)
    {
        if (await FindOwnerAsync(kind, key) is not { } owner) return NotFound();
        if (!await roles.CanManageAsync(owner.Owner, CurrentUserId)) return Forbid();

        return View(nameof(Owner), await OwnerPageAsync(owner, new RoleForm()));
    }

    [HttpGet("{kind}/{key}/{slug}")]
    public async Task<IActionResult> Role(string kind, string key, string slug)
    {
        if (await FindOwnerAsync(kind, key) is not { } owner) return NotFound();

        var role = (await roles.GetVisibleRolesAsync(CurrentUserId)).FirstOrDefault(r => r.Owner == owner.Owner && Matches(r, slug));
        if (role is null) return NotFound();

        return View(nameof(Role), await RolePageAsync(owner, role, CurrentUserId, RoleForm.From(role)));
    }

    [HttpPost("{kind}/{key}/Add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(string kind, string key, RoleForm form)
    {
        if (await FindOwnerAsync(kind, key) is not { } owner) return NotFound();

        if (!ModelState.IsValid)
        {
            if (!await roles.CanManageAsync(owner.Owner, CurrentUserId)) return Forbid();
            logger.LogWarning("Rejected malformed role creation for owner {OwnerKind}/{OwnerId} by {UserId}", owner.Owner.Kind, owner.Owner.Id, CurrentUserId);
            return BadRequest(ModelState);
        }

        var result = await roles.CreateAsync(owner.Owner, form.ToInput());
        if (!result.Succeeded)
        {
            SetError(result.Refusal!);
            if (!await roles.CanManageAsync(owner.Owner, CurrentUserId)) return RedirectToAction(nameof(Index));
            return View(nameof(Owner), await OwnerPageAsync(owner, form));
        }

        SetSuccess(localizer["Roles_Added", result.Role!.Name].Value);
        if (result.Warning is { } warning) SetError(warning);
        return Redirect(RoleUrl(owner, result.Role));
    }

    [HttpPost("{kind}/{key}/{slug}/Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string kind, string key, string slug, RoleForm form)
    {
        if (await FindOwnerAsync(kind, key) is not { } owner) return NotFound();
        if (await FindRoleAsync(owner, slug) is not { } role) return NotFound();

        if (!ModelState.IsValid)
        {
            if (!await roles.CanManageAsync(owner.Owner, CurrentUserId)) return Forbid();
            logger.LogWarning("Rejected malformed role edit for {RoleId} by {UserId}", role.Id, CurrentUserId);
            return BadRequest(ModelState);
        }

        var result = await roles.UpdateAsync(role.Id, form.ToInput());
        if (!result.Succeeded)
        {
            SetError(result.Refusal!);
            if (!await roles.CanManageAsync(owner.Owner, CurrentUserId)) return Redirect(RoleUrl(owner, role));
            return View(nameof(Role), await RolePageAsync(owner, role, CurrentUserId, form));
        }

        SetSuccess(localizer["Roles_Saved", result.Role!.Name].Value);
        if (result.Warning is { } warning) SetError(warning);
        return Redirect(RoleUrl(owner, result.Role));
    }

    [HttpPost("{kind}/{key}/{slug}/Assign")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Assign(string kind, string key, string slug, Guid userId) =>
        ChangeAsync(kind, key, slug, role => roles.AssignAsync(role.Id, userId), "Roles_Assigned");

    [HttpPost("{kind}/{key}/{slug}/Unassign")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Unassign(string kind, string key, string slug, Guid userId) =>
        ChangeAsync(kind, key, slug, role => roles.UnassignAsync(role.Id, userId), "Roles_Unassigned");

    [HttpPost("{kind}/{key}/{slug}/Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string kind, string key, string slug)
    {
        if (await FindOwnerAsync(kind, key) is not { } owner) return NotFound();
        if (await FindRoleAsync(owner, slug) is not { } role) return NotFound();

        var result = await roles.DeleteAsync(role.Id);
        if (!result.Succeeded)
        {
            SetError(result.Refusal!);
            return Redirect(RoleUrl(owner, role));
        }

        SetSuccess(localizer["Roles_Deleted", role.Name].Value);
        return RedirectToAction(nameof(Owner), new { kind, key });
    }

    [HttpGet("{kind}/{key}/{slug}/StepDown")]
    public async Task<IActionResult> StepDown(string kind, string key, string slug)
    {
        if (await FindOwnerAsync(kind, key) is not { HasRunBooks: true } owner) return NotFound();
        if (await FindRoleAsync(owner, slug) is not { } role) return NotFound();
        if (role.Holders.All(h => h.UserId != CurrentUserId)) return Forbid();
        // Their role's page shows the day they chose, and lets them keep it.
        if ((await texts.GetAsync(role.Id)).LastDays.ContainsKey(CurrentUserId)) return Redirect(RoleUrl(owner, role));

        return View(StepDownPage(owner, role, Today.PlusWeeks(2), null, await RunBookToEditAsync(role)));
    }

    [HttpPost("{kind}/{key}/{slug}/StepDown")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StepDown(string kind, string key, string slug, LocalDate? lastDay, Guid? suggestedUserId, string? runBook)
    {
        if (await FindOwnerAsync(kind, key) is not { HasRunBooks: true } owner) return NotFound();
        if (await FindRoleAsync(owner, slug) is not { } role) return NotFound();
        // The page names the role, which may be private.
        if (role.Holders.All(h => h.UserId != CurrentUserId)) return Forbid();

        var chosen = lastDay ?? default;
        if (await stepDowns.StepDownAsync(role.Id, chosen, suggestedUserId, runBook) is { } refusal)
        {
            SetError(refusal);
            return View(StepDownPage(owner, role, lastDay ?? Today.PlusWeeks(2), suggestedUserId, runBook));
        }

        SetSuccess(localizer["Roles_StepDown_Done", role.Name, chosen.ToDate()].Value);
        // Someone who gave up a private role today can no longer open it.
        var seesRole = (await roles.GetVisibleRolesAsync(CurrentUserId)).Any(r => r.Id == role.Id);
        return Redirect(seesRole ? RoleUrl(owner, role) : owner.Url);
    }

    [HttpPost("{kind}/{key}/{slug}/KeepRole")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> KeepRole(string kind, string key, string slug)
    {
        if (await FindOwnerAsync(kind, key) is not { } owner) return NotFound();
        if (await FindRoleAsync(owner, slug) is not { } role) return NotFound();
        if (role.Holders.All(h => h.UserId != CurrentUserId)) return Forbid();

        if (await stepDowns.KeepRoleAsync(role.Id) is { } refusal)
            SetError(refusal);
        else
            SetSuccess(localizer["Roles_KeepRole_Done"].Value);
        return Redirect(RoleUrl(owner, role));
    }

    [HttpGet("{kind}/{key}/{slug}/Edit/" + TextSegment)]
    public async Task<IActionResult> EditText(string kind, string key, string slug, RoleText text)
    {
        if (await FindTextsAsync(kind, key, slug) is not var (owner, role, may)) return NotFound();
        if (!may.CanEdit(text)) return Forbid();

        return View(new RoleTextFormViewModel(owner, role, text, text == RoleText.RunBook ? await RunBookToEditAsync(role) : role.Description));
    }

    [HttpPost("{kind}/{key}/{slug}/Edit/" + TextSegment)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditText(string kind, string key, string slug, RoleText text, string? content)
    {
        if (await FindTextsAsync(kind, key, slug) is not var (owner, role, may)) return NotFound();
        if (!may.CanEdit(text)) return Forbid();

        if (await texts.SaveAsync(role.Id, text, content) is { } refusal)
        {
            SetError(refusal);
            return View(new RoleTextFormViewModel(owner, role, text, content));
        }

        SetSuccess(localizer["Roles_Saved", role.Name].Value);
        return Redirect(RoleUrl(owner, role));
    }

    [HttpGet("{kind}/{key}/{slug}/History/" + TextSegment)]
    public async Task<IActionResult> TextHistory(string kind, string key, string slug, RoleText text)
    {
        if (await FindTextsAsync(kind, key, slug) is not var (owner, role, may)) return NotFound();
        if (await texts.GetHistoryAsync(role.Id, text) is not { } versions) return Forbid();

        return View(new RoleTextHistoryViewModel(owner, role, text, versions, may.CanEdit(text)));
    }

    [HttpPost("{kind}/{key}/{slug}/History/" + TextSegment)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreText(string kind, string key, string slug, RoleText text, Guid versionId)
    {
        if (await FindTextsAsync(kind, key, slug) is not var (owner, role, may)) return NotFound();
        if (!may.CanEdit(text)) return Forbid();

        if (await texts.RestoreAsync(role.Id, versionId) is { } refusal)
        {
            SetError(refusal);
            return RedirectToAction(nameof(TextHistory), new { kind, key, slug, text });
        }

        SetSuccess(localizer["Roles_Text_Restored"].Value);
        return Redirect(RoleUrl(owner, role));
    }

    private const string TextSegment = "{text:regex(^(RunBook|Description)$)}";

    /// <summary>Only a role the viewer may see, so a private one is not given away.</summary>
    private async Task<(OwnerView Owner, RoleInfo Role, RoleTextsView May)?> FindTextsAsync(string kind, string key, string slug)
    {
        if (await FindOwnerAsync(kind, key) is not { HasRunBooks: true } owner) return null;
        var role = (await roles.GetVisibleRolesAsync(CurrentUserId)).FirstOrDefault(r => r.Owner == owner.Owner && Matches(r, slug));
        return role is null ? null : (owner, role, await texts.GetAsync(role.Id));
    }

    /// <summary>The outline ends in blank lines, so there is room to answer its last question too.</summary>
    private async Task<string> RunBookToEditAsync(RoleInfo role) =>
        (await texts.GetAsync(role.Id)).RunBook ?? RoleTexts.RunBookOutline(localizer) + "\n\n";

    private LocalDate Today => clock.TodayIn(orgTimeZone.Zone);

    private StepDownViewModel StepDownPage(OwnerView owner, RoleInfo role, LocalDate lastDay, Guid? suggestedUserId, string? runBook) =>
        new(owner, role, lastDay, Today, Today.PlusMonths(RoleStepDownService.LongestNoticeMonths), suggestedUserId, runBook);

    private async Task<IActionResult> ChangeAsync(
        string kind, string key, string slug,
        Func<RoleInfo, Task<RoleResult>> change, string successKey)
    {
        if (await FindOwnerAsync(kind, key) is not { } owner) return NotFound();
        if (await FindRoleAsync(owner, slug) is not { } role) return NotFound();

        var result = await change(role);
        if (!result.Succeeded)
        {
            SetError(result.Refusal!);
            return Redirect(RoleUrl(owner, role));
        }

        SetSuccess(localizer[successKey, result.Role!.Name].Value);
        return Redirect(RoleUrl(owner, result.Role));
    }

    private async Task<OwnerPageViewModel> OwnerPageAsync(OwnerView owner, RoleForm addForm)
    {
        var rows = (await roles.GetRolesAsync())
            .Where(r => r.Owner == owner.Owner)
            .OrderBy(r => r.SortOrder).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => new RoleRow(r, RoleUrl(owner, r)))
            .ToList();
        return new OwnerPageViewModel(owner, rows, await roles.GetPermissionChoicesAsync(owner.Owner), await roles.CanTouchAsync(owner.Owner, true), CanSetGroup, addForm);
    }

    private async Task<RolePageViewModel> RolePageAsync(OwnerView owner, RoleInfo role, Guid userId, RoleForm editForm)
    {
        var canManage = await roles.CanManageAsync(owner.Owner, userId);
        var canTouchCoordinator = await roles.CanTouchAsync(owner.Owner, true);
        var choices = await roles.GetPermissionChoicesAsync(owner.Owner);
        var granted = (role.IsCoordinator
                ? choices
                : choices.Where(p => role.PermissionKeys.Contains(p.Key, StringComparer.Ordinal)))
            .OrderBy(p => p.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        return new RolePageViewModel(
            owner,
            role,
            canManage,
            CanChangeHolders: role.IsCoordinator ? canTouchCoordinator : canManage,
            await roles.GetContactsAsync(owner.Owner),
            granted,
            canManage ? choices : [],
            canTouchCoordinator,
            CanSetGroup,
            editForm,
            userId,
            await texts.GetAsync(role.Id));
    }

    private bool CanSetGroup => User.IsInRole(RoleNames.Admin) || User.IsInRole(RolesSystemRoles.RolesAdmin);

    private async Task<OwnerView?> FindOwnerAsync(string kind, string key) =>
        (await roles.GetOwnersAsync()).FirstOrDefault(o =>
            string.Equals(o.Owner.Kind, kind, StringComparison.OrdinalIgnoreCase)
            && string.Equals(o.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Only the owner in the route: a slug from another owner never resolves.</summary>
    private async Task<RoleInfo?> FindRoleAsync(OwnerView owner, string slug) =>
        (await roles.GetRolesAsync()).FirstOrDefault(r => r.Owner == owner.Owner && Matches(r, slug));

    private static bool Matches(RoleInfo role, string slug) =>
        string.Equals(role.Slug, slug, StringComparison.OrdinalIgnoreCase)
        || string.Equals(role.CustomSlug, slug, StringComparison.OrdinalIgnoreCase);

    private string RoleUrl(OwnerView owner, RoleInfo role) =>
        Url.Action(nameof(Role), new { kind = owner.Owner.Kind, key = owner.Key, slug = role.CustomSlug ?? role.Slug })!;

    /// <summary>"Parent › Child", leaving out a hidden parent so the board never names it.</summary>
    internal static string OwnerLabel(OwnerView owner, IReadOnlyList<OwnerView> owners) =>
        owner.ParentId is { } parentId
        && owners.FirstOrDefault(o => o.Owner == new Owner(owner.Owner.Kind, parentId)) is { IsHidden: false } parent
            ? $"{parent.Name} › {owner.Name}"
            : owner.Name;
}
