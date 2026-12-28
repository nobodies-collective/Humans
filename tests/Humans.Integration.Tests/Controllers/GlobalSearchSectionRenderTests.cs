using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Base.Authorization;
using Humans.Camps.Contracts;
using Humans.Camps.Data;
using Humans.Camps.Domain;
using Humans.Camps.Services;
using Humans.Events.Data;
using Humans.Events.Domain;
using Humans.Events.Services;
using Humans.Integration.Tests.Infrastructure;
using Humans.Rideshare.Data;
using Humans.Rideshare.Domain;
using Humans.Rideshare.Services;
using Humans.Shifts.Contracts;
using Humans.Surveys.Contracts;
using Humans.Surveys.Data;
using Humans.Surveys.Domain;
using Humans.Tasks.Data;
using Humans.Tasks.Domain;
using Humans.Teams.Contracts;
using Humans.Teams.Data;
using Humans.Teams.Domain;
using Humans.Teams.Services;
using Humans.Workgroups.Data;
using Humans.Workgroups.Domain;
using Humans.Workgroups.Services;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;

namespace Humans.Integration.Tests.Controllers;

/// <summary>
/// The non-human <c>/Search</c> buckets render their section's own view component, invoked by the
/// <c>Type</c> its <c>ISearchContributor</c> declared with the entity's Guid only.
/// </summary>
/// <remarks>
/// <c>ViewComponentSlotContractTests</c> checks statically that each component binds from a <c>SearchHit</c>; this
/// checks the row it produced is the right one, by markers only the component writes. One instance per row must also
/// not mean one query per row.
/// </remarks>
public class GlobalSearchSectionRenderTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    [HumansFact(Timeout = 180000)]
    public async Task Buckets_Render_UseOwnViewComponent()
    {
        var token = $"Zqx{Guid.NewGuid():N}"[..12];
        var eventId = await Factory.SeedActiveEventAsync();
        var seeded = await SeedOneRowPerBucketAsync(token, 0, eventId, Factory.Services);

        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);
        var response = await Client.GetAsync($"/Search?q={token}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();

        html.Should().Contain($"{token} Team", because: "Teams' component fetched the name off the id");
        html.Should().Contain($"href=\"/Teams/{seeded.TeamSlug}\"",
            because: "Teams' component fetched the slug too — the orchestrator only passed an id");

        html.Should().Contain($"{token} Camp", because: "Camps' component resolved the public-year season name");
        html.Should().Contain($"href=\"/Camps/{seeded.CampSlug}\"", because: "Camps' component built the link");

        html.Should().Contain($"{token} Rota", because: "Shifts' component fetched the rota by id");
        html.Should().Contain($"departmentId={seeded.TeamId}", because: "Shifts' component built the department link");

        html.Should().Contain($"{token} Event", because: "Events' component fetched the event by id");
        html.Should().Contain("/Events/Browse?q=", because: "Events' component built the Browse link");

        html.Should().Contain($"{token} Task").And.Contain($"href=\"/Tasks/{seeded.TaskId}\"");
        html.Should().Contain($"{token} Workgroup").And.Contain($"href=\"/Workgroups/{seeded.TeamSlug}\"",
            because: "Workgroups' component fetched the slug off the id");
        html.Should().Contain($"{token} Survey").And.Contain($"href=\"/Survey/Admin/Results/{seeded.SurveyId}\"",
            because: "a closed survey with shared results opens on them");
        html.Should().Contain($"{token} City").And.Contain("href=\"/Rideshare?date=2027-07-03&amp;direction=Inbound\"",
            because: "Rideshare's component opens the board on the ride's day");
        html.Should().NotContain("<status-badge", because: "the rows' tag helpers are imported in their own section");
    }

    /// <summary>Each admin finds the hidden items of their own section, marked; members find none.</summary>
    [HumansFact(Timeout = 180000)]
    public async Task Search_HiddenItems_ShownToOwnSectionAdmins()
    {
        var token = $"Zqx{Guid.NewGuid():N}"[..12];
        var eventId = await Factory.SeedActiveEventAsync();
        await SeedOneRowPerBucketAsync(token, 0, eventId, Factory.Services, hidden: true);

        foreach (var (persona, camp, rota, guideEvent) in new[]
                 {
                     ("volunteer", false, false, false),
                     ("camps-admin", true, false, false),
                     ("shifts-admin", false, true, false),
                     ("events-admin", false, false, true),
                     ("admin", true, true, true),
                 })
        {
            using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            await Factory.SignInAsFullyOnboardedAsync(client, persona);
            var html = await (await client.GetAsync($"/Search?q={token}")).Content.ReadAsStringAsync();

            html.Contains($"<strong>{token} Camp</strong>", StringComparison.Ordinal).Should().Be(camp, persona);
            html.Contains($"<strong>{token} Rota</strong>", StringComparison.Ordinal).Should().Be(rota, persona);
            html.Contains($"<strong>{token} Event</strong>", StringComparison.Ordinal).Should().Be(guideEvent, persona);
            html.Contains("/Events/Moderate?tab=Pending", StringComparison.Ordinal).Should().Be(guideEvent, persona);
            Regex.Count(html, @"class=""badge [^""]*"">(Pending|Hidden)</span>", RegexOptions.None, TimeSpan.FromSeconds(5))
                .Should().Be(new[] { camp, rota, guideEvent }.Count(shown => shown), persona);
        }
    }

    /// <summary>A hidden camp or rota is found by its id, and only its section's admins learn its state.</summary>
    [HumansFact(Timeout = 180000)]
    public async Task Search_HiddenItemIdAsMember_ShowsNoBadge()
    {
        var token = $"Zqx{Guid.NewGuid():N}"[..12];
        var eventId = await Factory.SeedActiveEventAsync();
        var seeded = await SeedOneRowPerBucketAsync(token, 0, eventId, Factory.Services, hidden: true);
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Volunteer);

        foreach (var (id, name) in new[] { (seeded.CampId, "Camp"), (seeded.RotaId, "Rota") })
        {
            var html = await (await Client.GetAsync($"/Search?q={id}")).Content.ReadAsStringAsync();

            html.Should().Contain($"<strong>{token} {name}</strong>");
            html.Should().NotContain(">Pending</span>").And.NotContain(">Hidden</span>");
        }
    }

    [HumansFact(Timeout = 180000)]
    public async Task WidgetGallery_SeededSearchResults_UsesSampleRows()
    {
        var token = $"Zqx{Guid.NewGuid():N}"[..12];
        var eventId = await Factory.SeedActiveEventAsync();
        await SeedOneRowPerBucketAsync(token, 0, eventId, Factory.Services);

        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Volunteer);
        var response = await Client.GetAsync("/Development/Components");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("Sample department").And.Contain("Sample barrio")
            .And.Contain("Gate Support").And.Contain("Sample workshop");
        html.Should().NotContain(token, "the gallery must not pick a real row from any search bucket");
    }

    /// <summary>Tripling the rows in each bucket must not move the query count.</summary>
    [HumansFact(Timeout = 180000)]
    public async Task Search_TripledRows_AddsNoQuery()
    {
        var token = $"Zqx{Guid.NewGuid():N}"[..12];
        var eventId = await Factory.SeedActiveEventAsync();
        await SeedOneRowPerBucketAsync(token, 0, eventId, Factory.Services);

        var counter = new DbCommandCounter();
        // Replace the factory outright: Program.cs's UseSerilog swaps ILoggerFactory and drops added providers. Scoped to
        // this host, so a parallel test can't bleed into the count.
        await using var counted = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<ILoggerFactory>(new LoggerFactory([counter]))));
        var client = counted.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        // Dev login against this host directly: the factory helper resolves the id through the other host's caches,
        // which never saw it.
        await client.GetAsync($"/dev/login/{DevPersona.Admin.Slug}");

        // A counter that never moves would make the comparison below pass vacuously.
        await client.GetAsync($"/Search?q={token}");
        counter.Count.Should().BeGreaterThan(0, because: "the cold pass has to reach the database");

        var oneRowPerBucket = await MeasureSearchAsync(counter, client, token);

        await SeedOneRowPerBucketAsync(token, 1, eventId, counted.Services);
        await SeedOneRowPerBucketAsync(token, 2, eventId, counted.Services);
        var threeRowsPerBucket = await MeasureSearchAsync(counter, client, token);

        threeRowsPerBucket.Should().Be(oneRowPerBucket,
            because: "every row is served from its section's cache, so row count must not reach the database");
    }

    private static async Task<int> MeasureSearchAsync(
        DbCommandCounter counter, HttpClient client, string token)
    {
        // Warm first: the per-rota view cache fills a row at a time, so the cold pass isn't the steady state.
        await client.GetAsync($"/Search?q={token}", CancellationToken.None);
        counter.Reset();
        var response = await client.GetAsync($"/Search?q={token}", CancellationToken.None);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return counter.Count;
    }

    /// <summary>Counts executed commands across every section's context, off EF's log.</summary>
    private sealed class DbCommandCounter : ILoggerProvider, ILogger
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public void Reset() => Interlocked.Exchange(ref _count, 0);

        public ILogger CreateLogger(string categoryName) =>
            string.Equals(categoryName, DbLoggerCategory.Database.Command.Name, StringComparison.Ordinal)
                ? this
                : NullLogger.Instance;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (eventId.Id == RelationalEventId.CommandExecuted.Id)
                Interlocked.Increment(ref _count);
        }

        public void Dispose() { }
    }

    private sealed record SeededRows(
        string TeamSlug, Guid TeamId, string CampSlug, Guid CampId, Guid RotaId, Guid TaskId, Guid SurveyId);

    /// <summary>
    /// <paramref name="index"/> distinguishes repeat seedings under one token; row 0 keeps the bare names the bind test
    /// asserts on. <paramref name="hidden"/> seeds the camp, rota and event as members don't see them.
    /// </summary>
    private static async Task<SeededRows> SeedOneRowPerBucketAsync(
        string token, int index, Guid eventId, IServiceProvider rootServices, bool hidden = false)
    {
        var suffix = index == 0 ? string.Empty : $" {index}";
        var slugSuffix = index == 0 ? string.Empty : $"-{index}";
        await using var scope = rootServices.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        // Shifts audits its plan writes, and an audit needs a caller; seeding runs off-request like the demo job.
        using var caller = sp.GetRequiredService<ISystemCallerScope>().Enter(nameof(GlobalSearchSectionRenderTests));
        var now = SystemClock.Instance.GetCurrentInstant();

        var teamsDb = sp.GetRequiredService<TeamsDbContext>();
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = $"{token} Team{suffix}",
            Slug = $"{token.ToLowerInvariant()}{slugSuffix}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        teamsDb.Teams.Add(team);
        await teamsDb.SaveChangesAsync(CancellationToken.None);

        var campsDb = sp.GetRequiredService<CampsDbContext>();
        var camp = new Camp
        {
            Id = Guid.NewGuid(),
            Slug = $"{token.ToLowerInvariant()}-camp{slugSuffix}",
            ContactEmail = "search@example.org",
            ContactPhone = string.Empty,
            CreatedAt = now,
            UpdatedAt = now,
        };
        campsDb.Set<Camp>().Add(camp);
        campsDb.Set<CampSeason>().Add(new CampSeason
        {
            Id = Guid.NewGuid(),
            CampId = camp.Id,
            EventSettingsId = eventId,
            Name = $"{token} Camp{suffix}",
            Status = hidden ? CampSeasonStatus.Pending : CampSeasonStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await campsDb.SaveChangesAsync(CancellationToken.None);

        // Through Shifts' own verbs: a rota hangs off the section's knobs row for the event, and a rota with no shifts
        // is invisible to every rota-listing read, so the gallery card would be untestable.
        sp.GetRequiredService<CachingTeamService>().InvalidateActiveTeamsCache();
        var shiftSeeding = sp.GetRequiredService<IShiftSeeding>();
        await shiftSeeding.SetShiftBrowsingOpenAsync(eventId, isOpen: true);
        var rotaId = await shiftSeeding.CreateRotaAsync(new CreateRotaInput(
            team.Id, eventId, $"{token} Rota{suffix}", ShiftPriority.Normal, SignupPolicy.Public, RotaPeriod.Event,
            IsVisibleToVolunteers: !hidden));
        var shift = await shiftSeeding.CreateShiftAsync(new CreateShiftInput(
            rotaId, team.Id, Description: null, DayOffset: 0, new LocalTime(10, 0), DurationHours: 4,
            MinVolunteers: 1, MaxVolunteers: 4, AdminOnly: false, IsAllDay: false));
        shift.Succeeded.Should().BeTrue(shift.Message);

        await using var eventsDb = await sp
            .GetRequiredService<IDbContextFactory<EventGuideDbContext>>()
            .CreateDbContextAsync(CancellationToken.None);
        var category = new EventCategory
        {
            Id = Guid.NewGuid(),
            Name = $"{token} Category{suffix}",
            Slug = $"{token.ToLowerInvariant()}-category{slugSuffix}",
            DisplayOrder = 99,
            IsActive = true,
        };
        eventsDb.Set<EventCategory>().Add(category);
        eventsDb.Set<Event>().Add(new Event
        {
            Id = Guid.NewGuid(),
            CampId = camp.Id,
            SubmitterUserId = Guid.NewGuid(),
            CategoryId = category.Id,
            Title = $"{token} Event{suffix}",
            Description = "Seeded for the global-search render test.",
            StartAt = now,
            DurationMinutes = 60,
            Status = hidden ? EventStatus.Pending : EventStatus.Approved,
            SubmittedAt = now,
            LastUpdatedAt = now,
        });
        await eventsDb.SaveChangesAsync(CancellationToken.None);

        // Teams, Camps and Events serve search from Singleton snapshots warmed at startup. Events has no reload hook,
        // so a category save, its stale-projection signal, drives the reload.
        sp.GetRequiredService<CachingTeamService>().InvalidateActiveTeamsCache();
        sp.GetRequiredService<CachingCampService>().Clear();
        await sp.GetRequiredService<IEventManagement>().UpdateCategoryAsync(category, CancellationToken.None);

        var (taskId, surveyId) = await SeedMemberRowsAsync(sp, token, suffix, team, eventId, now);
        return new SeededRows(team.Slug, team.Id, camp.Slug, camp.Id, rotaId, taskId, surveyId);
    }

    /// <summary>A task, a workgroup, a closed survey that shares its results, and a ride with room.</summary>
    private static async Task<(Guid TaskId, Guid SurveyId)> SeedMemberRowsAsync(
        IServiceProvider sp, string token, string suffix, Team team, Guid eventId, Instant now)
    {
        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            OwnerKind = TeamOwner.Kind,
            OwnerId = team.Id,
            Title = $"{token} Task{suffix}",
            CreatedAt = now,
            UpdatedAt = now,
        };
        await SaveAsync<TasksDbContext>(sp, task);

        await SaveAsync<WorkgroupsDbContext>(sp, new Workgroup
        {
            Id = Guid.NewGuid(),
            Name = $"{token} Workgroup{suffix}",
            Slug = team.Slug,
            Purpose = "Seeded for the global-search render test.",
            Deliverable = "Report",
            Status = WorkgroupStatus.Active,
            AppliedAt = now,
            RegisteredAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        sp.GetRequiredService<CachingWorkgroupService>().Clear();

        var survey = new Survey
        {
            Id = Guid.NewGuid(),
            Title = new LocalizedText(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = $"{token} Survey{suffix}" }),
            Status = SurveyStatus.Closed,
            ShareResults = true,
            CreatedByUserId = Guid.NewGuid(),
            CreatedAt = now,
            UpdatedAt = now,
        };
        await SaveAsync<SurveysDbContext>(sp, survey);

        var day = new LocalDate(2027, 7, 3);
        if (suffix.Length == 0)
        {
            await SaveAsync<RideshareDbContext>(sp, new RideshareSettings
            {
                Id = Guid.NewGuid(),
                EventSettingsId = eventId,
                DestinationLabel = "Elsewhere",
                InboundWindowStart = day,
                InboundWindowEnd = day,
                OutboundWindowStart = day.PlusDays(9),
                OutboundWindowEnd = day.PlusDays(9),
                UpdatedAt = now,
            });
        }

        await SaveAsync<RideshareDbContext>(sp, new RideshareTrip
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            EventSettingsId = eventId,
            Direction = RideshareDirection.Inbound,
            MemberPlaceLabel = $"{token} City{suffix}",
            DepartureDate = day,
            ExpectedDurationDays = 1,
            SeatsOffered = 3,
            Status = TripStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        });
        sp.GetRequiredService<CachingRideshareService>().EventSettingsChanged(eventId);

        return (task.Id, survey.Id);
    }

    private static async Task SaveAsync<TContext>(IServiceProvider sp, object entity) where TContext : DbContext
    {
        await using var db = await sp.GetRequiredService<IDbContextFactory<TContext>>().CreateDbContextAsync(CancellationToken.None);
        db.Add(entity);
        await db.SaveChangesAsync(CancellationToken.None);
    }
}
