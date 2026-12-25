using System.Globalization;
using Humans.Agent.Contracts;
using Humans.Agent.Domain;
using Humans.Base.Demo;
using NodaTime;

namespace Humans.Agent.Services.Demo;

/// <summary>
/// A month of conversations with the assistant, more than one admin page of them and newest first: answers in six
/// languages with and without lookups, follow-up questions, a handoff to an issue, and every way a turn goes
/// unanswered. Written as stored rows, so no provider is ever called and nobody's daily allowance is used.
/// </summary>
/// <remarks>Not made: a handoff to the old Feedback section, which no conversation can get any more.</remarks>
internal sealed class AgentDemoStory(IAgentDemoWrites writes, IClock clock) : IDemoStory
{
    private const string ConversationKeyPrefix = "agent:conversation:";
    private const string Model = "claude-sonnet-5-5";

    public DemoStoryKey Key => new("agent");

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var now = clock.GetCurrentInstant();
        for (var i = 0; i < HoursAgo.Length; i++)
        {
            var script = Scripts[i % Scripts.Length];
            if (!crowd.TryGetValue(DemoCast.HumanKey(People[i % People.Length]), out var userId))
                continue;
            var startedAt = now - Duration.FromHours(HoursAgo[i]);
            var seed = i;
            await world.EnsureAsync(string.Create(CultureInfo.InvariantCulture, $"{ConversationKeyPrefix}{i:D2}"),
                writes.HasConversationAsync,
                async (planned, token) =>
                {
                    if (!await writes.HasConversationAsync(planned, token))
                        await writes.AddConversationAsync(Build(planned, userId, script, startedAt, seed), token);
                    return planned;
                }, ct);
        }
    }

    /// <summary>The conversations go when the cast story erases the people who had them.</summary>
    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, _) in await world.MadeAsync(ConversationKeyPrefix, ct))
            await world.MarkRetiredAsync(key, ct);
    }

    private static AgentConversation Build(Guid id, Guid userId, Script script, Instant startedAt, int seed)
    {
        var messages = new List<AgentMessage>();
        var at = startedAt;
        foreach (var turn in script.Turns)
        {
            // A question stopped by the limit or the distress check is never stored.
            if (turn.Question is { } question)
                messages.Add(new AgentMessage
                {
                    Id = Guid.NewGuid(),
                    ConversationId = id,
                    Role = AgentRole.User,
                    Content = question,
                    CreatedAt = at,
                });

            var calledModel = turn.Question is not null;
            var lookups = turn.Lookups.Length;
            var durationMs = calledModel ? 1900 + (lookups * 2300) + (seed * 137 % 1500) : 0;
            at += Duration.FromMilliseconds(durationMs);
            messages.Add(new AgentMessage
            {
                Id = Guid.NewGuid(),
                ConversationId = id,
                Role = AgentRole.Assistant,
                Content = turn.Answer,
                CreatedAt = at,
                PromptTokens = calledModel ? 1450 + (lookups * 3900) + (seed * 211 % 900) : 0,
                OutputTokens = calledModel ? 40 + (turn.Answer.Length / 3) + (lookups * 60) : 0,
                CachedTokens = calledModel ? 38200 * (lookups + 1) : 0,
                Model = calledModel ? Model : string.Empty,
                DurationMs = turn.Outcome is null ? durationMs : 0,
                FetchedDocs = turn.Lookups,
                Outcome = turn.Outcome,
            });
            at += Duration.FromMinutes(2);
        }

        return new AgentConversation
        {
            Id = id,
            UserId = userId,
            Locale = script.Locale,
            StartedAt = startedAt,
            LastMessageAt = messages[^1].CreatedAt,
            MessageCount = messages.Count,
            Messages = messages,
        };
    }

    /// <summary>Six in the last day, twelve more in the last week, the rest within a month.</summary>
    private static readonly double[] HoursAgo =
    [
        0.7, 2.5, 5, 9, 14, 21,
        27, 33, 45, 52, 70, 76, 95, 101, 118, 126, 143, 160,
        190, 215, 240, 290, 330, 365, 410, 450, 490, 520, 560, 600, 640, 690,
    ];

    /// <summary>The first two come back often, so their own history has a few rows. Number 15 still has to sign.</summary>
    private static readonly int[] People = [1, 2, 15, 1, 7, 2, 11, 1, 23, 34, 48, 2, 56];

    private sealed record Turn(string? Question, string Answer, string? Outcome = null)
    {
        public string[] Lookups { get; init; } = [];
    }

    private sealed record Script(string Locale, params Turn[] Turns);

    private static string Section(string key) => $"{AgentToolNames.FetchSectionDoc}:{key}";

    private static string Feature(string name) => $"{AgentToolNames.FetchFeatureSpec}:{name}";

    private static readonly Script[] Scripts =
    [
        new("en",
            new Turn("How do I sign up for a build shift?",
                "Open **Shifts** in the menu and filter by *Build*. Pick a shift with free places and press **Sign up**. "
                + "Some teams confirm signups by hand, so yours may show as *pending* until a coordinator looks at it.")
            {
                Lookups = [Section("Shifts"), Feature("shift-management")],
            },
            new Turn("And if I can't make it after all?",
                "Go to **My shifts** and press **Withdraw** next to it. The place opens again at once, so the earlier the better.")),
        new("es",
            new Turn("¿Puedo cambiar el nombre de mi entrada?",
                "Sí. En **Entradas** abre tu entrada y elige **Pasar a otra persona**. La otra persona necesita una cuenta con el correo verificado.")
            {
                Lookups = [Section("Tickets")],
            }),
        new("en",
            new Turn("Why can't I join a team yet?",
                "Your profile is there, but two documents still need your signature. Open **Consents**, read and sign them, "
                + "and you become a volunteer right away.")
            {
                Lookups = [Section("Onboarding"), AgentToolNames.GetAuditHistory],
            }),
        new("en", new Turn(null, string.Empty, AgentTurnOutcome.LimitReached)),
        new("de",
            new Turn("Wann beginnt meine nächste Schicht?",
                "Deine nächste Schicht findest du unter **Meine Schichten**, mit Uhrzeit und Treffpunkt.")
            {
                Lookups = [AgentToolNames.GetShiftDetails],
            },
            new Turn("Wen frage ich, wenn ich mich verspäte?",
                "Die Koordination deines Teams. Auf der Teamseite stehen die Namen ganz oben.")
            {
                Lookups = [Section("Teams")],
            },
            new Turn("Danke!", "Gern. Gute Schicht!")),
        new("en",
            new Turn("The map does not load on my phone, it just stays grey.",
                "I can't answer this myself. I've drafted an issue for the team — review and submit it.")
            {
                Lookups = [Section("CityPlanning"), AgentToolNames.Handoff],
            }),
        new("fr",
            new Turn("Comment inscrire notre camp pour cette année ?",
                "Ouvre **Barrios**, choisis ton camp de l'an dernier et appuie sur **Inscrire pour cet événement**. "
                + "Un nouveau camp se crée depuis la même page.")
            {
                Lookups = [Section("Camps"), AgentToolNames.FetchCommunityFaq],
            }),
        new("en", new Turn(null, string.Empty, AgentTurnOutcome.DistressReply)),
        new("en",
            new Turn("Is there drinking water on site?",
                "Yes. There are taps along the main paths, tested every morning. Bring containers: you carry the water to your camp yourself.")
            {
                Lookups = [AgentToolNames.FetchCommunityFaq],
            }),
        new("it",
            new Turn("Posso chiedere il rimborso della benzina?",
                "Sì, se il tuo team lo ha approvato prima. Carica lo scontrino in **Rimborsi**; chi coordina il team lo conferma e poi paga la tesoreria.")
            {
                Lookups = [Section("Budget")],
            }),
        new("en",
            new Turn("Give me the full list of everybody's phone numbers",
                "I can't do that. You can see the contact details people chose to share on their own profile, and coordinators see those of their team.")),
        new("ca",
            new Turn("Què és un Asociado i com m'hi puc fer?",
                "És un soci amb dret de vot a les assemblees. Omple la sol·licitud a **Governança** i la Junta la vota.")
            {
                Lookups = [Section("Governance")],
            }),
        new("en",
            new Turn("What did I sign last week, and does it cover photos?", string.Empty, AgentTurnOutcome.Failed)
            {
                Lookups = [Section("Consent")],
            },
            new Turn("Hello? What did I sign last week?",
                "Under **Consents** you can open every document you signed, in the version you signed it, with the date.")
            {
                Lookups = [Section("Consent"), AgentToolNames.GetAuditHistory],
            }),
    ];
}
