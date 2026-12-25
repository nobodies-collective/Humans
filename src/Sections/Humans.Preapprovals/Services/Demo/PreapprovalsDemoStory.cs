using System.Globalization;
using Humans.Base.Demo;
using Humans.Base.Extensions;
using Humans.Base.Interfaces;
using Humans.Finance.Contracts;
using Humans.Preapprovals.Contracts;
using Humans.Preapprovals.Domain;
using NodaTime;

namespace Humans.Preapprovals.Services.Demo;

/// <summary>
/// Five programs: a fixed one taking applications; a per-grant one, nearly spent, whose deadline is days away; one with
/// no ceiling, managers or grants yet; last season's, past its deadline; and a closed one. Between them their grants
/// have every status. Human 56 holds one of each, so one member's page shows them all.
/// </summary>
/// <remarks>
/// Expenses' story files the claims that hold two of these grants. A used-up grant has no report to open: a report is
/// only approved on its way to Holded, which demo data never reaches.
/// </remarks>
internal sealed class PreapprovalsDemoStory(
    PreapprovalSeeding seeding, IFinanceService finance, IOrgTimeZone orgTimeZone, IClock clock) : IDemoStory
{
    internal static readonly DemoStoryKey StoryKey = new("preapprovals");

    /// <summary>Expenses' story reads the grants by these keys.</summary>
    internal const string GrantKeyPrefix = "preapprovals:grant:";

    /// <summary>Expenses' story files a claim against it; <see cref="HeldPreapprovalDemoStory"/> then takes it back.</summary>
    internal const string RevokedWhileHeld = "art-mirror-maze";

    private const string ProgramKeyPrefix = "preapprovals:program:";

    // Finance's story keys its own demo accounts this way, so a program never books to a real account.
    private const string AccountKeyPrefix = "finance:account:";

    private static readonly IReadOnlyList<ProgramSpec> Programs =
    [
        new("travel", "Travel support",
            "Up to 250 € towards getting to the build. Keep your tickets, the expense report needs them.",
            PerPerson: 250m, Ceiling: 5000m, Accepts: true, ClaimInDays: 40, AgeDays: 45, Managers: [51, 52], Grants:
            [
                new("travel-applied-train", 53, GrantStatus.Applied, 6, Note: "Night train from Lisbon, then the bus from Zaragoza."),
                new("travel-applied-blank", 54, GrantStatus.Applied, 3),
                new("travel-applied-van", 55, GrantStatus.Applied, 1,
                    Note: "Three of us share a van from Lyon with the kitchen boxes. I pay the fuel and the motorway, about 240 € there and back, "
                          + "and the other two help with the driving. We can also bring two people from Perpignan."),
                new("travel-open", 57, GrantStatus.Open, 20, Note: "Coach from Porto."),
                new("travel-open-direct", 58, GrantStatus.Open, 12),
                new("travel-claimed", 56, GrantStatus.Open, 30, Note: "Train from Bilbao."),
                new("travel-used", 59, GrantStatus.Consumed, 38),
                new("travel-declined", 61, GrantStatus.Declined, 25, Note: "Flight from New York."),
                new("travel-revoked", 62, GrantStatus.Revoked, 33),
            ]),
        new("creativity", "Creativity grants",
            "Money for art that everybody can walk up to. Say what you will make and what it costs.",
            PerPerson: null, Ceiling: 4500m, Accepts: true, ClaimInDays: 5, AgeDays: 80, Managers: [63], Account: 1, Grants:
            [
                new("art-applied-sail", 64, GrantStatus.Applied, 4, 1100m, Requested: 1100m,
                    Note: "A shade sail over the square, painted by whoever comes along during build week."),
                new("art-applied-lanterns", 56, GrantStatus.Applied, 2, 320m, Requested: 320m, Note: "Forty more lanterns, so nobody walks in the dark."),
                new("art-open", 56, GrantStatus.Open, 52, 800m, "Wind organ", "Eight pipes tuned to the evening wind.", 1000m),
                new("art-open-direct", 67, GrantStatus.Open, 40, 650m, "Lantern parade"),
                new(RevokedWhileHeld, 68, GrantStatus.Open, 47, 600m, "Mirror maze", "Old wardrobe mirrors, sanded edges.", 600m),
                new("art-used-garden", 69, GrantStatus.Consumed, 61, 1200m, "Sound garden", "Pots, strings and a lot of patience.", 1200m),
                new("art-used-tent", 71, GrantStatus.Consumed, 58, 950m, "Story tent"),
                new("art-declined", 72, GrantStatus.Declined, 44, 2500m, Requested: 2500m, Note: "A fire-breathing bicycle."),
            ]),
        new("site-visits", "Site visit costs", null,
            PerPerson: 60m, Ceiling: null, Accepts: false, ClaimInDays: 90, AgeDays: 2, Managers: [], Grants: []),
        new("last-season", "Last season's travel", "Travel to last season's build and strike.",
            PerPerson: 200m, Ceiling: 2000m, Accepts: true, ClaimInDays: -20, AgeDays: 210, Managers: [52], Grants:
            [
                new("late-open", 56, GrantStatus.Open, 150, Note: "Bus from Madrid."),
                new("late-open-direct", 73, GrantStatus.Open, 140),
                new("late-applied", 74, GrantStatus.Applied, 31, Note: "Sorry, I only saw this now."),
                new("late-used", 76, GrantStatus.Consumed, 160),
                new("late-used-too", 77, GrantStatus.Consumed, 155),
            ]),
        new("workshops", "Workshop materials", "Materials for the autumn workshops.",
            PerPerson: null, Ceiling: 1200m, Accepts: false, ClaimInDays: 20, AgeDays: 95, Managers: [51], Account: 1, Closed: true, Grants:
            [
                new("workshop-open", 78, GrantStatus.Open, 70, 300m, "Welding course"),
                new("workshop-used", 56, GrantStatus.Consumed, 82, 180m, "Bike repair evening"),
                new("workshop-revoked", 56, GrantStatus.Revoked, 75, 240m, "Screen printing"),
                new("workshop-declined", 56, GrantStatus.Declined, 88, 400m, Requested: 400m, Note: "Clay and a second-hand kiln."),
            ]),
    ];

    public DemoStoryKey Key => StoryKey;

    // Reads Finance's demo accounts. Add new("finance") once that story is on main; until then its name sorts first.
    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var made = await world.MadeAsync(AccountKeyPrefix, ct);
        var accounts = (await finance.ListExpenseAccountsAsync(activeOnly: true, ct))
            .Where(a => made.ContainsKey(AccountKeyPrefix + a.AccountNum.ToString(CultureInfo.InvariantCulture)))
            .OrderBy(a => a.AccountNum).ToList();
        if (accounts.Count == 0)
        {
            world.Report("preapprovals: every program needs an expense account, and Finance's story made none, so no programs.");
            return;
        }

        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        foreach (var spec in Programs)
        {
            var programId = await world.EnsureAsync(
                ProgramKeyPrefix + spec.Slug,
                async (id, token) => await seeding.GetProgramAsync(id, token) is not null,
                async (id, token) =>
                {
                    await seeding.AddProgramAsync(
                        Program(id, spec, accounts[spec.Account % accounts.Count], crowd, world.ActorUserId), world.ActorUserId, token);
                    return id;
                },
                ct);
            foreach (var grant in spec.Grants)
            {
                if (!crowd.TryGetValue(DemoCast.HumanKey(grant.Human), out var holder)) continue;
                await world.EnsureAsync(
                    GrantKeyPrefix + grant.Slug,
                    async (id, token) => await seeding.GetGrantAsync(id, token) is not null,
                    async (id, token) =>
                    {
                        await seeding.AddGrantAsync(Grant(id, programId, holder, spec, grant,
                            Managers(spec, crowd).FirstOrDefault(world.ActorUserId)), world.ActorUserId, token);
                        return id;
                    },
                    ct);
            }
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, grantId) in await world.MadeAsync(GrantKeyPrefix, ct))
        {
            await seeding.EndGrantAsync(grantId, world.ActorUserId, ct);
            await world.MarkRetiredAsync(key, ct);
        }
        foreach (var (key, programId) in await world.MadeAsync(ProgramKeyPrefix, ct))
        {
            await seeding.CloseProgramAsync(programId, world.ActorUserId, ct);
            await world.MarkRetiredAsync(key, ct);
        }
    }

    private PreapprovalProgram Program(
        Guid id, ProgramSpec spec, ExpenseAccountOption account, IReadOnlyDictionary<string, Guid> crowd, Guid actorUserId)
    {
        var createdAt = DaysAgo(spec.AgeDays);
        return new PreapprovalProgram
        {
            Id = id,
            Name = spec.Name,
            Description = spec.Description,
            Kind = spec.PerPerson is null ? ProgramKind.PerGrantAmount : ProgramKind.FixedPerPerson,
            PerPersonAmount = spec.PerPerson,
            TotalCeiling = spec.Ceiling,
            HoldedAccountNumber = account.AccountNum,
            HoldedAccountId = account.AccountId,
            AcceptsApplications = spec.Accepts,
            ClaimBy = clock.TodayIn(orgTimeZone.Zone).PlusDays(spec.ClaimInDays),
            Status = spec.Closed ? ProgramStatus.Closed : ProgramStatus.Open,
            CreatedByUserId = actorUserId,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
            Managers =
            [
                .. Managers(spec, crowd).Select(userId => new ProgramManager
                { ProgramId = id, UserId = userId, AddedByUserId = actorUserId, AddedAt = createdAt }),
            ],
        };
    }

    private PreapprovalGrant Grant(
        Guid id, Guid programId, Guid holder, ProgramSpec program, GrantSpec spec, Guid managerUserId)
    {
        var createdAt = DaysAgo(spec.AgeDays);
        var decided = spec.Status != GrantStatus.Applied;
        // Issued straight away, or decided two days after the application.
        var decidedAt = spec.Note is null ? createdAt : createdAt + Duration.FromDays(2);
        return new PreapprovalGrant
        {
            Id = id,
            ProgramId = programId,
            BeneficiaryUserId = holder,
            Label = spec.Label,
            MaxAmount = program.PerPerson ?? spec.Amount,
            Status = spec.Status,
            ApplicationNote = spec.Note,
            RequestedAmount = spec.Requested,
            DecidedByUserId = decided ? managerUserId : null,
            DecidedAt = decided ? decidedAt : null,
            CreatedAt = createdAt,
            UpdatedAt = decided ? decidedAt : createdAt,
        };
    }

    private static IEnumerable<Guid> Managers(ProgramSpec spec, IReadOnlyDictionary<string, Guid> crowd) =>
        spec.Managers.Select(DemoCast.HumanKey).Where(crowd.ContainsKey).Select(key => crowd[key]);

    private Instant DaysAgo(int days) => clock.GetCurrentInstant() - Duration.FromDays(days);

    private sealed record ProgramSpec(
        string Slug, string Name, string? Description, decimal? PerPerson, decimal? Ceiling, bool Accepts, int ClaimInDays,
        int AgeDays, IReadOnlyList<int> Managers, IReadOnlyList<GrantSpec> Grants, int Account = 0, bool Closed = false);

    /// <summary>A fixed program ignores <paramref name="Amount"/>: every grant gets the program's own.</summary>
    private sealed record GrantSpec(
        string Slug, int Human, GrantStatus Status, int AgeDays, decimal Amount = 0, string? Label = null,
        string? Note = null, decimal? Requested = null);
}
