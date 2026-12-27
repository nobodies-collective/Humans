using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Base.Models.Tables;
using Humans.Google.Contracts;
using Humans.Governance.Domain;
using Humans.Governance.Services;
using Humans.Governance.Services.Dtos;
using Humans.Base.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Humans.Governance.Models;
using Humans.Users.Contracts;

namespace Humans.Governance.Controllers;

[Authorize]
[Route("[controller]")]
internal sealed class GovernanceController(
    IUserService userService,
    IGovernanceIndexService governanceIndexService,
    GovernanceBoardSeats boardSeats,
    GovernanceBodyLinksService bodyLinks,
    IAssemblyVoteService voteService,
    IAuthorizationService authorization,
    IStringLocalizer<GovernanceResource> localizer) : HumansControllerBase(userService)
{
    public async Task<IActionResult> Index()
    {
        var data = await governanceIndexService.GetIndexDataAsync();
        var boardInfos = await UserService.GetUserInfosAsync(data.BoardMemberIds);
        var positions = await boardSeats.GetPositionsAsync();
        var upcomingAssemblies = await voteService.GetUpcomingAgendasAsync();
        var pastAssemblies = await voteService.GetPastAssembliesAsync();
        var withNewResults = pastAssemblies.Where(p => p.ResultsAreNew).ToList();
        IReadOnlyList<AssemblyVoteListItem> myVotes = upcomingAssemblies.Count + withNewResults.Count == 0
            ? []
            : await voteService.GetVotesForMemberAsync();
        var newResults = new List<AssemblyResultsViewModel>();
        foreach (var past in withNewResults)
        {
            if (await voteService.GetAssemblyResultsAsync(past.Id) is { } results)
                newResults.Add(AssemblyResultsViewModel.For(results, myVotes));
        }

        var viewModel = new GovernanceIndexViewModel
        {
            StatutesContent = data.StatutesContent,
            HasApplication = data.HasApplication,
            ApplicationStatus = data.ApplicationStatus,
            ApplicationTier = data.ApplicationTier,
            ApplicationSubmittedAt = data.ApplicationSubmittedAt,
            ApplicationResolvedAt = data.ApplicationResolvedAt,
            ApplicationTermExpiresAt = data.ApplicationTermExpiresAt,
            ApplicationStatusBadgeClass = data.ApplicationStatus is { } status ? EnumBadgeMap.For(status) : "bg-secondary",
            CanApply = data.CanApply,
            IsApprovedColaborador = data.IsApprovedColaborador,
            CurrentTier = data.CurrentTier,
            IsBoardMember = data.BoardMemberIds.Contains(CurrentUserId),
            MemberSince = data.MemberSince,
            ColaboradorCount = data.ColaboradorCount,
            AsociadoCount = data.AsociadoCount,
            BoardMemberIds = OrderByOffice(data.BoardMemberIds, positions, boardInfos),
            BoardPositions = positions,
            UnvotedApplicationCount = data.UnvotedApplicationCount,
            YourAccess = [.. data.YourAccess.OrderBy(a => a.Body)],
            UpcomingAssemblies = [.. upcomingAssemblies.Select(a => new AssemblyVotingViewModel(a, AssemblyVoteSteps.For(a, myVotes)))],
            NewResults = newResults,
            PastAssemblies = [.. pastAssemblies.Where(p => !p.ResultsAreNew)],
        };

        return View(viewModel);
    }

    /// <summary>Members see the agenda once it is announced; Board and Admin always do.</summary>
    [HttpGet("Assembly/{assemblyId:guid}")]
    public async Task<IActionResult> Assembly(Guid assemblyId)
    {
        var agenda = await voteService.GetAgendaAsync(assemblyId);
        return agenda is null
            ? NotFound()
            : View(new AssemblyVotingViewModel(agenda, AssemblyVoteSteps.For(agenda, await voteService.GetVotesForMemberAsync())));
    }

    /// <summary>
    /// The totals of every closed item, for any member who may see the agenda: no one's ballot, not even the
    /// viewer's, so the page can go on a projector.
    /// </summary>
    [HttpGet("Assembly/{assemblyId:guid}/Results")]
    public async Task<IActionResult> Results(Guid assemblyId)
    {
        var results = await voteService.GetAssemblyResultsAsync(assemblyId);
        return results is null
            ? NotFound()
            : View("~/Views/Governance/Assembly/Results.cshtml", new AssemblyResultsViewModel(results, WasOnRoster: false));
    }

    [HttpGet("{body:regex(^(Asociados|Colaboradores|Board)$)}")]
    public async Task<IActionResult> Body(string body)
    {
        if (!Enum.TryParse<GovernanceBody>(body, ignoreCase: true, out var parsed))
            return NotFound();

        var data = await governanceIndexService.GetBodyPageAsync(parsed);
        var mayManageLinks = await MayManageLinksAsync();
        var infos = await UserService.GetUserInfosAsync(data.MemberIds);
        var positions = parsed == GovernanceBody.Board
            ? await boardSeats.GetPositionsAsync()
            : new Dictionary<Guid, BoardPosition>();

        return View(new GovernanceBodyViewModel
        {
            Body = data.Body,
            MemberIds = OrderByOffice(data.MemberIds, positions, infos),
            Positions = positions,
            Links = data.Links,
            CanManageBoard = parsed == GovernanceBody.Board && await MayManageBoardAsync(),
            Manage = mayManageLinks ? await GetManageAsync(parsed) : null,
        });
    }

    [HttpPost("{body:regex(^(Asociados|Colaboradores|Board)$)}/Group")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SetGroup(string body, string? prefix) =>
        ManageLinksAsync(body, parsed => bodyLinks.SetGroupAsync(parsed, prefix), "Governance_Manage_GroupSaved");

    [HttpPost("{body:regex(^(Asociados|Colaboradores|Board)$)}/Files/Add")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> AddFile(string body, string? url, DrivePermissionLevel level) =>
        ManageLinksAsync(body, parsed => bodyLinks.AddFileAsync(parsed, url ?? string.Empty, level),
            "Governance_Manage_FileAdded");

    [HttpPost("{body:regex(^(Asociados|Colaboradores|Board)$)}/Files/{fileId:guid}/Remove")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RemoveFile(string body, Guid fileId) =>
        ManageLinksAsync(body, parsed => bodyLinks.RemoveFileAsync(parsed, fileId), "Governance_Manage_FileRemoved");

    private async Task<IActionResult> ManageLinksAsync(
        string body, Func<GovernanceBody, Task<GovernanceBodyLinkResult>> change, string successKey)
    {
        if (!Enum.TryParse<GovernanceBody>(body, ignoreCase: true, out var parsed))
            return NotFound();

        var result = await change(parsed);
        if (result.Success)
        {
            SetSuccess(localizer[successKey].Value);
            if (result.InUseElsewhere)
                SetError(localizer["Governance_Manage_GroupInUse"].Value);
        }
        else
            SetError(result.GoogleMessage ?? localizer[result.ErrorKey!].Value);
        return RedirectToAction(nameof(Body), new { body = parsed.ToString() });
    }

    private async Task<GovernanceBodyManageModel> GetManageAsync(GovernanceBody body)
    {
        var stored = (await bodyLinks.GetAllAsync()).SingleOrDefault(l => l.Body == body);
        return new GovernanceBodyManageModel(
            stored?.GoogleGroupPrefix,
            [.. (stored?.Files ?? []).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(f => new GovernanceBodyManageFile(f.Id, f.Name, f.Url, f.PermissionLevel))]);
    }

    private async Task<bool> MayManageLinksAsync() =>
        (await authorization.AuthorizeAsync(User, PolicyNames.BoardOrAdmin)).Succeeded;

    [HttpPost("Board/Add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddBoardMember(Guid userId)
    {
        var result = await boardSeats.AddAsync(userId);
        if (string.Equals(result.ErrorKey, GovernanceBoardSeats.InactiveAccount, StringComparison.Ordinal))
            return NotFound();

        var member = await UserService.GetUserInfoAsync(userId);
        if (result.Success)
            SetSuccess(localizer["Governance_BoardMemberAdded", member?.BurnerName ?? string.Empty].Value);
        else
            SetError(localizer["Governance_BoardMemberAlreadyOn", member?.BurnerName ?? string.Empty].Value);
        return RedirectToAction(nameof(Body), new { body = nameof(GovernanceBody.Board) });
    }

    [HttpPost("Board/End")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EndBoardMember(Guid userId)
    {
        var result = await boardSeats.EndAsync(userId);
        var name = (await UserService.GetUserInfoAsync(userId))?.BurnerName ?? string.Empty;
        if (result.Success)
            SetSuccess(localizer["Governance_BoardMemberEnded", name].Value);
        else
            SetError(localizer["Governance_BoardMemberNotOn", name].Value);
        return RedirectToAction(nameof(Body), new { body = nameof(GovernanceBody.Board) });
    }

    /// <summary>Gives a Board member an office, or with no office clears the one they hold.</summary>
    [HttpPost("Board/Position")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetBoardPosition(Guid userId, BoardPosition? position)
    {
        var result = position is { } office
            ? await boardSeats.SetPositionAsync(office, userId)
            : await boardSeats.ClearPositionAsync(userId);
        if (result.Success)
            SetSuccess(localizer["Governance_BoardPositionSaved"].Value);
        else
            SetError(localizer["Governance_BoardPositionNotOnBoard"].Value);
        return RedirectToAction(nameof(Body), new { body = nameof(GovernanceBody.Board) });
    }

    private static List<Guid> OrderByOffice(
        IEnumerable<Guid> ids, IReadOnlyDictionary<Guid, BoardPosition> positions, IReadOnlyDictionary<Guid, UserInfo> infos) =>
        [.. ids
            .OrderBy(id => positions.TryGetValue(id, out var p) ? (int)p : int.MaxValue)
            .ThenBy(id => infos.TryGetValue(id, out var info) ? info.BurnerName : string.Empty, StringComparer.CurrentCultureIgnoreCase)];

    private async Task<bool> MayManageBoardAsync() =>
        (await authorization.AuthorizeAsync(User, RoleNames.Board, PolicyNames.SystemRoleManage)).Succeeded;
}
