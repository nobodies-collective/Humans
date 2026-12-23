using AwesomeAssertions;
using Humans.Shifts.Contracts;
using Humans.Shifts.Models;
using Humans.Shifts.Services;
using Humans.Teams.Contracts;
using NodaTime;
using NSubstitute;

namespace Humans.Shifts.Tests.Models;

/// <summary>Shifts on day -5 (Build), 1 and 3 (Event); the viewer marked -5 and 3 unless a test says otherwise.</summary>
public class ShiftBrowsePageBuilderMyDaysTests
{
    private readonly IShiftManagement _shiftManagement = Substitute.For<IShiftManagement>();
    private readonly ITeamService _teamService = Substitute.For<ITeamService>();

    private static readonly BurnSettingsInfo Event = new(
        Id: Guid.NewGuid(),
        EventName: "Test Event 2026",
        Year: 2026,
        TimeZoneId: "Europe/Madrid",
        GateOpeningDate: new LocalDate(2026, 7, 1),
        BuildStartOffset: -14,
        EventEndOffset: 6,
        StrikeEndOffset: 9,
        FirstCrewStartOffset: -14,
        SetupWeekStartOffset: -10,
        PreEventWeekStartOffset: -7,
        FinishingWeekendStartOffset: -3,
        EarlyEntryCapacity: new Dictionary<int, int>(),
        BarriosEarlyEntryAllocation: null,
        EarlyEntryClose: null,
        IsShiftBrowsingOpen: true);

    private static readonly ShiftBrowsePageRequest Request = new(
        Event, [], [], [],
        DepartmentId: null, FromDate: null, ToDate: null, Period: null, Day: null,
        TagIds: null, Sort: null, Periods: null, Flags: ShiftBrowseQueryFlags.None,
        AvailableDayOffsets: [-5, 3]);

    private async Task<ShiftBrowseViewModel> BuildAsync(ShiftBrowsePageRequest request)
    {
        var shifts = new[] { -5, 1, 3 }
            .Select(day => UrgentShiftFixtures.Urgent(
                shift: UrgentShiftFixtures.Shift(rotaId: Guid.NewGuid(), dayOffset: day), burn: Event))
            .ToList();
        _shiftManagement.GetBrowseShiftsAsync(Arg.Any<ShiftBrowseQuery>(), Arg.Any<CancellationToken>()).Returns(shifts);
        _shiftManagement.GetTagsAsync(ct: Arg.Any<CancellationToken>()).Returns([]);
        _shiftManagement.GetDepartmentCoveragePiesAsync(
                Arg.Any<Guid>(), Arg.Any<LocalDate?>(), Arg.Any<LocalDate?>(),
                Arg.Any<IReadOnlyCollection<int>?>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _teamService.GetTeamsAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, TeamInfo>());
        return await new ShiftBrowsePageBuilder(
            _shiftManagement, Substitute.For<IBurnSettingsService>(), _teamService).BuildAsync(request);
    }

    private static IEnumerable<int> ShownDays(ShiftBrowseViewModel model) =>
        model.UrgencyRankedRotas.SelectMany(r => r.Shifts).Select(s => s.Shift.DayOffset).Order();

    [HumansFact]
    public async Task BuildAsync_DaysMarked_ShowsOnlyThoseDays()
    {
        var model = await BuildAsync(Request);

        ShownDays(model).Should().Equal(-5, 3);
        model.IsMyDaysOnly.Should().BeTrue();
        model.DayOptions.Should().HaveCount(3);
        await _shiftManagement.Received(1).GetDepartmentCoveragePiesAsync(
            Event.Id, null, null,
            Arg.Is<IReadOnlyCollection<int>?>(d => d != null && d.SequenceEqual(new[] { -5, 3 })), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task BuildAsync_AllDates_ShowsEveryDay()
    {
        var model = await BuildAsync(Request with { AllDates = true });

        ShownDays(model).Should().Equal(-5, 1, 3);
        model.IsMyDaysOnly.Should().BeFalse();
        model.CanFilterMyDays.Should().BeTrue();
    }

    [HumansFact]
    public async Task BuildAsync_NoDaysMarked_ShowsEveryDay()
    {
        var model = await BuildAsync(Request with { AvailableDayOffsets = [] });

        ShownDays(model).Should().Equal(-5, 1, 3);
        model.HasMyDays.Should().BeFalse();
        model.CanFilterMyDays.Should().BeFalse();
    }

    [HumansFact]
    public async Task BuildAsync_PhasesSelected_NarrowsWithinMarkedDays()
    {
        var model = await BuildAsync(Request with { Periods = ["Event", "Strike"] });

        ShownDays(model).Should().Equal(3);
    }

    [HumansTheory]
    [Xunit.InlineData("2026-07-02", null)]
    [Xunit.InlineData(null, "2026-07-02")]
    public async Task BuildAsync_ViewerPicksDates_IgnoresMarkedDays(string? day, string? fromDate)
    {
        var model = await BuildAsync(Request with { Day = day, FromDate = fromDate });

        model.IsMyDaysOnly.Should().BeFalse();
        model.CanFilterMyDays.Should().BeFalse();
        ShownDays(model).Should().Contain(1);
    }
}
