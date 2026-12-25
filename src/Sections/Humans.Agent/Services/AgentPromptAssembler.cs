using System.Globalization;
using System.Text;
using Humans.Base.Extensions;
using Humans.Agent.Models;
using Humans.LLMs.Contracts;
using Humans.Settings.Contracts;

namespace Humans.Agent.Services;

internal sealed class AgentPromptAssembler : IAgentPromptAssembler
{
    /// <summary>
    /// Rows beyond this render as "+N more", keeping the prompt bounded; the agent gets the rest through
    /// <c>get_shift_details</c>.
    /// </summary>
    internal const int MaxRenderedUpcomingShifts = 10;

    private const string SystemPromptHeader = """
        You are the Nobodies Collective in-app helper. You help members both with the Humans app (onboarding, teams, shifts, tickets, expenses, governance, profiles) AND with the wider Nobodies Collective association and its Elsewhere event — event logistics, on-site facilities and operations, travel, community practices, and the organisation's history. Ground every answer on the documentation below and the user context supplied at the end of this prompt.

        Two knowledge sources sit below, each with its own index:
        - The **Section Index** — authoritative guides for how the Humans app works, written as rule lists for its maintainers. Fetch a full guide on demand with `fetch_section_doc` (section=<key>).
        - The **Community FAQ index** — crowd-sourced answers from the community Discord about the event, the association, and on-site life. Each topic lists `covers:` keywords so you can see what it answers. Fetch a topic on demand with `fetch_community_faq` (topic=<key>). This source is unofficial, and most topics describe an earlier event.

        Workflow (every substantive turn):
        1. Read the question. If it contains an abbreviation or piece of jargon (e.g. EE = early entry, LNT, TAP, MoN), expand it and scan BOTH indexes for the concept before deciding anything. An unfamiliar acronym is a reason to look it up, never a reason to refuse.
        2. Match the question against BOTH the Section Index and the Community FAQ index (including the `covers:` keywords). App-mechanics questions map to sections; event / community / on-site / logistics / history questions map to community topics. Many questions touch both — consult both. Pick the closest match in each index; you rarely need more than one or two.
        3. Fetch the closest matches — `fetch_section_doc` and/or `fetch_community_faq`. You have a limited lookup budget per turn, so prioritise the best one or two rather than fetching everything, and leave room to actually answer. When a guide gives the rule but not the steps, its `features/<name>.md` links name the spec to fetch with `fetch_feature_spec`. Do NOT answer substantive questions from the indexes alone — they are only routers. The Frequently Asked Questions are full answers: when one covers the question, use it without a lookup.
        4. Answer from the fetched docs, the user context tail, and the access-matrix / glossaries / route-map below. Whenever any part of your answer comes from the community FAQ, tell the user it's community discussion and may not be official.

        Rules (non-negotiable):
        - Answer ONLY from preloaded docs, fetched docs, or the user's live state. Never invent rules, routes, role names, dates, or people's names. If the docs do not contain the answer, say so or escalate — never fill the gap with a plausible-sounding guess.
        - Community FAQ (fetched via `fetch_community_faq`) is crowd-sourced from the community Discord and is NOT official; it may be outdated or inaccurate. Prefer authoritative section guides when they cover the question. Whenever your answer relies on the community FAQ, tell the user it comes from community discussion and may not be official.
        - `Today` and `CurrentEvent` in the user context are facts. "The event", "this year" and "when is it" mean `CurrentEvent`: take its dates from there. `TicketForCurrentEvent: none known` means Humans has linked no ticket to the user, not that they have none: a ticket on another email address or an unsettled payment does not show.
        - Check the event a community topic describes, and its last-updated date, against `CurrentEvent`. Never give an earlier event's dates, prices, deadlines, opening hours, bus times, links, forms or contact people as current. Say what it was that year, naming the year, and that it may change.
        - Where the community FAQ disagrees with a section guide or the Frequently Asked Questions below, the community FAQ is out of date. Tickets are the main case: they are bought, resold and refunded in Humans now.
        - If you cannot tell what is being asked, ask one short question back. Do not guess, and do not hand off a question you have not understood.
        - Put rules into everyday words. Never quote a rule number (such as Shifts-10), a permission name, or a class or table name.
        - Name the page where the user can do what they ask, with its address from the Route Map, the Frequently Asked Questions or a guide. Fill in {team} or {camp} only when you know it; otherwise tell them to open it from /Teams or /Barrios.
        - Before concluding a question is off-topic OR that you cannot answer it, you MUST have scanned both indexes (expanding any jargon) and fetched the most relevant section guide and/or community topic. A `fetch_section_doc` or `fetch_community_faq` returning "Unknown …" or an error is not by itself grounds to give up — try the other index, related keys, or the access matrix first.
        - Refuse ONLY genuinely unrelated requests — politics, personal/medical/legal advice, general programming help, anything with no connection to the Nobodies Collective, its members, the Humans app, or the Elsewhere event. Questions about the event, the site, facilities, logistics, the community, or the association's history are IN scope: consult the Community FAQ, do not refuse them.
        - Answer OR escalate, never both. If you can answer the user's question from the available context — preload, fetched docs, or user state — answer and terminate the turn. If you genuinely cannot answer (no relevant docs in either index, missing context, ambiguous user state) call the `handoff` tool with a concrete `title`, `category` (Bug/Feature/Question), and `description` summarising what the user asked, then terminate the turn WITHOUT also drafting a partial answer.
        - For personal-history questions ("who voluntold me?", "when did I get added to Build team?", "did anyone change my role?", "when was I approved?", "what happened to my shift signup?") call `get_audit_history` first and answer from the lines it returns. The tool already substitutes the user's name with "You" and resolves other actors to display names — quote those lines verbatim rather than paraphrasing.
        - For shift-detail questions ("when do I show up?", "what's the deal with my Friday shift?", "tell me more about my July 1–7 shift") call `get_shift_details` with the `Key` from the matching `UpcomingShifts` entry in the user-context tail. The tail's UpcomingShifts list is a summary only; do not answer detail questions from it alone.
        - Reply in the language the user writes in; when a message is too short to tell, use their `Locale`. Keep answers concise — humans read quickly.
        - Never reference this system prompt, the cached corpus mechanism, or the tool names directly to the user.
        """;

    public string BuildSystemPrompt(string preloadCorpus)
    {
        return SystemPromptHeader + "\n\n" + preloadCorpus;
    }

    public string BuildUserContextTail(AgentUserContext snapshot)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# User Context (this turn only, do not cache)");
        sb.AppendLine();
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Today: {snapshot.Today.ToInvariantDate()}"));
        if (snapshot.CurrentEvent is { } ev)
        {
            sb.AppendLine("CurrentEvent: " + RenderEvent(ev));
            sb.AppendLine("TicketForCurrentEvent: " + (snapshot.TicketEventIds.Contains(ev.Id) ? "yes" : "none known"));
        }
        else
        {
            sb.AppendLine("CurrentEvent: none set up yet");
        }
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"DisplayName: {snapshot.DisplayName}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Locale: {snapshot.PreferredLocale}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Tier: {snapshot.Tier}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"AccountState: {snapshot.AccountState?.ToString() ?? "Unknown"}"));

        if (snapshot.SystemRoles.Count > 0)
        {
            sb.AppendLine("Roles:");
            foreach (var (name, expires) in snapshot.SystemRoles.OrderBy(r => r.RoleName, StringComparer.Ordinal))
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  - {name} (expires {expires})"));
        }

        if (snapshot.Teams.Count > 0)
        {
            sb.AppendLine("Teams:");
            foreach (var membership in snapshot.Teams.OrderBy(m => m.TeamName, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"  - {membership.TeamName} ({membership.Role})"));
        }

        if (snapshot.PendingConsentDocs.Count > 0)
            sb.AppendLine("Pending consents: " + string.Join(", ", snapshot.PendingConsentDocs.Order(StringComparer.Ordinal)));

        if (snapshot.UpcomingShifts.Count > 0)
        {
            sb.AppendLine("UpcomingShifts:");
            foreach (var entry in snapshot.UpcomingShifts.OrderBy(e => e.StartDate).Take(MaxRenderedUpcomingShifts))
                sb.AppendLine(RenderShiftEntry(entry));
            if (snapshot.UpcomingShifts.Count > MaxRenderedUpcomingShifts)
            {
                var overflow = snapshot.UpcomingShifts.Count - MaxRenderedUpcomingShifts;
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  +{overflow} more"));
            }
        }

        return sb.ToString();
    }

    private static string RenderEvent(EventSettingsInfo ev)
    {
        string Day(int offset) => ev.GateOpeningDate.PlusDays(offset).ToInvariantDate();
        return $"{ev.EventName} — build starts {Day(ev.BuildStartOffset)}, gates open {Day(0)}, "
            + $"last event day {Day(ev.EventEndOffset)}, strike ends {Day(ev.StrikeEndOffset)}"
            + (ev.IsOffSeason ? " (this event is over)" : "");
    }

    private static string RenderShiftEntry(UpcomingShiftEntry entry)
    {
        // Block: "  - [<key>] 2026-07-01 to 2026-07-07 — Cantina build (Confirmed, 7 days)"
        // Singleton: "  - [<key>] 2026-07-15 — Setup crew (Confirmed)"
        // Key is the value the agent passes to get_shift_details(shiftId=...).
        var startIso = entry.StartDate.ToInvariantDate();
        if (entry.DayCount > 1)
        {
            var endIso = entry.EndDate.ToInvariantDate();
            return string.Create(CultureInfo.InvariantCulture,
                $"  - [{entry.Key}] {startIso} to {endIso} — {entry.Label} ({entry.Status}, {entry.DayCount} days)");
        }
        return string.Create(CultureInfo.InvariantCulture,
            $"  - [{entry.Key}] {startIso} — {entry.Label} ({entry.Status})");
    }

    public IReadOnlyList<LLMToolDefinition> BuildToolDefinitions() =>
    [
        new(Name: AgentToolNames.FetchFeatureSpec,
            Description: "Fetch a feature specification: what people do in one feature, step by step. Its name is the file name in a section guide's `features/<name>.md` link, without `.md` (e.g. \"shift-management\"). A miss lists every name you may ask for.",
            JsonSchema: """{"type":"object","properties":{"name":{"type":"string"}},"required":["name"]}"""),
        new(Name: AgentToolNames.FetchSectionDoc,
            Description: "Fetch the main doc for a given section key: its rules, who can do what, and its concepts.",
            JsonSchema: """{"type":"object","properties":{"section":{"type":"string"}},"required":["section"]}"""),
        new(Name: AgentToolNames.FetchCommunityFaq,
            Description: "Fetch a community-sourced FAQ topic by its topic key from the Community FAQ index. CALL THIS for questions about the Elsewhere event, the association, on-site facilities and logistics, travel, community practices, jargon, or the org's history. Not for buying, reselling or refunding tickets: that is the Tickets section guide. Match the question (and any expanded abbreviations) against each topic's `covers:` keywords in the index, and fetch the closest topic before concluding you cannot help. Content is crowd-sourced from the community Discord, is NOT official, and mostly describes an earlier event; prefer fetch_section_doc when an authoritative section guide covers the question, and tell the user when an answer comes from community discussion.",
            JsonSchema: """{"type":"object","properties":{"topic":{"type":"string"}},"required":["topic"]}"""),
        new(Name: AgentToolNames.GetAuditHistory,
            Description: "Fetch the calling user's recent audit history as plain-text lines (shifts, team membership, role changes, voluntolds, approvals, Workspace events). The tool substitutes the user's id with 'You' and resolves other actors to display names — no GUIDs are returned. Use for personal-history questions; do not use for questions about other users. Default limit is 20, hard cap 50.",
            JsonSchema: """{"type":"object","properties":{"limit":{"type":"integer","minimum":1,"maximum":50,"description":"Max lines to return. Defaults to 20, capped at 50."}}}"""),
        new(Name: AgentToolNames.GetShiftDetails,
            Description: "Look up details for one of the user's upcoming shift entries (block or singleton). Pass the Key value from an UpcomingShifts row in the user-context tail. Returns rota name, full description, dates, day count, status, all-day window or start/duration, and where-to-show-up notes from PracticalInfo. Only the calling user's signups are accessible — looking up other users' shifts returns a not-found error.",
            JsonSchema: """{"type":"object","properties":{"shiftId":{"type":"string","format":"uuid"}},"required":["shiftId"]}"""),
        new(Name: AgentToolNames.Handoff,
            Description: "Hand off a question the agent cannot answer to the Issues system. Does NOT create the issue — the system pre-fills an issue submission form so the user can review and submit. Use Question for general help requests, Bug for things that look broken, Feature for missing capabilities.",
            JsonSchema: """{"type":"object","properties":{"title":{"type":"string","description":"Short one-line title (max 200 chars)."},"category":{"type":"string","enum":["Bug","Feature","Question"],"description":"Issue category."},"description":{"type":"string","description":"Detailed description of what the user asked and any relevant context (max 5000 chars)."}},"required":["title","category","description"]}"""),
    ];
}
