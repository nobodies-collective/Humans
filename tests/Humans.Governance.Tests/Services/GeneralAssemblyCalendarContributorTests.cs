using AwesomeAssertions;
using Humans.Auth.Contracts;
using Humans.Calendar.Contracts;
using Humans.Governance.Contracts;
using Humans.Governance.Data;
using Humans.Governance.Domain;
using Humans.Governance.Services;
using Humans.Governance.Services.Contributors;
using Humans.Governance.Services.Dtos;
using Humans.Governance.Tests.Infrastructure;
using Microsoft.Extensions.Localization;
using NodaTime;
using NSubstitute;

namespace Humans.Governance.Tests.Services;

public sealed class GeneralAssemblyCalendarContributorTests : IDisposable
{
    private const string MeetingUrl = "https://meet.example.org/ga";

    private readonly AssemblyVoteServiceFixture _fx = new();
    private readonly Guid _actorId = Guid.NewGuid();
    private readonly IApplicationRepository _applications = Substitute.For<IApplicationRepository>();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();

    public void Dispose() => _fx.Dispose();

    [HumansFact]
    public async Task GetCalendarItemsForUserAsync_Announced_ListsMeetingLink()
    {
        var member = Guid.NewGuid();
        _applications.GetActiveApprovedTierUserIdsAsync(MembershipTier.Colaborador, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns([member]);
        var contributor = NewContributor();
        var assemblyId = await CreateAssemblyAsync();

        (await contributor.GetCalendarItemsForUserAsync(member, CancellationToken.None)).Should().BeEmpty();

        await _fx.AsAdmin(_actorId).AnnounceAsync(assemblyId, IndicativeAudience.None);
        var item = (await contributor.GetCalendarItemsForUserAsync(member, CancellationToken.None)).Should().ContainSingle().Subject;

        item.Kinds.Should().Be(CalendarItemKinds.Assembly);
        item.Uid.Should().Be($"general-assembly-{assemblyId}@humans.nobodies.team");
        item.Summary.Should().Be("General Assembly");
        item.LocationUrl.Should().Be(MeetingUrl);
        item.Location.Should().BeNull();
        item.Url.Should().Be($"/Governance/Assembly/{assemblyId}");
    }

    [HumansFact]
    public async Task GetCalendarItemsForUserAsync_OutsideAssociation_ListsNothing()
    {
        var assemblyId = await CreateAssemblyAsync();
        await _fx.AsAdmin(_actorId).AnnounceAsync(assemblyId, IndicativeAudience.None);

        (await NewContributor().GetCalendarItemsForUserAsync(Guid.NewGuid(), CancellationToken.None)).Should().BeEmpty();
    }

    private GeneralAssemblyCalendarContributor NewContributor()
    {
        var localizer = Substitute.For<IStringLocalizer<GovernanceResource>>();
        localizer["Governance_Assembly_Title"].Returns(new LocalizedString("Governance_Assembly_Title", "General Assembly"));
        return new GeneralAssemblyCalendarContributor(
            _fx.Service, new GovernanceBodyRosters(_applications, _roles, _fx.Clock), localizer);
    }

    private async Task<Guid> CreateAssemblyAsync() =>
        (await _fx.AsBoard(_actorId).CreateAssemblyAsync(
            new GeneralAssemblyDraft(
                _fx.Clock.GetCurrentInstant() + Duration.FromDays(15),
                MeetingUrl,
                new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = "Join at 18:00." })))!.Value;
}
