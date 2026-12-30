using AwesomeAssertions;
using Humans.Finance.Domain;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Holded.Contracts;
using NodaTime;
using Xunit;

namespace Humans.Finance.Tests;

public class SupplierReconTests
{
    private static HoldedPurchaseDocInfo Doc(
        string id, string contact, decimal total, LocalDate date, string? contactId = null, string? number = null,
        string? description = null, string? notes = null, decimal? pending = null, bool approved = true) =>
        new(id, number ?? "", contact, contactId, description, date, total, approved, notes, [], null,
            $"https://app.holded.com/purchases/{id}", pending);

    private static List<SupplierDocVm> Docs(params HoldedPurchaseDocInfo[] docs) =>
        SupplierRecon.SupplierDocs(docs, [], []);

    private static HoldedBankMovementDto Line(string id, LocalDate date, decimal amount, string status = "pending",
        string? text = null) =>
        new() { Id = id, Date = date, Amount = amount, Status = status, Description = text };

    private static readonly LocalDate June = new(2026, 6, 10);

    [HumansTheory]
    [InlineData("Cruz Roja", "Cruz Roja Española", true)]
    [InlineData("Módulos Orly, S.L.", "MODULOS ORLY", true)]
    [InlineData("TOI TOI", "Toi Toi & Dixi Sanitärsysteme", true)]
    [InlineData("Talleres Fandos", "Talleres García", false)]
    [InlineData("Cruz Roja", "", false)]
    public void NamesRelated_WordPrefix_IgnoresAccentsCaseLegalForm(string a, string b, bool related) =>
        SupplierRecon.NamesRelated(a, b).Should().Be(related);

    [HumansTheory]
    [InlineData("Presupuesto 2026-14", true)]
    [InlineData("FACTURA PROFORMA", true)]
    [InlineData("Pro-forma invoice", true)]
    [InlineData("Oferta alquiler", true)]
    [InlineData("Quote #3", true)]
    [InlineData("Estimate for fencing", true)]
    [InlineData("Offers", true)]
    [InlineData("Office supplies", false)]
    [InlineData("Factura F-2026-001", false)]
    public void IsProforma_QuoteWords_Matched(string text, bool expected) =>
        SupplierRecon.IsProforma(text).Should().Be(expected);

    [HumansFact]
    public void SupplierDocs_MemberOrPipelineDocs_LeftOut()
    {
        var bindings = new List<HoldedCreditorContact>
        {
            new() { SupplierAccountNum = 41000001, HoldedContactId = "c-member" },
        };
        var contacts = new List<HoldedContactDto>
        {
            new() { Id = "c-member", Name = "Ana", SupplierAccountNum = 41000001 },
            new() { Id = "c-twin", Name = "Ana", SupplierAccountNum = 41000001 },
            new() { Id = "c-vendor", Name = "Vendor", SupplierAccountNum = 40000009 },
        };
        var docs = SupplierRecon.SupplierDocs([
            Doc("bound", "Ana", 10m, June, "c-member"),
            Doc("twin", "Ana", 10m, June, "c-twin"),
            Doc("er", "Someone", 10m, June, "c-other", description: ExpenseRecon.DescriptionMarker + "Taxi"),
            Doc("pleo", "Merchant", 10m, June, number: PleoBooking.NumberPrefix + "abc"),
            Doc("vendor", "Vendor", 10m, June, "c-vendor"),
        ], contacts, bindings);

        docs.Select(d => d.Id).Should().Equal("vendor");
    }

    [HumansFact]
    public void Duplicates_ExactAmountFuzzyName_Grouped()
    {
        var docs = Docs(
            Doc("a", "Cruz Roja", 41_568.30m, June, "c1"),
            Doc("b", "Cruz Roja Española", 41_568.30m, June.PlusDays(20), "c2"),
            Doc("c", "Cruz Roja", 41_568.31m, June, "c1"),
            Doc("d", "Talleres Fandos", 41_568.30m, June, "c3"));

        var group = SupplierRecon.Duplicates(docs, 2026).Should().ContainSingle().Subject;

        group.Amount.Should().Be(41_568.30m);
        group.Docs.Select(d => d.Id).Should().BeEquivalentTo(["a", "b"]);
        group.NamesDiffer.Should().BeTrue();
        group.PaidVsPending.Should().BeFalse();
    }

    [HumansFact]
    public void Duplicates_PaidQuoteBesidePendingInvoice_FlaggedAcrossAnyGap()
    {
        var docs = Docs(
            Doc("offer", "TOI TOI", 69_398.34m, new LocalDate(2026, 2, 1), "t", number: "OF-1", pending: 0m),
            Doc("invoice", "TOI TOI", 69_398.34m, new LocalDate(2026, 9, 1), "t", number: "F-88", pending: 69_398.34m,
                description: "Alquiler cabinas"));
        docs[0].Should().Match<SupplierDocVm>(d => !d.IsProforma);

        var quoteDocs = Docs(
            Doc("offer", "TOI TOI", 69_398.34m, new LocalDate(2026, 2, 1), "t", notes: "Proforma cabinas", pending: 0m),
            Doc("invoice", "TOI TOI", 69_398.34m, new LocalDate(2026, 9, 1), "t", pending: 69_398.34m));

        SupplierRecon.Duplicates(docs, 2026).Should().BeEmpty("plain documents seven months apart are not one cost");
        var group = SupplierRecon.Duplicates(quoteDocs, 2026).Should().ContainSingle().Subject;
        group.HasProforma.Should().BeTrue();
        group.PaidVsPending.Should().BeTrue();
        group.Docs.Single(d => string.Equals(d.Id, "offer", StringComparison.Ordinal)).Payment.Should().Be(SupplierDocPayment.Paid);
        group.Docs.Single(d => string.Equals(d.Id, "invoice", StringComparison.Ordinal)).Payment.Should().Be(SupplierDocPayment.Unpaid);
    }

    [HumansTheory]
    [InlineData("F-6", "F-7", false)]
    [InlineData("F-6", " f-6 ", true)]
    [InlineData("F-6", "", true)]
    [InlineData("", "", true)]
    public void Duplicates_DocumentNumbers_DecideAlikeBills(string first, string second, bool duplicate)
    {
        var docs = Docs(
            Doc("a", "Gestoría", 121m, June, "g", number: first),
            Doc("b", "Gestoría", 121m, June.PlusDays(30), "g", number: second));

        SupplierRecon.Duplicates(docs, 2026).Should().HaveCount(duplicate ? 1 : 0);
    }

    [HumansFact]
    public void Duplicates_ProFormaWithItsOwnNumber_StillGrouped()
    {
        var docs = Docs(
            Doc("a", "TOI TOI", 500m, June, "t", number: "OF-1", notes: "Proforma"),
            Doc("b", "TOI TOI", 500m, June, "t", number: "F-88"));

        SupplierRecon.Duplicates(docs, 2026).Should().ContainSingle();
    }

    [HumansTheory]
    [InlineData("FP824", "FP825", false)]
    [InlineData("FP824", "FP824", true)]
    [InlineData("FP824", "", true)]
    public void Duplicates_TwoProFormas_NumbersDecide(string first, string second, bool duplicate)
    {
        var docs = Docs(
            Doc("a", "Talleres Fandos", 4_024.30m, June, "f", number: first, description: "Proforma furgoneta"),
            Doc("b", "Talleres Fandos", 4_024.30m, June, "f", number: second, description: "Proforma furgoneta"));

        SupplierRecon.Duplicates(docs, 2026).Should().HaveCount(duplicate ? 1 : 0);
    }

    [HumansTheory]
    [InlineData("OF-1", true)]
    [InlineData("", false)]
    public void Duplicates_ChainThroughOneDocument_KeepsBillsApart(string number, bool proforma)
    {
        var docs = Docs(
            Doc("a", "TOI TOI", 500m, June, "t", number: "F-1"),
            Doc("b", "TOI TOI", 500m, June.PlusDays(1), "t", number: "F-2"),
            Doc("x", "TOI TOI", 500m, June, "t", number: number, notes: proforma ? "Proforma" : null));

        var groups = SupplierRecon.Duplicates(docs, 2026);

        groups.Select(g => string.Join('+', g.Docs.Select(d => d.Id).Order(StringComparer.Ordinal)))
            .Should().BeEquivalentTo(["a+x", "b+x"]);
    }

    [HumansFact]
    public void Duplicates_OnlyAnotherYear_Hidden()
    {
        var docs = Docs(
            Doc("a", "Alerta y Control", 17_961.47m, new LocalDate(2025, 6, 1)),
            Doc("b", "Alerta y Control", 17_961.47m, new LocalDate(2025, 7, 1)));

        SupplierRecon.Duplicates(docs, 2026).Should().BeEmpty();
        SupplierRecon.Duplicates(docs, 2025).Should().ContainSingle();
    }

    [HumansFact]
    public void BankLines_SepaOrTopUp_PairedElsewhere()
    {
        var feed = new[]
        {
            Line("sepa-id", June, -50m),
            Line("sepa-text", June, -40m, text: "TRANSFER 41000001 - NCA - Ana"),
            Line("topup", June.PlusDays(2), -500m),
            Line("topup-2", June.PlusDays(2), -500m),
            Line("topup-far", June.PlusDays(20), -700m),
        };

        var lines = SupplierRecon.BankLines(feed, new HashSet<string>(StringComparer.Ordinal) { "sepa-id" },
            [("t1", June, 500m), ("t2", June.PlusDays(10), 700m)], []);

        lines.ToDictionary(l => l.MovementId, l => l.Kind, StringComparer.Ordinal).Should().BeEquivalentTo(
            new Dictionary<string, SupplierBankLineKind>(StringComparer.Ordinal)
            {
                ["sepa-id"] = SupplierBankLineKind.SepaPayout,
                ["sepa-text"] = SupplierBankLineKind.SepaPayout,
                ["topup"] = SupplierBankLineKind.PleoTopUp,
                ["topup-2"] = SupplierBankLineKind.Outgoing,
                ["topup-far"] = SupplierBankLineKind.Outgoing,
            }, "one load pays one line, and only within the Pleo match window");
    }

    [HumansFact]
    public void BankLines_StoreNamedLine_LeavesTheLoad()
    {
        var feed = new[] { Line("refund", June, -500m), Line("load", June.PlusDays(1), -500m) };

        var lines = SupplierRecon.BankLines(feed, new HashSet<string>(StringComparer.Ordinal), [("t1", June, 500m)], [],
            new HashSet<string>(StringComparer.Ordinal) { "refund" });

        lines.Select(l => (l.MovementId, l.Kind, l.TopUpId)).Should().Equal(
            ("refund", SupplierBankLineKind.Outgoing, null), ("load", SupplierBankLineKind.PleoTopUp, "t1"));
    }

    [HumansFact]
    public void BankLines_ReconciledTopUp_KeepsItsLoad()
    {
        var feed = new[] { Line("done", June, -500m, "reconciled"), Line("open", June.PlusDays(1), -500m) };

        var lines = SupplierRecon.BankLines(feed, new HashSet<string>(StringComparer.Ordinal), [("t1", June, 500m)], []);

        lines.Should().ContainSingle().Which.Should().Match<SupplierBankLine>(l =>
            string.Equals(l.MovementId, "open", StringComparison.Ordinal) && l.Kind == SupplierBankLineKind.Outgoing);
    }

    [HumansFact]
    public void BankLines_PartlyReconciledLine_ListsDocsOwingTheRest()
    {
        var docs = Docs(
            Doc("whole", "Butano SL", 1_029.80m, June, pending: 1_029.80m),
            Doc("rest", "Butano SL", 726m, June, pending: 726m));
        var feed = new[] { Line("gas", June, -1_029.80m, "partial") with { ReconciledAmount = -303.80m } };

        var line = SupplierRecon.BankLines(feed, new HashSet<string>(StringComparer.Ordinal), [], docs)
            .Should().ContainSingle().Subject;

        line.Candidates.Select(d => d.Id).Should().Equal("rest");
        line.Left.Should().Be(-726m);
    }

    [HumansFact]
    public void BankLines_Outgoing_ListsOpenDocsOwingExactAmount()
    {
        var docs = Docs(
            Doc("open", "Agua SL", 743m, June, pending: 743m),
            Doc("other", "Agua SL", 743m, June, pending: 743m),
            Doc("paid", "Agua SL", 743m, June, pending: 0m),
            Doc("draft", "Agua SL", 743m, June, pending: 743m, approved: false),
            Doc("partial", "Agua SL", 1000m, June, pending: 120m));
        var feed = new[]
        {
            Line("water", June, -743m),
            Line("rest", June, -120m),
            Line("missing", June, -99.99m),
            Line("in", June, 250m),
        };

        var lines = SupplierRecon.BankLines(feed, new HashSet<string>(StringComparer.Ordinal), [], docs)
            .ToDictionary(l => l.MovementId, StringComparer.Ordinal);

        lines["water"].Candidates.Select(d => d.Id).Should().BeEquivalentTo(["open", "other"]);
        lines["rest"].Candidates.Select(d => d.Id).Should().Equal("partial");
        lines["missing"].Candidates.Should().BeEmpty();
        lines["in"].Should().Match<SupplierBankLine>(l => l.Kind == SupplierBankLineKind.Incoming && l.Candidates.Count == 0);

        var vm = new SupplierReconVm(2026, null, null, null, [], [], [.. lines.Values], [], new HashSet<int>());
        vm.MissingInvoices.Should().Be(1);
        var refunded = vm with
        {
            CampRefunds = new Dictionary<string, FinanceCampRefund>(StringComparer.Ordinal)
            {
                ["missing"] = new(Guid.NewGuid(), "Camp"),
            },
        };
        refunded.MissingInvoices.Should().Be(0);
        vm.ToReview.Should().HaveCount(4);
    }
}
