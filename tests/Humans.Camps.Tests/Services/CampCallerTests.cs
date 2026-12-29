using AwesomeAssertions;
using Humans.Base.Authorization;
using Humans.Base.Enums;
using NSubstitute;
using Xunit;

namespace Humans.Camps.Tests.Services;

/// <summary>Who may run Camps writes: Camps Admin or Admin for the admin verbs, a camp's lead for its own camp.</summary>
public sealed class CampCallerTests : CampsTestHarness
{
    private readonly Guid _lead = Guid.NewGuid();
    private readonly CampInfo _camp;

    public CampCallerTests()
    {
        SystemRoles.IsUserAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        var season = new CampSeasonInfo(Guid.NewGuid(), Guid.NewGuid(), null,
            "Camp", string.Empty, string.Empty, [], CampSeasonStatus.Active,
            YesNoMaybe.No, YesNoMaybe.No, AdultPlayspacePolicy.No,
            0, null, null, null, 0, null, null)
        { EventSettingsId = Guid.NewGuid() };
        _camp = new CampInfo(season.CampId, "slug", "camp@example.com", "+34 600 000 000", false, 0, [season]) { LeadUserIds = [_lead] };
        CampReads.GetCampByIdAsync(_camp.Id, Arg.Any<CancellationToken>()).Returns(_camp);
    }

    [HumansTheory]
    [InlineData("nobody")]
    [InlineData("system")]
    [InlineData("member")]
    public async Task RequireCampsAdminAsync_NotCampsAdmin_Throws(string caller)
    {
        SetCaller(caller);

        var act = () => CampCaller.RequireCampsAdminAsync(CancellationToken.None);

        await act.Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansFact]
    public async Task RequireCampsAdminAsync_CampsAdmin_ReturnsCaller()
    {
        var admin = Guid.NewGuid();
        SystemRoles.HasActiveRoleAsync(admin, CampsRoles.CampsAdmin, Arg.Any<CancellationToken>()).Returns(true);
        Caller.AsUser(admin);

        (await CampCaller.RequireCampsAdminAsync(CancellationToken.None)).Should().Be(admin);
    }

    [HumansFact]
    public async Task RequireAdminAsync_CampsAdmin_Throws()
    {
        var campsAdmin = Guid.NewGuid();
        SystemRoles.HasActiveRoleAsync(campsAdmin, CampsRoles.CampsAdmin, Arg.Any<CancellationToken>()).Returns(true);
        Caller.AsUser(campsAdmin);

        var act = () => CampCaller.RequireAdminAsync(CancellationToken.None);

        await act.Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansTheory]
    [InlineData("nobody")]
    [InlineData("system")]
    [InlineData("member")]
    public async Task RequireCampManagerAsync_NotLead_Throws(string caller)
    {
        SetCaller(caller);

        var act = () => CampCaller.RequireCampManagerAsync(_camp.Id, CancellationToken.None);

        await act.Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansFact]
    public async Task RequireCampManagerAsync_Lead_ReturnsCaller()
    {
        Caller.AsUser(_lead);

        (await CampCaller.RequireCampManagerAsync(_camp.Id, CancellationToken.None)).Should().Be(_lead);
    }

    [HumansFact]
    public async Task RequireCampManagerAsync_KeyHolder_ReturnsCaller()
    {
        var holder = Guid.NewGuid();
        Caller.AsUser(holder);
        Permissions.HasAsync(CampsPermissions.Manage, CampOwner.Of(_camp.Id), Arg.Any<CancellationToken>()).Returns(true);

        (await CampCaller.RequireCampManagerAsync(_camp.Id, CancellationToken.None)).Should().Be(holder);
    }

    private void SetCaller(string caller)
    {
        _ = caller switch
        {
            "nobody" => Caller.AsNobody(),
            "system" => Caller.AsSystem("job"),
            _ => Caller.AsUser(Guid.NewGuid()),
        };
    }
}
