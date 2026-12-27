using AwesomeAssertions;
using Xunit;
using Humans.Auth.Contracts;
using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Settings.Contracts;
using Humans.Tickets.Data;
using Humans.Tickets.Domain.Checkout;
using Humans.Tickets.Services.Checkout;
using Humans.Tickets.Services.Forecast;
using NodaTime;
using NSubstitute;

namespace Humans.Tickets.Tests.Services.Forecast;

public sealed class TicketForecastServiceTests : TicketsTestHarness
{
    private static readonly LocalDate Gates = new(2027, 7, 1);
    private readonly ITicketCheckoutService _checkout = Substitute.For<ITicketCheckoutService>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly ITicketForecastModel _model = Substitute.For<ITicketForecastModel>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly List<TicketCheckoutTicket> _tickets = [];
    private readonly TicketingSettings _ticketing = new()
    {
        Id = Guid.NewGuid(),
        EventSettingsId = Guid.NewGuid(),
        Mode = TicketSalesMode.Open,
        Capacity = 3000,
    };

    public TicketForecastServiceTests() : base(Instant.FromUtc(2027, 2, 1, 3, 20))
    {
        _checkout.ListTicketingSettingsAsync(Arg.Any<CancellationToken>()).Returns([_ticketing]);
        _checkout.GetTicketingSettingsAsync(_ticketing.Id, Arg.Any<CancellationToken>()).Returns(_ticketing);
        _checkout.GetTicketsForSettingsAsync(_ticketing.Id, Arg.Any<CancellationToken>()).Returns(_ => _tickets);
        _settings.GetEventSettingsByIdAsync(_ticketing.EventSettingsId, Arg.Any<CancellationToken>()).Returns(new EventSettingsInfo(
            _ticketing.EventSettingsId, "Burn", 2027, "Europe/Madrid", Gates, -10, 5, 10, new Dictionary<int, int>(), null, null));
        UseModel("one", new ForecastRange(1, 3000));
    }

    private void UseModel(string key, ForecastRange range)
    {
        _model.Key.Returns(key);
        _model.Predict(Arg.Any<ForecastInput>()).Returns(range);
    }

    private TicketForecastService NewService(ISystemRoleService? roles = null) => new(
        new TicketForecastRepository(TicketsDbFactory), _checkout, _model, _settings,
        TestTicketsCaller.Create(new FakeCurrentUserContext().AsUser(Guid.NewGuid()), roles), _audit, Clock);

    private void Sell(int count, TicketCheckoutTicketState state = TicketCheckoutTicketState.Valid)
    {
        for (var i = 0; i < count; i++)
            _tickets.Add(new TicketCheckoutTicket { Id = Guid.NewGuid(), State = state, IssuedAt = Clock.GetCurrentInstant() });
    }

    private async Task<ForecastHistory> HistoryAsync() => (await NewService().GetForEventAsync(_ticketing.EventSettingsId))!;

    [HumansFact]
    public async Task TakeSnapshots_ModelChanges_KeepsEarlierDays()
    {
        await NewService().TakeSnapshotsAsync();
        Clock.AdvanceDays(1);
        UseModel("two", new ForecastRange(500, 900));
        await NewService().TakeSnapshotsAsync();

        (await HistoryAsync()).Days.Select(d => (d.ModelKey, d.Low, d.High))
            .Should().Equal(("one", 1, 3000), ("two", 500, 900));
    }

    [HumansFact]
    public async Task TakeSnapshots_SameDayTwice_ReplacesTheDay()
    {
        await NewService().TakeSnapshotsAsync();
        Sell(3);
        await NewService().TakeSnapshotsAsync();

        (await HistoryAsync()).Days.Should().ContainSingle().Which.Sold.Should().Be(3);
    }

    [HumansFact]
    public async Task TakeSnapshots_CountsOnlyHeldTickets()
    {
        Sell(2);
        Sell(1, TicketCheckoutTicketState.Offered);
        Sell(1, TicketCheckoutTicketState.Resold);
        Sell(1, TicketCheckoutTicketState.Void);

        await NewService().TakeSnapshotsAsync();

        (await HistoryAsync()).Latest.Sold.Should().Be(3);
    }

    [HumansFact]
    public async Task TakeSnapshots_MidSale_PassesTheShareOfTheWindow()
    {
        Sell(10);
        Clock.AdvanceDays(75);
        await NewService().TakeSnapshotsAsync();

        _model.Received().Predict(new ForecastInput(10, 3000, 0.5));
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TakeSnapshots_FirstSaleLateOrRefunded_KeepsStart(bool refunded)
    {
        if (refunded) Sell(1, TicketCheckoutTicketState.Void);
        else await NewService().TakeSnapshotsAsync();
        Clock.AdvanceDays(75);
        Sell(10);
        await NewService().TakeSnapshotsAsync();

        _model.Received().Predict(new ForecastInput(10, 3000, 0.5));
    }

    [HumansFact]
    public async Task TakeSnapshots_SalesCloseBeforeGates_EndsTheWindowThere()
    {
        Sell(10);
        _ticketing.SalesCloseAt = Instant.FromUtc(2027, 4, 2, 10, 0);
        Clock.AdvanceDays(30);
        await NewService().TakeSnapshotsAsync();

        _model.Received().Predict(new ForecastInput(10, 3000, 0.5));
    }

    [HumansFact]
    public async Task TakeSnapshots_ResaleOnly_TreatsSalesAsOver()
    {
        Sell(10);
        _ticketing.Mode = TicketSalesMode.ResaleOnly;
        await NewService().TakeSnapshotsAsync();

        _model.Received().Predict(new ForecastInput(10, 3000, 1));
    }

    [HumansTheory]
    [InlineData("closed")]
    [InlineData("cancelled")]
    [InlineData("gates")]
    public async Task TakeSnapshots_NotSelling_HasEnded(string state)
    {
        if (string.Equals(state, "closed", StringComparison.Ordinal)) _ticketing.Mode = TicketSalesMode.Closed;
        if (string.Equals(state, "cancelled", StringComparison.Ordinal)) _ticketing.CancelledAt = Clock.GetCurrentInstant();
        if (string.Equals(state, "gates", StringComparison.Ordinal)) Clock.AdvanceDays(151);

        (await NewService().TakeSnapshotsAsync()).Should().Be(0);
        (await NewService().HasEndedAsync(_ticketing)).Should().BeTrue();
    }

    [HumansFact]
    public async Task SetOverride_ShowsFromTodayUntilRemoved()
    {
        await NewService().TakeSnapshotsAsync();
        Clock.AdvanceDays(1);
        (await NewService().SetOverrideAsync(_ticketing.Id, 1500, 1900)).Succeeded.Should().BeTrue();
        Clock.AdvanceDays(1);
        await NewService().TakeSnapshotsAsync();
        Clock.AdvanceDays(1);
        (await NewService().RemoveOverrideAsync(_ticketing.Id)).Succeeded.Should().BeTrue();

        (await HistoryAsync()).Days.Select(d => (d.ModelKey, d.Low, d.High))
            .Should().Equal(("one", 1, 3000), (null, 1500, 1900), (null, 1500, 1900), ("one", 1, 3000));
        await _audit.ReceivedWithAnyArgs(2).LogAsync(default!, default!, default, default!, default(Guid));
    }

    [HumansFact]
    public async Task SetOverride_SoldPassesTheRange_ShowsSold()
    {
        Sell(5);
        await NewService().TakeSnapshotsAsync();

        await NewService().SetOverrideAsync(_ticketing.Id, 1, 3);

        (await HistoryAsync()).Latest.Should().BeEquivalentTo(new { Low = 5, High = 5 });
    }

    [HumansFact]
    public async Task SetOverride_LowestAboveHighest_IsRefused()
    {
        await NewService().TakeSnapshotsAsync();

        (await NewService().SetOverrideAsync(_ticketing.Id, 10, 5)).Refusal.Should().Contain("lowest number");
    }

    [HumansFact]
    public async Task SetOverride_WithoutTicketsAdmin_IsDenied()
    {
        await NewService().TakeSnapshotsAsync();

        var act = () => NewService(Substitute.For<ISystemRoleService>()).SetOverrideAsync(_ticketing.Id, 1, 2);

        await act.Should().ThrowAsync<AccessDeniedException>().WithMessage("*Tickets Admin*");
    }

    [HumansFact]
    public async Task GetByLink_HidesTicketsSold()
    {
        Sell(5);
        UseModel("one", new ForecastRange(829, 2137));
        await NewService().TakeSnapshotsAsync();
        var admin = await HistoryAsync();

        (await NewService().GetByLinkAsync(admin.Forecast.Id))!.Days.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Low = 800, High = 2100, Sold = (int?)null });
        admin.Latest.Should().BeEquivalentTo(new { Low = 829, High = 2137, Sold = 5 });
    }

    [HumansFact]
    public async Task GetByLink_UnknownId_IsNull()
    {
        await NewService().TakeSnapshotsAsync();

        (await NewService().GetByLinkAsync(Guid.NewGuid())).Should().BeNull();
        (await NewService().GetByLinkAsync((await HistoryAsync()).Forecast.Id)).Should().NotBeNull();
    }
}
