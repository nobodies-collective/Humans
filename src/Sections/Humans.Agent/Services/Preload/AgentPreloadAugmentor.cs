using System.Text;
using Humans.Agent.Contracts;
using Humans.Base.Interfaces;
using Humans.Base.Models;

namespace Humans.Agent.Services.Preload;

internal sealed class AgentPreloadAugmentor(
    IEnumerable<ISectionAccessMatrix> accessMatrices,
    IEnumerable<ISectionHelp> helpContributions) : IAgentPreloadAugmentor
{
    public string BuildAccessMatrixMarkdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Access Matrix");
        sb.AppendLine();
        sb.AppendLine("Per section: the roles that can use each feature; \"(limited)\" marks partial/restricted access. Roles not listed for a feature do not have access.");
        // Each section contributes its own pages' rows; the flat order is theirs to declare,
        // not DI's — see AccessMatrixData.Order.
        foreach (var section in accessMatrices.SelectMany(c => c.AccessMatrices).OrderBy(m => m.Order))
        {
            sb.AppendLine();
            sb.AppendLine(FormattableString.Invariant($"## {section.SectionName}"));
            var rolesByFeature = section.Features
                .Select(f => (f.Name, Roles: f.RoleAccess
                    .Where(kv => kv.Value != AccessLevel.Denied)
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => kv.Value == AccessLevel.Limited ? kv.Key + " (limited)" : kv.Key)
                    .ToList()))
                .Where(f => f.Roles.Count > 0);
            foreach (var group in rolesByFeature.GroupBy(f => string.Join(", ", f.Roles), StringComparer.Ordinal))
            {
                sb.AppendLine(FormattableString.Invariant(
                    $"- **{group.Key}** — {string.Join("; ", group.Select(f => f.Name))}"));
            }
        }
        return sb.ToString();
    }

    public string BuildGlossariesMarkdown()
    {
        // Glossary keys name help-widget pages, but the model uses a heading as a fetch_section_doc argument, so
        // each block goes under the section key the tool accepts. Pages sharing a key keep their own tables: several
        // define the same term differently, so folding them would duplicate or drop a definition.
        var glossaries = helpContributions
            .SelectMany(c => c.HelpEntries)
            .OrderBy(e => e.Order)
            .Where(e => e.Glossary is not null)
            .Select(g => (Section: AgentSectionKeys.TryResolve(g.Key, out var key) ? key : g.Key,
                Page: PageTitle(g.Glossary!, g.Key),
                Rows: g.Glossary!.Split('\n').Select(l => l.TrimEnd())
                    .Where(l => l.StartsWith("| **", StringComparison.Ordinal)).ToList()))
            .GroupBy(g => g.Section, StringComparer.Ordinal)
            .ToList();

        // A term row that appears verbatim on more than one page is shared: emitted once up
        // front and omitted from the per-page tables.
        var sharedRows = glossaries
            .SelectMany(g => g.SelectMany(p => p.Rows))
            .GroupBy(l => l, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);

        var sb = new StringBuilder();
        sb.AppendLine("# Section Glossaries");
        sb.AppendLine();
        sb.AppendLine("Each \"## <key> Glossary\" heading below is a section key you can pass to `fetch_section_doc`.");
        sb.AppendLine();
        sb.AppendLine("## Shared Terms");
        sb.AppendLine();
        sb.AppendLine("Terms used with the same meaning across sections — defined once here, omitted from the per-section tables.");
        sb.AppendLine();
        AppendTermTable(sb, glossaries.SelectMany(g => g.SelectMany(p => p.Rows))
            .Where(sharedRows.Contains).Distinct(StringComparer.Ordinal));

        foreach (var section in glossaries)
        {
            var pages = section
                .Select(p => (p.Page, Rows: p.Rows.Where(r => !sharedRows.Contains(r)).ToList()))
                .Where(p => p.Rows.Count > 0)
                .ToList();
            if (pages.Count == 0)
            {
                continue;
            }

            sb.AppendLine();
            sb.AppendLine(FormattableString.Invariant($"## {section.Key} Glossary"));
            foreach (var (page, rows) in pages)
            {
                sb.AppendLine();
                // Only worth naming the page when the key covers more than one — otherwise the
                // heading already says it.
                if (pages.Count > 1)
                {
                    sb.AppendLine(FormattableString.Invariant($"*{page}:*"));
                    sb.AppendLine();
                }
                AppendTermTable(sb, rows);
            }
        }
        return sb.ToString();
    }

    public string BuildRouteMapMarkdown() =>
        """
        # Route Map

        Common user-facing routes:
        - /Profile/Me — your profile; /Profile/Me/Edit changes it
        - /Profile/Me/Emails — manage linked emails
        - /Profile/Me/Medical — your medical conditions, and who read them; /Cantina/Dietary — what you eat
        - /Consent — the documents you must sign, and those you signed
        - /Consent/MyData — delete account / download data (GDPR)
        - /Tickets/Buy — tickets on sale, at your price; /Tickets/Buy/Mine — your tickets with QR codes, resale and companion tickets
        - /Shifts — browse shifts and sign up; /Shifts/Mine — your own shifts and availability
        - /Teams — every team; /Teams/My — your teams and requests
        - /Barrios — every camp; /Barrios/Register registers one; /FreeCamping — camping without a camp
        - /CityPlanning — the site map
        - /Events/Browse — the event programme; /Events/Submit sends in an event; /Events/MySubmissions and /Events/Schedule are your own (only while the event guide is switched on)
        - /Calendar — team dates, and the feed for your own calendar app
        - /Governance — Asociados, Colaboradores, Board, assemblies and statutes; /Governance/Applications/Create applies for a tier; /Governance/Votes lists the votes
        - /Store — supplies ordered for a camp or department, and paying for them
        - /Budget/Summary — the association's budget
        - /Search — find people, teams, camps, shifts and events
        - /Legal — the statutes and the terms of this assistant; nothing is signed there

        For people who run something:
        - /Teams/{team}/Members — members and requests to join; /Teams/{team}/EditPage — the team's page
        - /Teams/{team}/Shifts — rotas, signups to approve, putting someone on a shift; /Teams/{team}/Shifts/Email — write to a rota's volunteers
        - /Roles/Team/{team} — the team's roles; /Google/Teams/{team}/Resources — its files and groups
        - /Barrios/{camp}/Edit — a camp's details; /Barrios/{camp}/Edit/Members — its members and roles; /Camp/{camp}/Containers — its containers

        Help:
        - /Issues — report a bug, request a feature, or ask a question
        - /Agent/Conversations — conversational helper (this tool's own history page)

        Pages the main menu does not show, or that members ask for by another name:
        - /Expenses — your expense reports; /Expenses/New files one
        - /Preapprovals — money promised to you, and programs you can apply to; it opens only when there is something for you
        - /Rideshare — lifts offered and wanted; /Rideshare/Offer, /Rideshare/Request, and /Rideshare/Mine for your own
        - /Roles — team roles, who holds them and which are open
        - /Tasks/Open — tasks that still need people; /Tasks lists them all
        - /Workgroups — every workgroup; /Workgroups/Apply starts one
        - /Survey/Admin — make a survey, and the surveys you may see
        - /Notifications — your alerts, the work waiting for you, and read alerts under History
        - /Email/CommunicationPreferences — which emails and alerts you get; /Email/Outbox shows the emails Humans sent you
        - Your grants and your early entry date are on your own profile
        """;

    public string BuildFaqMarkdown() =>
        "# Frequently Asked Questions" + Environment.NewLine + Environment.NewLine +
        "Distilled from real user questions. Prefer these answers; they are verified against the live app." +
        Environment.NewLine + Environment.NewLine + SectionHelpContent.Faq;

    /// <summary>Read off the "## &lt;title&gt; Glossary" heading; falls back to the glossary key.</summary>
    private static string PageTitle(string body, string glossaryKey)
    {
        var heading = body.Split('\n')
            .Select(l => l.Trim())
            .FirstOrDefault(l => l.StartsWith("## ", StringComparison.Ordinal));
        if (heading is null)
        {
            return glossaryKey;
        }
        var title = heading["## ".Length..].Trim();
        return title.EndsWith(" Glossary", StringComparison.Ordinal)
            ? title[..^" Glossary".Length]
            : title;
    }

    private static void AppendTermTable(StringBuilder sb, IEnumerable<string> rows)
    {
        sb.AppendLine("| Term | Definition |");
        sb.AppendLine("|------|-----------|");
        foreach (var row in rows)
        {
            sb.AppendLine(row);
        }
    }
}
