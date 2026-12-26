using Humans.DemoData.People;
using Humans.DemoData.Teams;

namespace Humans.DemoData.Campaigns;

/// <summary>
/// Codes the founder hands out, written on <paramref name="Day"/>. <paramref name="Count"/> codes that start with
/// <paramref name="Prefix"/> come from a file.
/// </summary>
internal sealed record CampaignPlan(string Key, int Day, string Title, string About, string Subject, string Message, string Prefix, int Count)
{
    /// <summary>Codes the ticket shop makes, and how much they take off.</summary>
    public (int Day, int Count, int Percent)? FromShop { get; init; }
    public string? AnswersTo { get; init; }
    public int? Started { get; init; }

    /// <summary>One team at a time.</summary>
    public (int Day, string Team)[] Waves { get; init; } = [];

    /// <summary>Somebody lost the mail.</summary>
    public (int Day, string Who)? SentAgain { get; init; }
    public int? Finished { get; init; }
}

/// <summary>One campaign finished last year and one this year, one is halfway, and two are still being written.</summary>
internal static class CampaignPlans
{
    /// <summary>Only an admin can.</summary>
    public const string Writer = NamedPeople.Founder;

    public static readonly IReadOnlyList<CampaignPlan> All =
    [
        new("last-year", -478, "First tickets for the crew that built it",
            "Whoever put up a fence last time buys before everybody else.",
            "{{Name}}, your ticket is waiting",
            "Hi {{Name}},\n\nYou carried things so that others could dance. This code opens the ticket shop for you **two days early**:\n\n**{{Code}}**\n\nIt works once.", "EARLY", 60)
        {
            Started = -476, Waves = [(-475, TeamPlans.Gate), (-474, TeamPlans.SiteOperations), (-440, TeamPlans.Infrastructure)], Finished = -400,
        },
        new("presale", -139, "Presale for everybody who worked last year",
            "One code each, valid until the general sale opens. Coordinators first, so somebody finds the mistakes.",
            "You go first, {{Name}}",
            "Hola {{Name}},\n\nThank you for last year. Your presale code:\n\n**{{Code}}**\n\nIt opens the shop today at noon. Please don't pass it on: there is exactly one per person.\n\n*The ticket team*", "CREW", 120)
        {
            AnswersTo = "tickets@example.org",
            Started = -134,
            Waves = [(-133, TeamPlans.Gate), (-132, TeamPlans.Infrastructure), (-132, TeamPlans.SiteOperations), (-131, TeamPlans.Production), (-131, TeamPlans.Wellness)],
            SentAgain = (-131, "gate-second"), Finished = -99,
        },
        new("breakfast", -90, "Breakfast in the crew kitchen",
            "Ten breakfasts for whoever works before nine. The kitchen crosses off the code.",
            "Ten breakfasts on us",
            "Dear {{Name}},\n\nYou work early, so you eat with us. Show this code at the crew kitchen:\n\n**{{Code}}**\n\nPorridge from six, eggs from seven.", "HUEVOS", 45)
        {
            AnswersTo = "kitchen@example.org",
            Started = -88, Waves = [(-87, TeamPlans.Ice), (-80, TeamPlans.Power)], SentAgain = (-78, "ice-lead"),
        },
        new("newcomers", -76, "Welcome discount for people who have never been",
            "Fifteen per cent off, for whoever joined after last year's event. Waiting for the board to agree on the amount.",
            "Your first time?",
            "Hello {{Name}},\n\nEverybody was new once. Take fifteen per cent off with **{{Code}}**.", "", 0)
        {
            FromShop = (-75, 40, 15),
        },
        new("tools", -73, "Ten per cent at the hardware shop",
            "For build crews. The shop still has to send us the codes.",
            "Screws, but cheaper",
            "{{Name}}, tell them the name of the association and show this: {{Code}}", "", 0),
    ];
}
