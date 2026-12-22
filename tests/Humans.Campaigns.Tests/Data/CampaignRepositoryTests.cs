using AwesomeAssertions;
using Humans.Campaigns.Data;
using Humans.Campaigns.Domain;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NodaTime.Testing;

namespace Humans.Campaigns.Tests.Data;

public sealed class CampaignRepositoryTests
{
    private readonly FakeClock _clock = new(Instant.FromUtc(2026, 3, 31, 12, 0));

    private readonly TestDbContextFactory<CampaignsDbContext> _factory =
        new(TestDbOptions.InMemory<CampaignsDbContext>());

    private readonly CampaignsDbContext _db;
    private readonly CampaignRepository _repository;

    public CampaignRepositoryTests()
    {
        _db = _factory.CreateDbContext();
        _repository = new CampaignRepository(_factory);
    }

    [HumansFact]
    public async Task ReassignGrantsToUserAsync_SecondRowSameCampaign_Drops()
    {
        // Pre-index data could hold two source grants on one campaign; moving
        // both would violate the unique (CampaignId, UserId) index, so the
        // second must drop. The in-memory provider doesn't enforce the index —
        // this pins the dedup logic, not the constraint.
        var source = Guid.NewGuid();
        var target = Guid.NewGuid();
        var campaign = await SeedCampaignAsync(CampaignStatus.Active);
        await SeedGrantAsync(campaign, "DUP-1", userId: source);
        await SeedGrantAsync(campaign, "DUP-2", userId: source);

        await _repository.ReassignGrantsToUserAsync(
            source, target, _clock.GetCurrentInstant());

        (await _db.CampaignGrants.CountAsync(g => g.UserId == target))
            .Should().Be(1);
        (await _db.CampaignGrants.AsNoTracking()
            .CountAsync(g => g.UserId == source))
            .Should().Be(0);
    }

    [HumansFact]
    public async Task GetActiveOrCompletedGrantsForUserAsync_DraftCampaign_Excluded()
    {
        var userId = Guid.NewGuid();
        var draft = await SeedCampaignAsync(CampaignStatus.Draft);
        var active = await SeedCampaignAsync(CampaignStatus.Active);
        var completed = await SeedCampaignAsync(CampaignStatus.Completed);
        await SeedGrantAsync(draft, "D", userId: userId);
        var activeGrant = await SeedGrantAsync(active, "A", userId: userId);
        var completedGrant = await SeedGrantAsync(completed, "C", userId: userId);
        await SeedGrantAsync(active, "OTHER", userId: Guid.NewGuid());

        var grants = await _repository.GetGrantsForUserAsync(
            userId);

        grants.Select(g => g.Id).Should().BeEquivalentTo([activeGrant.Id, completedGrant.Id]);
    }

    [HumansFact]
    public async Task GetAllGrantsForUserAsync_AnyStatus_ReturnsOwnGrants()
    {
        var userId = Guid.NewGuid();
        var draft = await SeedCampaignAsync(CampaignStatus.Draft);
        var active = await SeedCampaignAsync(CampaignStatus.Active);
        var draftGrant = await SeedGrantAsync(draft, "D", userId: userId);
        var activeGrant = await SeedGrantAsync(active, "A", userId: userId);
        await SeedGrantAsync(active, "OTHER", userId: Guid.NewGuid());

        var grants = await _repository.GetAllGrantsForUserAsync(
            userId);

        grants.Select(g => g.Id).Should().BeEquivalentTo([draftGrant.Id, activeGrant.Id]);
    }

    [HumansFact]
    public async Task GetAvailableCodesAsync_FreeCodes_ComeInImportOrder()
    {
        var campaign = await SeedCampaignAsync(CampaignStatus.Active);
        var granted = await SeedGrantAsync(campaign, "GRANTED");
        await _db.CampaignCodes.AddRangeAsync(
            NewCode(campaign, "THIRD", importOrder: 3),
            NewCode(campaign, "FIRST", importOrder: 1),
            NewCode(campaign, "SECOND", importOrder: 2));
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var codes = await _repository.GetAvailableCodesAsync(
            campaign.Id, limit: 2);

        codes.Select(c => c.Code).Should().Equal("FIRST", "SECOND");
        codes.Should().NotContain(c => c.Id == granted.CampaignCodeId);
    }

    private async Task<Campaign> SeedCampaignAsync(CampaignStatus status, Instant? createdAt = null)
    {
        var campaign = new Campaign
        {
            Id = Guid.NewGuid(),
            Title = "Repo Campaign",
            EmailSubject = "Subject",
            EmailBodyTemplate = "Body",
            Status = status,
            CreatedAt = createdAt ?? _clock.GetCurrentInstant(),
            CreatedByUserId = Guid.NewGuid(),
        };
        _db.Campaigns.Add(campaign);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        return campaign;
    }

    private async Task<CampaignGrant> SeedGrantAsync(
        Campaign campaign, string code, Guid? userId = null, Instant? redeemedAt = null)
    {
        var codeRow = new CampaignCode
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            Code = code,
            ImportedAt = _clock.GetCurrentInstant(),
        };
        var grant = new CampaignGrant
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            CampaignCodeId = codeRow.Id,
            UserId = userId ?? Guid.NewGuid(),
            AssignedAt = _clock.GetCurrentInstant(),
            RedeemedAt = redeemedAt,
        };
        _db.CampaignCodes.Add(codeRow);
        _db.CampaignGrants.Add(grant);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        return grant;
    }

    private CampaignCode NewCode(Campaign campaign, string code, int importOrder) => new()
    {
        Id = Guid.NewGuid(),
        CampaignId = campaign.Id,
        Code = code,
        ImportOrder = importOrder,
        ImportedAt = _clock.GetCurrentInstant(),
    };

}
