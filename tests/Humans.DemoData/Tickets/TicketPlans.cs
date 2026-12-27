using Humans.DemoData.Host;
using Humans.DemoData.People;

namespace Humans.DemoData.Tickets;

/// <summary>
/// One order: <paramref name="Buyer"/>, a role, buys on day <paramref name="On"/>. The story calls it by
/// <paramref name="Key"/>. Money is in cents.
/// </summary>
internal sealed record TicketPlan(string Key, string Buyer, int On, Payment How = Payment.Card)
{
    /// <summary>False when they only buy for somebody else, or only give money.</summary>
    public bool ForSelf { get; init; } = true;

    /// <summary>Name and kind of each child's ticket.</summary>
    public (string Name, string Kind)[] Children { get; init; } = [];

    /// <summary>Other people, by role, who get a ticket on this order.</summary>
    public string[] Others { get; init; } = [];

    public long? VipTotal { get; init; }

    public long Donation { get; init; }

    public string? Purpose { get; init; }

    /// <summary>The hour they buy. Whoever is after a ticket somebody sells on comes in the afternoon.</summary>
    public int Hour { get; init; } = 9;
}

/// <summary>
/// Who buys a ticket this year. Most just buy one; each of <see cref="Special"/> is there for something that happens to
/// it, now or in <see cref="TicketScenes"/>.
/// </summary>
internal static class TicketPlans
{
    /// <summary>The day this year's sale opens.</summary>
    public const int Opened = -130;

    /// <summary>The last day of the cheapest price.</summary>
    public const int EarlyBirdEnds = -100;

    /// <summary>Tickets may be sold on from this day.</summary>
    public const int ResaleOpened = -82;

    public const string SmallChild = "Under 5";
    public const string BigChild = "5 to 13";
    public const string ArtGrants = "Art grants";
    public const string LowIncome = "Low income tickets";
    public const string Restoration = "Site restoration";

    /// <summary>Everybody who was around before the sale opened, in an order that mixes old and new people.</summary>
    private static readonly string[] Pool = [.. Crowd.All
        .Where(p => p.Standing is Standing.Active && p.Joined < Opened - 5)
        .OrderBy(p => p.Number * 53 % 211).ThenBy(p => p.Number)
        .Select(p => p.Role)];

    /// <summary>People who hold no ticket of their own and are given one, or asked along, by somebody else.</summary>
    public static readonly string[] Friends = Pool[^12..];

    public static readonly IReadOnlyList<TicketPlan> Special = HandOut(
    [
        Buy("family", -99) with { Children = [("Nilo Arroyo", SmallChild), ("Vera Arroyo", BigChild)] },
        Buy("friends", -97) with { Others = [Friends[0], Friends[1]] },
        Buy("gift", -96, Payment.Debit) with { ForSelf = false, Others = [Friends[2]] },
        Buy("vip", -95) with { VipTotal = 30000 },
        Buy("only-a-donation", -94) with { ForSelf = false, Donation = 5000, Purpose = ArtGrants },
        Buy("ticket-and-donation", -92) with { Donation = 2000 },
        Buy("never-paid", -91, Payment.None),
        Buy("called-off", -90, Payment.None),
        Buy("debit-returned", -89, Payment.DebitReturned),
        Buy("chargeback", -85, Payment.Disputed),
        Buy("transfer-on-its-way", -72, Payment.TransferOnItsWay),

        Buy("part-refund", -88),
        Buy("refund-declined", -86, Payment.RefundDeclined),
        Buy("refund-on-its-way", -86, Payment.Debit),
        Buy("refund-by-hand", -85, Payment.Transfer),
        Buy("refunded", -87),
        Buy("voided", -83),
        Buy("restored", -84),
        Buy("moved", -84),
        Buy("name-corrected", -84),

        Buy("companion-by-team", -83),
        Buy("companion-asked", -82),
        Buy("companion-approved", -82),
        Buy("companion-declined", -82),
        Buy("companion-withdrawn", -82),

        Buy("recorded-elsewhere", -93, Payment.RecordedElsewhere),
        Buy("billed-twice", -90, Payment.BilledTwice),
        Buy("total-off", -87, Payment.TotalOff),
        Buy("refunded-there", -82, Payment.RefundedThere),
        Buy("disputed-there", -81, Payment.DisputedThere),
        Buy("ticket-count-off", -79, Payment.TicketCountOff),
        Buy("fee-off", -78, Payment.FeeOff),
        Buy("paid-too-late", -80, Payment.PaidTooLate),

        // Sellers and the people who buy from them. Whoever comes first takes the ticket that waits longest, so each
        // pair is done within one afternoon.
        Buy("seller", -95),
        Buy("seller-held-back", -94),
        Buy("seller-to-a-friend", -93),
        Buy("seller-changes-mind", -91),
        Buy("seller-taken-out", -89),
        Buy("seller-not-paid-yet", -88),
        Buy("seller-waiting", -86),
        Buy("seller-waiting-for-a-friend", -85),
        Buy("seller-waiting-with-a-child", -84) with { Children = [("Olmo Prado", BigChild)] },
        Buy("buys-from-seller", -81) with { Hour = 15 },
        Buy("buys-by-mistake", -79) with { Hour = 15 },
        Buy("buys-from-a-friend", -77) with { Hour = 15 },
        Buy("buys-yesterday", -71) with { Hour = 15 },
        Buy("paying-right-now", -70, Payment.None) with { Donation = 1000, Purpose = LowIncome, Hour = 23 },
    ]);

    /// <summary>One ticket each: a rush on the first day, a few every week after it, and most of the organisers.</summary>
    public static readonly IReadOnlyList<TicketPlan> Ordinary =
    [
        .. Pool[Special.Count..^Friends.Length].Concat(Organisers()).Select((buyer, i) => new TicketPlan(
            $"ticket:{buyer}", buyer, i % 5 < 2 ? Opened : Opened + 1 + i * 17 % 58)),
        // Newer people, a few days after they joined.
        .. Crowd.All.Where(p => p.Standing is Standing.Active && p.Joined is >= Opened - 5 and < -76 && p.Number % 3 > 0)
            .Select(p => new TicketPlan($"ticket:{p.Role}", p.Role, Math.Max(p.Joined + 2 + p.Number % 4, Opened))),
    ];

    /// <summary>Last year's sale: whoever was there by then, bought all through the spring.</summary>
    public static readonly IReadOnlyList<TicketPlan> LastYear =
    [
        .. PeopleScenes.Everybody
            .Where(p => p.Standing is Standing.Active && p.Joined < -400 && p.Number % 6 > 0 && p.Role is not NamedPeople.Twice)
            .Select((p, i) => new TicketPlan($"last-year:{p.Role}", p.Role, Math.Max(p.Joined + 3, -545 + i * 29 % 150))),
    ];

    private static IEnumerable<string> Organisers() => NamedPeople.All
        .Where(p => p.Joined < Opened && p.Role is not (NamedPeople.Suspended or NamedPeople.Rejected or NamedPeople.SecondAccount
            or NamedPeople.FormerOrganiser or NamedPeople.Leaving or NamedPeople.LeavingToo or NamedPeople.Gone))
        .Select(p => p.Role);

    private static TicketPlan Buy(string key, int on, Payment how = Payment.Card) => new($"order:{key}", Buyer: "", on, how);

    private static TicketPlan[] HandOut(TicketPlan[] plans) => [.. plans.Select((plan, i) => plan with { Buyer = Pool[i] })];
}
