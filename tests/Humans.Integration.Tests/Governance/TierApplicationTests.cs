using AwesomeAssertions;
using Humans.Governance.Contracts;
using Humans.Governance.Domain;
using Humans.Governance.Jobs;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.Governance;

/// <summary>A tier application through the pages: the member applies, the Board votes, an Admin decides, the term ends.</summary>
public class TierApplicationTests(HumansTestDatabase database) : GovernanceTestBase(database)
{
    /// <summary>Governance-34 and 35: a term ends on 31 December of the odd year, and that last day counts.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Approval_InOddYear_LastsThroughItsLastDay()
    {
        var member = await SignInAsync(DevPersona.Volunteer);
        await GrantTierAsync(member, MembershipTier.Colaborador);

        Clock.Reset(Instant.FromUtc(2027, 12, 31, 12, 0));
        (await MainOfAsync(member.Client, "/Governance/Colaboradores")).Should().Contain($"{member.Id}");

        Clock.Reset(Instant.FromUtc(2028, 1, 1, 12, 0));
        (await MainOfAsync(member.Client, "/Governance/Colaboradores")).Should().NotContain($"{member.Id}");
    }

    /// <summary>Governance-40: a decision keeps the Board's collective note, never who voted what.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Approval_BoardHasVoted_KeepsOnlyCollectiveNote()
    {
        var member = await SignInAsync(DevPersona.Volunteer);
        var board = await SignInAsync(DevPersona.Board);
        var admin = await SignInAsync(DevPersona.Admin);
        var applicationId = await ApplyAsync(member, MembershipTier.Colaborador);
        await VoteOnApplicationAsync(board.Client, applicationId, "Between us, a close call.");
        (await ReadAsync(db => db.BoardVotes.CountAsync())).Should().Be(1);

        await ApproveAsync(admin.Client, applicationId);

        (await ReadAsync(db => db.BoardVotes.CountAsync())).Should().Be(0);
        (await MainOfAsync(member.Client, $"/Governance/Applications/Details/{applicationId}"))
            .Should().Contain("Agreed by the whole Board.");
    }

    /// <summary>Governance-39: no decision without a Board vote.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Approval_NobodyVoted_LeavesApplicationWaiting()
    {
        var member = await SignInAsync(DevPersona.Volunteer);
        var admin = await SignInAsync(DevPersona.Admin);
        var applicationId = await ApplyAsync(member, MembershipTier.Colaborador);

        await ApproveAsync(admin.Client, applicationId);

        (await ReadAsync(db => db.Applications.SingleAsync(a => a.Id == applicationId)))
            .Status.Should().Be(ApplicationStatus.Submitted);
    }

    /// <summary>Governance-41: a Colaborador approval waits behind an Asociado term, and takes over when it ends.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task AsociadoTerm_ColaboradorApprovedMeanwhile_FallsBackAtItsEnd()
    {
        var member = await SignInAsync(DevPersona.Volunteer);
        await GrantTierAsync(member, MembershipTier.Asociado);
        Clock.Reset(Instant.FromUtc(2027, 11, 15, 12, 0));
        await GrantTierAsync(member, MembershipTier.Colaborador);
        (await TierOfAsync(member.Id)).Should().Be(MembershipTier.Asociado);

        Clock.Reset(Instant.FromUtc(2028, 1, 1, 6, 0));
        using (var scope = Factory.Services.CreateScope())
            await ActivatorUtilities.CreateInstance<MembershipTierExpiryJob>(scope.ServiceProvider).ExecuteAsync();

        (await TierOfAsync(member.Id)).Should().Be(MembershipTier.Colaborador);
    }

    private Task<MembershipTier> TierOfAsync(Guid userId) =>
        Factory.Services.GetRequiredService<IGovernanceService>().GetMembershipTierAsync(userId);
}
