using AwesomeAssertions;
using Humans.Calendar.Contracts;
using Humans.Workgroups.Domain;
using Humans.Workgroups.Services.Contributors;
using Humans.Workgroups.Tests.Infrastructure;
using NodaTime;

namespace Humans.Workgroups.Tests.Services.Contributors;

/// <summary>
/// Workgroups' part of My calendar: a member's meetings, and public ones for everyone. A Dormant group's meetings
/// and soft-deleted ones appear for nobody.
/// </summary>
public sealed class WorkgroupCalendarContributorTests : WorkgroupsTestHarness
{
    private WorkgroupCalendarContributor NewContributor() => new(NewService());

    [HumansFact]
    public async Task PersonalFeed_ActiveGroupMember_IncludesMeetings()
    {
        var workgroup = await SeedWorkgroupAsync(status: WorkgroupStatus.Active);
        var member = workgroup.Members.Single().UserId;
        var meeting = await AddMeetingAsync(workgroup.Id, Clock.GetCurrentInstant().Plus(Duration.FromDays(1)));

        var items = await NewContributor().GetCalendarItemsForUserAsync(member, CancellationToken.None);

        items.Should().ContainSingle(i => i.Uid == $"workgroup-meeting-{meeting.Id}@humans.nobodies.team");
    }

    [HumansFact]
    public async Task PersonalFeed_ExcludesMeetingsOfDormantGroups()
    {
        var workgroup = await SeedWorkgroupAsync(
            status: WorkgroupStatus.Dormant, dormantReason: WorkgroupDormantReason.Quiet);
        var member = workgroup.Members.Single().UserId;
        await AddMeetingAsync(workgroup.Id, Clock.GetCurrentInstant().Plus(Duration.FromDays(1)));

        var items = await NewContributor().GetCalendarItemsForUserAsync(member, CancellationToken.None);

        items.Should().BeEmpty();
    }

    [HumansFact]
    public async Task PersonalFeed_NotMember_ExcludesMeetings()
    {
        var workgroup = await SeedWorkgroupAsync(status: WorkgroupStatus.Active);
        await AddMeetingAsync(workgroup.Id, Clock.GetCurrentInstant().Plus(Duration.FromDays(1)));
        var outsider = SeedUser("Outsider");

        var items = await NewContributor().GetCalendarItemsForUserAsync(outsider, CancellationToken.None);

        items.Should().BeEmpty();
    }

    [HumansFact]
    public async Task PersonalFeed_ExcludesASoftDeletedMeeting()
    {
        var workgroup = await SeedWorkgroupAsync(status: WorkgroupStatus.Active);
        var member = workgroup.Members.Single().UserId;
        var now = Clock.GetCurrentInstant();
        await AddMeetingAsync(workgroup.Id, now.Plus(Duration.FromDays(1)), deletedAt: now);

        var items = await NewContributor().GetCalendarItemsForUserAsync(member, CancellationToken.None);

        items.Should().BeEmpty();
    }

    [HumansFact]
    public async Task PublicMeeting_NotMember_IsListedAsPublic()
    {
        var workgroup = await SeedWorkgroupAsync(status: WorkgroupStatus.Active);
        var member = workgroup.Members.Single().UserId;
        var starts = Clock.GetCurrentInstant().Plus(Duration.FromDays(1));
        var meeting = await AddMeetingAsync(workgroup.Id, starts, isPublic: true, weeklyIn: "Europe/Madrid");
        await AddMeetingAsync(workgroup.Id, starts);

        var forOutsider = await NewContributor().GetCalendarItemsForUserAsync(SeedUser("Outsider"), CancellationToken.None);
        var forMember = await NewContributor().GetCalendarItemsForUserAsync(member, CancellationToken.None);

        var item = forOutsider.Should().ContainSingle().Which;
        item.Uid.Should().Be($"workgroup-meeting-{meeting.Id}@humans.nobodies.team");
        item.Kinds.Should().Be(CalendarItemKinds.Public);
        item.RecurrenceRule.Should().Be("FREQ=WEEKLY");
        item.RecurrenceTimezone.Should().Be("Europe/Madrid");
        forMember.Select(i => i.Kinds).Should().BeEquivalentTo(
            [CalendarItemKinds.Workgroups | CalendarItemKinds.Public, CalendarItemKinds.Workgroups]);
    }

    [HumansFact]
    public async Task PublicMeeting_SensitiveGroup_OnlyReachesMembers()
    {
        var workgroup = await SeedWorkgroupAsync(status: WorkgroupStatus.Active, isSensitive: true);
        var member = workgroup.Members.Single().UserId;
        await AddMeetingAsync(workgroup.Id, Clock.GetCurrentInstant().Plus(Duration.FromDays(1)), isPublic: true);

        var forOutsider = await NewContributor().GetCalendarItemsForUserAsync(SeedUser("Outsider"), CancellationToken.None);
        var forMember = await NewContributor().GetCalendarItemsForUserAsync(member, CancellationToken.None);

        forOutsider.Should().BeEmpty();
        forMember.Should().ContainSingle().Which.Kinds.Should().Be(CalendarItemKinds.Workgroups);
    }
}
