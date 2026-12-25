using System.Globalization;
using Humans.Base.Demo;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Tickets.Services.Demo;

/// <summary>
/// Last year's sales as Ticket Tailor left them, for Settings' past demo event: what the order, attendee and contact
/// pages and a member's ticket stubs read. An archive that holds real history gets nothing.
/// </summary>
internal sealed class TicketArchiveDemoStory(
    ITicketArchiveDemoWrites archive, ISettingsService settings, IUserService users) : IDemoStory
{
    private const string ArchiveKey = "tickets-archive:orders";

    /// <summary>Settings' past demo event, by its story's key: absent until that story makes it.</summary>
    private const string PastEventKey = "settings:event:last-year";

    private const string Full = "Full ticket";

    private static readonly IReadOnlyList<Sale> Sales =
    [
        new(110, "card", "visa", Buyer: 1, Seats: [new(Full, 150m, Human: 1, CameIn: true)]),
        new(104, "card", "mastercard", Buyer: 2, Seats:
        [
            new(Full, 150m, Human: 2, CameIn: true),
            new("Child under 14", 45m, Name: "Vera Arroyo", CameIn: true),
        ]),
        new(97, "card", "visa", Buyer: 3, Seats: [new(Full, 150m, Human: 3, CameIn: true)], Code: "DEMO-CREW-3", Discount: 30m),
        new(90, "card", "amex", Buyer: 5, Seats: [new("VIP ticket", 500m, Human: 5, CameIn: true)]),
        new(83, "card", "visa", Buyer: 6, Seats: [new(Full, 150m, Human: 6)], Donation: 25m),
        new(76, "sepa_debit", null, Buyer: 7, Seats: [new(Full, 150m, Human: 7, CameIn: true), new(Full, 150m, Human: 8, CameIn: true)]),
        new(69, "card", "visa", Buyer: 9, Seats: [new(Full, 150m, Human: 9)], Status: TicketPaymentStatus.Refunded),
        new(62, "card", "mastercard", Buyer: 11, Seats: [new(Full, 150m, Human: 11)], Status: TicketPaymentStatus.Cancelled),
        new(12, "sepa_debit", null, Buyer: 13, Seats: [new(Full, 180m, Human: 13)], Status: TicketPaymentStatus.Pending),

        // Nobody linked these to an account: one address with two names, a stranger, and a member's own address.
        new(55, "card", "visa", Name: "Nadia Ferro", Email: "nadia.ferro@localhost", Seats:
        [
            new(Full, 150m, Name: "Nadia Ferro", Email: "nadia.ferro@localhost", CameIn: true),
            new(Full, 150m, Name: "Oriol Ferro", Email: "nadia.ferro@localhost"),
        ]),
        new(41, "card", "visa", Name: "Tomas Berg", Email: "tomas.berg@localhost", Seats:
            [new(Full, 150m, Name: "Tomas Berg", Email: "tomas.berg@localhost", CameIn: true)]),
        new(33, "card", "mastercard", Name: "Ines Moreau", Email: "ines.moreau@localhost", Seats:
            [new(Full, 180m, Human: 12, Linked: false)]),
    ];

    public DemoStoryKey Key => new("tickets-archive");

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey, new("tickets")];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (!(await world.MadeAsync(PastEventKey, ct)).TryGetValue(PastEventKey, out var eventId)
            || await settings.GetEventSettingsByIdAsync(eventId, ct) is not { } evt)
            return;
        if (!await archive.HoldsOnlyDemoOrdersAsync(ct))
        {
            world.Report("tickets: the Ticket Tailor archive holds real orders, so the demo added none.");
            return;
        }

        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var people = new Dictionary<int, UserInfo>();
        foreach (var number in Sales.SelectMany(s => s.Seats.Select(t => t.Human).Append(s.Buyer)).OfType<int>().Distinct())
            if (crowd.TryGetValue(DemoCast.HumanKey(number), out var userId) && await users.GetUserInfoAsync(userId, ct) is { Email: not null } person)
                people[number] = person;

        var gate = evt.GateOpeningDate.AtStartOfDayInZone(evt.TimeZone).ToInstant();
        await world.EnsureAsync(ArchiveKey, archive.HasOrderAsync, async (id, token) =>
        {
            if (!await archive.HasOrderAsync(id, token))
                await archive.AddAsync([.. Sales.Select((sale, i) => Build(sale, i, i == 0 ? id : Guid.NewGuid(), world.Generation, gate, people))], token);
            return id;
        }, ct);
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var key in (await world.MadeAsync(ArchiveKey, ct)).Keys)
            await world.MarkLeftBehindAsync(key, "The Ticket Tailor archive is closed: its orders stay, without the names of erased accounts.", ct);
    }

    private static TicketOrder Build(
        Sale sale, int index, Guid id, int generation, Instant gate, IReadOnlyDictionary<int, UserInfo> people)
    {
        var number = string.Create(CultureInfo.InvariantCulture, $"demo{generation}_{index + 1:D2}");
        var buyer = sale.Buyer is { } n ? people.GetValueOrDefault(n) : null;
        var synced = gate + Duration.FromDays(20);
        var charged = sale.Seats.Sum(s => s.Price) - sale.Discount;
        var taxable = sale.Seats.Sum(s => Math.Min(s.Price, TicketConstants.VipThresholdEuros)) - sale.Discount;
        var total = charged + sale.Donation;
        var fee = Math.Round((total * 0.015m) + 0.25m, 2);
        return new TicketOrder
        {
            Id = id,
            VendorOrderId = $"or_{number}",
            VendorEventId = ITicketArchiveDemoWrites.VendorEventId,
            BuyerName = buyer?.FullName ?? sale.Name ?? "Demo buyer",
            BuyerEmail = buyer?.Email ?? sale.Email ?? "buyer@localhost",
            MatchedUserId = buyer?.Id,
            TotalAmount = total,
            Currency = "EUR",
            DiscountCode = sale.Code,
            DiscountAmount = sale.Discount > 0 ? sale.Discount : null,
            DonationAmount = sale.Donation,
            VatAmount = Math.Round(taxable - (taxable / (1 + TicketConstants.VatRate)), 2),
            PaymentStatus = sale.Status,
            PaymentMethod = sale.Method,
            PaymentMethodDetail = sale.Card,
            StripeFee = fee,
            FeeTax = Math.Round(fee * 0.21m, 2),
            ApplicationFee = 0.60m * sale.Seats.Count,
            PurchasedAt = gate - Duration.FromDays(sale.DaysBefore) + Duration.FromHours(9 + index),
            SyncedAt = synced,
            Attendees = [.. sale.Seats.Select((seat, i) => Seated(seat, i))],
        };

        TicketAttendee Seated(Seat seat, int i)
        {
            var holder = seat.Human is { } h ? people.GetValueOrDefault(h) : null;
            return new TicketAttendee
            {
                Id = Guid.NewGuid(),
                TicketOrderId = id,
                VendorTicketId = string.Create(CultureInfo.InvariantCulture, $"it_{number}_{i + 1}"),
                VendorEventId = ITicketArchiveDemoWrites.VendorEventId,
                AttendeeName = holder?.FullName ?? seat.Name ?? "Demo guest",
                AttendeeEmail = holder?.Email ?? seat.Email,
                MatchedUserId = seat.Linked ? holder?.Id : null,
                Barcode = string.Create(CultureInfo.InvariantCulture, $"TT{number}{i + 1}").ToUpperInvariant(),
                TicketTypeName = seat.Type,
                Price = seat.Price,
                Status = sale.Status is TicketPaymentStatus.Refunded or TicketPaymentStatus.Cancelled ? TicketAttendeeStatus.Void
                    : seat.CameIn ? TicketAttendeeStatus.CheckedIn : TicketAttendeeStatus.Valid,
                CheckedInAt = seat.CameIn ? gate + Duration.FromHours(10 + index) : null,
                SyncedAt = synced,
            };
        }
    }

    /// <summary>An order, by a cast member's number or a stranger's name and address.</summary>
    private sealed record Sale(
        int DaysBefore, string Method, string? Card, IReadOnlyList<Seat> Seats, int? Buyer = null, string? Name = null, string? Email = null,
        decimal Donation = 0, string? Code = null, decimal Discount = 0, TicketPaymentStatus Status = TicketPaymentStatus.Paid);

    private sealed record Seat(
        string Type, decimal Price, int? Human = null, string? Name = null, string? Email = null, bool CameIn = false, bool Linked = true);
}
