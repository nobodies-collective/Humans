using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Holded.Contracts;
using Humans.Settings.Contracts;
using Humans.Store.Data;
using Humans.Store.Domain;
using Humans.Store.Services;
using Humans.Store.Services.Dtos;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.Store.Tests.Services;

public class CatalogAccountsTests
{
    private FakeCurrentUserContext Caller { get; } = new();

    private readonly IStoreRepository _repo = Substitute.For<IStoreRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IHoldedService _holded = Substitute.For<IHoldedService>();
    private readonly CatalogService _catalog;

    public CatalogAccountsTests()
    {
        _holded.GetChartAsync(Arg.Any<CancellationToken>()).Returns([
            Account(75900008, "Gas cylinders"),
            Account(75900009, "Old ice", archived: true),
            Account(70500000, "Prestaciones de servicios"),
            Account(62900001, "Gas purchases"),
            Account(62990001, "Gas team usage"),
            Account(57200000, "Bank"),
            Account(56000000, "Fianzas recibidas a corto plazo"),
        ]);
        Treasuries(
            new HoldedTreasuryAccountInfo("bank-1", "Sabadell", IsGateway: false, 57200001),
            new HoldedTreasuryAccountInfo("gw-ice", "Stripe - Ice", IsGateway: true, 44100004),
            new HoldedTreasuryAccountInfo("gw-store", "Stripe - Barrio Store", IsGateway: true, 44100003));
        _catalog = new CatalogService(_repo, _audit, new FakeClock(Instant.FromUtc(2026, 3, 14, 12, 0)), _holded,
            new StoreEvents(Substitute.For<ISettingsService>(), new FakeClock(Instant.FromUtc(2026, 3, 14, 12, 0))),
            TestStoreCaller.Create(Caller),
            NullLogger<CatalogService>.Instance);
    }

    [HumansFact]
    public async Task Choices_UnarchivedChart_SplitIntoThreeBlocks()
    {
        var choices = await _catalog.GetAccountChoicesAsync();

        choices.Income.Should().BeEquivalentTo(
        [
            new AccountChoice(70500000, "Prestaciones de servicios"),
            new AccountChoice(75900008, "Gas cylinders"),
        ]);
        choices.Cost.Select(c => c.Number).Should().Equal(62900001);
        choices.TeamUsage.Select(c => c.Number).Should().Equal(62990001);
        choices.Income.Single(c => c.Number == 75900008).Label.Should().Be("75900008 · Gas cylinders");
    }

    [HumansFact]
    public async Task Save_AccountNotInChart_IsRefused()
    {
        var product = MakeProduct("Ice");
        _repo.GetProductByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        var draft = CatalogService.MapProduct(product) with { HoldedRevenueAccountNum = 75900009 };

        var result = await _catalog.As(Caller, Guid.NewGuid()).UpdateProductAsync(draft);

        result.Succeeded.Should().BeFalse();
        result.Refusal.Should().Contain("Income account 75900009 is no longer in the Holded chart");
        await _repo.DidNotReceive().UpdateProductAsync(Arg.Any<Product>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Save_AccountAlreadyHeld_AllowsOtherEdits()
    {
        var product = MakeProduct("Ice", income: 75900009);
        _repo.GetProductByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        var draft = CatalogService.MapProduct(product) with { UnitPriceEur = 12m };

        var result = await _catalog.As(Caller, Guid.NewGuid()).UpdateProductAsync(draft);

        result.Succeeded.Should().BeTrue();
    }

    [HumansFact]
    public async Task BulkSave_ChangedRows_OnlyThoseWritten()
    {
        var gas = MakeProduct("Gas");
        var ice = MakeProduct("Ice", income: 75900008);
        _repo.GetAllProductsForEventAsync(Arg.Is<StoreEventKey>(k => k.Year == 2026), Arg.Any<CancellationToken>()).Returns([gas, ice]);

        var result = await _catalog.As(Caller, Guid.NewGuid()).SaveAccountsAsync(new StoreEventKey(Guid.NewGuid(), 2026), [
            new ProductAccounts(gas.Id, 75900008, 62900001, 62990001),
            new ProductAccounts(ice.Id, 75900008, null, null),
        ]);

        result.Succeeded.Should().BeTrue();
        await _repo.Received(1).UpdateProductAsync(
            Arg.Is<Product>(p => p.Id == gas.Id && p.HoldedRevenueAccountNum == 75900008
                && p.HoldedExpenseAccountNum == 62900001 && p.HoldedTransferAccountNum == 62990001),
            Arg.Any<CancellationToken>());
        await _repo.DidNotReceive().UpdateProductAsync(Arg.Is<Product>(p => p.Id == ice.Id), Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(
            StoreAuditActions.StoreProductUpdated, StoreAuditSubjectTypes.Product, gas.Id,
            Arg.Is<string>(s => s.Contains("income 75900008")));
    }

    [HumansFact]
    public async Task BulkSave_OneBadRow_WritesNothing()
    {
        var gas = MakeProduct("Gas");
        var ice = MakeProduct("Ice");
        _repo.GetAllProductsForEventAsync(Arg.Is<StoreEventKey>(k => k.Year == 2026), Arg.Any<CancellationToken>()).Returns([gas, ice]);

        var result = await _catalog.As(Caller, Guid.NewGuid()).SaveAccountsAsync(new StoreEventKey(Guid.NewGuid(), 2026), [
            new ProductAccounts(gas.Id, 75900008, null, null),
            new ProductAccounts(ice.Id, null, 62990001, null),
        ]);

        result.Succeeded.Should().BeFalse();
        result.Refusal.Should().Be("Ice: Cost account 62990001 is no longer in the Holded chart. Pick another.");
        await _repo.DidNotReceive().UpdateProductAsync(Arg.Any<Product>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Settings_StripeTreasury_SavedWithAudit()
    {
        var actor = Guid.NewGuid();

        var saved = await _catalog.As(Caller, actor).SaveSettingsAsync(new StoreSettingsDto(" gw-store ", 400m));

        saved.Succeeded.Should().BeTrue();
        await _repo.Received(1).SaveSettingsAsync(
            Arg.Is<StoreSettings>(s => s.StripeGatewayTreasuryId == "gw-store" && s.SimplifiedInvoiceThresholdEur == 400m),
            Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(StoreAuditActions.StoreSettingsUpdated, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Is<string>(d => d.Contains("Stripe - Barrio Store (44100003) [gw-store]")));
    }

    [HumansFact]
    public async Task GatewayChoices_MixedTreasuries_OnlyGatewaysListed()
    {
        var choices = await _catalog.GetGatewayChoicesAsync();

        choices!.Select(c => c.Label).Should().Equal("Stripe - Barrio Store (44100003)", "Stripe - Ice (44100004)");
    }

    [HumansTheory]
    [InlineData("bank-1")]
    [InlineData("gw-gone")]
    public async Task Settings_TreasuryNotAGateway_IsRefused(string id)
    {
        // Already saved, so an account Holded dropped can't be saved again either.
        SavedGateway(id);

        var result = await _catalog.As(Caller, Guid.NewGuid()).SaveSettingsAsync(new StoreSettingsDto(id, 400m));

        result.Refusal.Should().Contain("not in Holded's list");
        await _repo.DidNotReceiveWithAnyArgs().SaveSettingsAsync(default!);
    }

    [HumansFact]
    public async Task Settings_TreasuryCleared_IsSaved()
    {
        SavedGateway("gw-store");

        (await _catalog.As(Caller, Guid.NewGuid()).SaveSettingsAsync(new StoreSettingsDto("", 400m))).Succeeded.Should().BeTrue();

        await _repo.Received(1).SaveSettingsAsync(
            Arg.Is<StoreSettings>(s => s.StripeGatewayTreasuryId == null), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Settings_HoldedUnreadable_KeepsTheSavedTreasury()
    {
        SavedGateway("gw-store");
        Unreadable();

        var result = await _catalog.As(Caller, Guid.NewGuid()).SaveSettingsAsync(new StoreSettingsDto("gw-store", 250m));

        result.Succeeded.Should().BeTrue();
        await _repo.Received(1).SaveSettingsAsync(
            Arg.Is<StoreSettings>(s => s.StripeGatewayTreasuryId == "gw-store" && s.SimplifiedInvoiceThresholdEur == 250m),
            Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(null)]
    [InlineData("gw-ice")]
    public async Task Settings_HoldedUnreadable_RefusesAChange(string? id)
    {
        SavedGateway("gw-store");
        Unreadable();

        var result = await _catalog.As(Caller, Guid.NewGuid()).SaveSettingsAsync(new StoreSettingsDto(id, 400m));

        result.Refusal.Should().Contain("Holded can't be read right now");
        await _repo.DidNotReceiveWithAnyArgs().SaveSettingsAsync(default!);
    }

    private void Treasuries(params HoldedTreasuryAccountInfo[] accounts) =>
        _holded.GetTreasuryAccountsAsync(Arg.Any<CancellationToken>()).Returns(accounts);

    private void Unreadable() =>
        _holded.GetTreasuryAccountsAsync(Arg.Any<CancellationToken>()).Returns((IReadOnlyList<HoldedTreasuryAccountInfo>?)null);

    private void SavedGateway(string id) =>
        _repo.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(new StoreSettings { StripeGatewayTreasuryId = id });

    private static HoldedChartAccountInfo Account(int number, string name, bool archived = false) =>
        new(number, name, null, archived, 0m);

    private static Product MakeProduct(string name, int? income = null) => new()
    {
        Id = Guid.NewGuid(),
        EventSettingsId = StoreTestEvents.Active.Id,
        Name = name,
        UnitPriceEur = 10m,
        VatRatePercent = 21m,
        OrderableUntil = new LocalDate(2026, 8, 1),
        IsActive = true,
        HoldedRevenueAccountNum = income,
    };
}
