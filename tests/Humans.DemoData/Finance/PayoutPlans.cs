using Humans.DemoData.People;

namespace Humans.DemoData.Finance;

/// <summary>What the bank does with a transfer it was asked to make.</summary>
internal enum BankAnswer
{
    /// <summary>A line of its own that says who was paid. The app matches it, and the treasurer books it.</summary>
    Named,

    /// <summary>A line of its own without any text, so the treasurer has to say which one it is.</summary>
    Unnamed,

    /// <summary>One line for the whole file.</summary>
    Together,

    /// <summary>The bank kept a euro for itself, and nothing fits any more.</summary>
    LessFee,

    /// <summary>The treasurer stopped it in time.</summary>
    Stopped,

    /// <summary>The bank refused the whole file.</summary>
    Refused,

    /// <summary>Nothing, or not yet.</summary>
    Silent,
}

/// <summary>
/// One file for the bank, made on <paramref name="Day"/>, that pays the people in <paramref name="To"/>, named by role,
/// all they are owed.
/// </summary>
internal sealed record PayoutPlan(int Day, BankAnswer Bank, params string[] To)
{
    /// <summary>The ones the bank treats differently.</summary>
    public IReadOnlyDictionary<string, BankAnswer> But { get; init; } = new Dictionary<string, BankAnswer>(StringComparer.Ordinal);

    /// <summary>Holded takes the payment, but fails to tie it to the bank's line. The bookkeeper then tied half of it by hand.</summary>
    public bool IsHalfMatched { get; init; }

    /// <summary>The treasurer has not been back yet to book what the bank paid.</summary>
    public bool IsUnbooked { get; init; }
}

internal static class PayoutPlans
{
    /// <summary>Whoever is in the last ones is still waiting for the money. A few more are owed something and in no file.</summary>
    public static readonly IReadOnlyList<PayoutPlan> All =
    [
        new(-715, BankAnswer.Named, NamedPeople.Founder, "infrastructure-lead"),

        new(-388, BankAnswer.Together, "infrastructure-lead", "production-lead", "gate-lead", "power-lead", "site-lead", "welfare-lead", NamedPeople.Keen),
        new(-342, BankAnswer.Named, "infrastructure-second", "ohana-lead", "production-second", "gate-second", "wellness-lead", "power-lead", "site-lead", "production-lead", "consent-lead"),

        new(-225, BankAnswer.Named, NamedPeople.Volunteer, NamedPeople.LongName, "infrastructure-second") { But = Only(NamedPeople.LongName, BankAnswer.Silent) },
        new(-165, BankAnswer.Named, "production-lead", NamedPeople.Volunteer),
        new(-119, BankAnswer.Refused, "gate-lead", NamedPeople.Keen, "power-lead"),
        new(-117, BankAnswer.Unnamed, "gate-lead", NamedPeople.Keen, "power-lead"),
        new(-98, BankAnswer.Named, "infrastructure-lead", "production-second") { But = Only("production-second", BankAnswer.Stopped), IsHalfMatched = true },
        new(-84, BankAnswer.Named, "wellness-lead", "ohana-lead", "ice-lead", "site-lead", "production-second")
        {
            But = new Dictionary<string, BankAnswer>(StringComparer.Ordinal)
            {
                ["ice-lead"] = BankAnswer.Unnamed,
                ["site-lead"] = BankAnswer.LessFee,
                ["production-second"] = BankAnswer.Silent,
            },
        },
        new(-72, BankAnswer.Named, "infrastructure-second", "infrastructure-lead") { But = Only("infrastructure-lead", BankAnswer.Silent), IsUnbooked = true },
    ];

    private static Dictionary<string, BankAnswer> Only(string who, BankAnswer answer) => new(StringComparer.Ordinal) { [who] = answer };
}
