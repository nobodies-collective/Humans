using Humans.Base.Extensions;
using Humans.Governance.Contracts;
using Humans.Governance.Models;
using Humans.Governance.Services;
using Humans.Governance.Services.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Governance.ViewComponents;

/// <summary>
/// The home page copy of the Governance General Assembly cards, while an announced assembly is upcoming, still
/// has an item open, or had its results come in within two weeks: for Asociados and Colaboradores, and for anyone
/// on an open item's voter list or on a voter list of the closed assembly (a Board role holder is on it whatever
/// their tier).
/// </summary>
internal sealed class AssemblyVotesCardViewComponent(IAssemblyVoteService votes, IGovernanceService tiers) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.GetUserId() is not { } userId)
        {
            return Content(string.Empty);
        }

        // Announced only, for Board and Admin too: before that the agenda is a working draft.
        var agendas = (await votes.GetUpcomingAgendasAsync()).Where(a => a.AnnouncedAt is not null).ToList();
        var withNewResults = new List<AssemblyResults>();
        foreach (var past in (await votes.GetPastAssembliesAsync()).Where(p => p.ResultsAreNew))
        {
            if (await votes.GetAssemblyResultsAsync(past.Id) is { Agenda.AnnouncedAt: not null } results)
                withNewResults.Add(results);
        }

        if (agendas.Count + withNewResults.Count == 0)
        {
            return Content(string.Empty);
        }

        var myVotes = await votes.GetVotesForMemberAsync();
        var upcoming = agendas.Select(a => new AssemblyVotingViewModel(a, AssemblyVoteSteps.For(a, myVotes))).ToList();
        var newResults = withNewResults.Select(r => AssemblyResultsViewModel.For(r, myVotes)).ToList();

        var tookPart = upcoming.Any(c => c.Steps.All.Count > 0) || newResults.Any(r => r.WasOnRoster);
        return tookPart || await tiers.GetMembershipTierAsync(userId) != MembershipTier.Volunteer
            ? View(new AssemblyCardsViewModel(upcoming, newResults))
            : Content(string.Empty);
    }
}
