using NodaTime;

namespace Humans.DemoData.Host;

/// <summary>What <see cref="PretendStripe"/> has written down for the accounts the story sells through. Money is in cents.</summary>
internal sealed class StripeBooks
{
    public int LastId { get; set; }

    /// <summary>The story has told everything before this day.</summary>
    public LocalDate? DoneUntil { get; set; }

    /// <summary>The ice stand's key ran out. Nobody has made a new one yet.</summary>
    public bool IsIceKeyExpired { get; set; }

    /// <summary>The ice stand's balance lists no euros, so the app cannot say what it holds.</summary>
    public bool IsIceWithoutEuros { get; set; }

    public List<Movement> Movements { get; init; } = [];
    public List<Payout> Payouts { get; init; } = [];
    public List<PayPage> PayPages { get; init; } = [];

    /// <summary>A payment: 1.5% and 25 cents is Stripe's price for a European card.</summary>
    public Movement Sell(string account, Instant at, long amount, string text, string? name = null, string? email = null, string currency = "eur", string? intent = null)
    {
        var sale = New(account, "charge", "charge", at, amount, amount * 15 / 1000 + 25, text) with
        {
            AvailableOn = Midnight(at, 5),
            Currency = currency,
            Source = NewId("ch"),
            Intent = intent ?? NewId("pi"),
            Name = name,
            Email = email,
        };
        Movements.Add(sale);
        return sale;
    }

    public void Refund(Movement sale, Instant at, long amount, string text, bool isOnItsWay = false) => Movements.Add(
        New(sale.Account, "refund", "refund", at, -amount, 0, text) with
        {
            Source = NewId("re"),
            Intent = sale.Intent,
            Currency = sale.Currency,
            IsOnItsWay = isOnItsWay,
        });

    /// <summary>The app sends somebody to Stripe's page. The same <paramref name="key"/> gets the same page again.</summary>
    public PayPage Open(string key, Instant at, long amount, string text, Guid order, string backTo, string? email)
    {
        if (PayPages.Find(c => string.Equals(c.Key, key, StringComparison.Ordinal)) is { } known)
            return known;
        var page = new PayPage(NewId("cs"), key, at, amount, text, order, backTo) { Email = email };
        PayPages.Add(page);
        return page;
    }

    /// <summary>They fill it in. From a bank account the money comes days later, with <see cref="Collect"/>.</summary>
    public void Complete(PayPage page, Instant at, string name, bool isBankDebit = false)
    {
        page.Status = "complete";
        page.Intent = NewId("pi");
        if (!isBankDebit)
            Collect(page, at, name);
    }

    public void Collect(PayPage page, Instant at, string name)
    {
        page.IsPaid = true;
        Sell(PretendStripe.Store, at, page.Amount, page.Text, name, page.Email, intent: page.Intent);
    }

    /// <summary>The buyer's bank takes the money back, and Stripe charges for the trouble.</summary>
    public void Dispute(Movement sale, Instant at) => Movements.Add(
        New(sale.Account, "adjustment", "dispute", at, -sale.Amount, 2000, "Chargeback withdrawal") with { Source = NewId("du"), Intent = sale.Intent });

    public void Charge(string account, Instant at, long fee, string text) => Movements.Add(New(account, "stripe_fee", "fee", at, -fee, 0, text));

    /// <summary>Stripe keeps some of the money until <paramref name="until"/>. It writes both down at once.</summary>
    public void HoldBack(string account, Instant at, long amount, Instant until)
    {
        Movements.Add(New(account, "reserve_transaction", "risk_reserved_funds", at, -amount, 0, "Funds held in reserve"));
        Movements.Add(New(account, "reserve_transaction", "risk_reserved_funds", at, amount, 0, "Funds released from reserve") with { AvailableOn = Midnight(until, 0) });
    }

    /// <summary>
    /// Everything that has become available goes to the bank, less <paramref name="keep"/>, which Stripe holds and gives
    /// back in the same second. Null when there is nothing to send.
    /// </summary>
    public Payout? PayOut(string account, Instant at, long keep = 0, bool isAutomatic = true)
    {
        var contents = Movements.Where(m => string.Equals(m.Account, account, StringComparison.Ordinal) && m.PayoutId is null
            && m.Type is not "payout" && m.AvailableOn <= at && m.Currency is "eur").ToList();
        var amount = contents.Sum(m => m.Net) - keep;
        if (amount <= 0)
            return null;

        var payout = new Payout(NewId("po"), account, at, Midnight(at, 2), amount, isAutomatic);
        if (keep > 0)
        {
            contents.Add(New(account, "payout_minimum_balance_hold", "payout_minimum_balance_hold", at, -keep, 0, "Minimum balance kept"));
            Movements.Add(contents[^1]);
            Movements.Add(New(account, "payout_minimum_balance_release", "payout_minimum_balance_hold", at, keep, 0, "Minimum balance returned"));
        }

        foreach (var paid in contents)
            paid.PayoutId = payout.Id;
        Movements.Add(New(account, "payout", "payout", at, -amount, 0, "STRIPE PAYOUT") with { Source = payout.Id });
        Payouts.Add(payout);
        return payout;
    }

    /// <summary>The bank sends the money back, so it goes out again with the next payout.</summary>
    public void Bounce(Payout payout, Instant at, string why)
    {
        payout.Failure = why;
        Movements.Add(New(payout.Account, "payout_failure", "payout_reversal", at, payout.Amount, 0, "STRIPE PAYOUT FAILURE"));
    }

    private Movement New(string account, string type, string category, Instant at, long amount, long fee, string text) =>
        new(NewId("txn"), account, type, category, at, amount, fee) { AvailableOn = at, Text = text };

    private string NewId(string kind) => $"{kind}_{VendorIds.Of("stripe", ++LastId)}";

    private static Instant Midnight(Instant at, int days) => at.InUtc().Date.PlusDays(days).AtMidnight().InUtc().ToInstant();

    internal sealed record Movement(string Id, string Account, string Type, string Category, Instant At, long Amount, long Fee)
    {
        public Instant AvailableOn { get; init; }
        public string Currency { get; init; } = "eur";
        public string? Source { get; init; }
        public string? Intent { get; init; }
        public string? Name { get; init; }
        public string? Email { get; init; }
        public string? Text { get; init; }

        /// <summary>The app's own number for what was sold.</summary>
        public Guid? Order { get; init; }

        public string? PayoutId { get; set; }

        /// <summary>A refund the buyer's bank hasn't taken yet.</summary>
        public bool IsOnItsWay { get; set; }

        public long Net => Amount - Fee;
    }

    /// <summary>Stripe's page where a barrio pays for its order. It is open, complete or expired.</summary>
    internal sealed record PayPage(string Id, string Key, Instant At, long Amount, string Text, Guid Order, string BackTo)
    {
        public string? Email { get; init; }
        public string Status { get; set; } = "open";
        public bool IsPaid { get; set; }
        public string? Intent { get; set; }
    }

    internal sealed record Payout(string Id, string Account, Instant At, Instant ArrivesOn, long Amount, bool IsAutomatic)
    {
        /// <summary>Why the bank refused it.</summary>
        public string? Failure { get; set; }

        /// <summary>Asked for by hand, for the same day.</summary>
        public bool IsInstant => !IsAutomatic;
    }
}
