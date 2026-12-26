using NodaTime;

namespace Humans.DemoData.Host;

/// <summary>What <see cref="PretendPleo"/> has written down: who holds a card, and what was paid with it. Money is in cents.</summary>
internal sealed class PleoBooks
{
    public int LastId { get; set; }

    /// <summary>The story has told everything before this day.</summary>
    public LocalDate? DoneUntil { get; set; }

    public List<Holder> Holders { get; init; } = [];
    public List<Code> Codes { get; init; } = [];
    public List<Category> Categories { get; init; } = [];
    public List<CardEntry> Entries { get; init; } = [];

    public Holder GiveCard(string first, string last, string? code)
    {
        var holder = new Holder(NewId(), first, last, code);
        Holders.Add(holder);
        return holder;
    }

    /// <summary>A category a card holder can pick, booked on the Holded account <paramref name="account"/>.</summary>
    public Category Sort(string name, int account, string accountName)
    {
        var code = Codes.Find(c => c.Account == account);
        if (code is null)
            Codes.Add(code = new Code(NewId(), account, accountName));
        var category = new Category(NewId(), name) { CodeId = code.Id };
        Categories.Add(category);
        return category;
    }

    public CardEntry Add(CardEntry entry, int receipts = 0)
    {
        var added = entry with { Id = NewId(), Receipts = [.. Enumerable.Range(0, receipts).Select(_ => NewId())] };
        Entries.Add(added);
        return added;
    }

    private string NewId() => VendorIds.Of("pleo", ++LastId);

    internal sealed record Holder(string Id, string First, string Last, string? Code)
    {
        public bool HasLeft { get; set; }
    }

    internal sealed record Code(string Id, int Account, string Name)
    {
        public bool IsArchived { get; set; }
    }

    internal sealed record Category(string Id, string Name)
    {
        /// <summary>None: whoever set Pleo up forgot to say where it is booked.</summary>
        public string? CodeId { get; set; }

        public bool IsArchived { get; set; }
    }

    /// <summary>What a shop asked for when it wasn't in euros.</summary>
    internal sealed record Price(string Currency, long Amount);

    /// <summary>
    /// Something Pleo lists. <paramref name="Family"/> is what kind of thing, in Pleo's own words, and
    /// <paramref name="Amount"/> is in euro cents, negative for money out of the wallet.
    /// </summary>
    internal sealed record CardEntry(Instant At, string Family, string? SubFamily, long Amount)
    {
        public string Id { get; init; } = "";
        public long Amount { get; set; } = Amount;
        public string? HolderId { get; init; }
        public string? CategoryId { get; set; }
        public string? Shop { get; init; }
        public string? ShopKind { get; init; }
        public string Country { get; init; } = "ESP";
        public string? Note { get; init; }
        public Price? Foreign { get; init; }
        public List<string> Receipts { get; init; } = [];

        /// <summary>The shop hasn't collected the money yet.</summary>
        public bool IsPending { get; set; }
    }
}
