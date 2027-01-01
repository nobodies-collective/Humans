using System.Globalization;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Finance.Contracts;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Finance;

/// <summary>
/// People get their money: the treasurer makes a file for the bank, uploads it there, and a day later the app finds the
/// transfers among the bank's lines. Some of it goes wrong.
/// </summary>
internal static class PayoutScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        .. PayoutPlans.All.SelectMany(Told),
        new(-90, "The bookkeeper adds people in Holded by hand", MeetByHandAsync),
        new(-88, "The treasurer says who somebody in Holded is", BindAsync),
        // The app waits three nights for the date, and then goes on without the line.
        new(-79, "The bank sends a line without a date", world => world.Outside<PretendHolded>().WriteAsync(books =>
        {
            books.Statement(PretendHolded.Bank, world.Today, -1.20m, "COMISION TRANSFERENCIA").IsUndated = true;
        })),
        new(-76, "The bookkeeper tidies up people in Holded", ConfuseAsync) { Time = new LocalTime(17, 0) },
        // Still owed for a train ticket, so it waits for the treasurer to confirm.
        new(-71, "Somebody changes where they are paid", ChangeIbanAsync) { Time = new LocalTime(20, 0) },
    ];

    private static IEnumerable<Scene> Told(PayoutPlan plan)
    {
        yield return new Scene(plan.Day, "The treasurer pays people back", world => PayAsync(world, plan)) { Time = new LocalTime(22, 30) };
        if (plan.Bank is BankAnswer.Silent)
            yield break;
        if (plan.Bank is not BankAnswer.Refused)
            yield return new Scene(plan.Day + 1, "The bank made the transfers", world => AnswerAsync(world, plan)) { Time = new LocalTime(12, 0) };
        if (!plan.IsUnbooked)
            yield return new Scene(plan.Day + 1, "The treasurer goes through the transfers", world => SettleAsync(world, plan)) { Time = new LocalTime(21, 30) };
    }

    private static async Task PayAsync(World world, PayoutPlan plan)
    {
        await world.RunJobAsync("holded-sync");
        await AsTreasurerAsync(world, async services =>
        {
            var accounts = (await services.GetRequiredService<IFinanceService>().ListCreditorAccountsAsync()).Accounts;
            var admin = services.GetRequiredService<IFinanceAdminService>();
            var owed = plan.To.Select(who =>
            {
                var account = accounts.SingleOrDefault(a => a.Bindings.Any(b => b.UserId == world.Cast[who].Id));
                World.Require(account is { NotPayableReason: null }, $"{who} can't be paid: {account?.NotPayableReason ?? "no account in Holded."}");
                return new SepaPayoutSelection(account!.SupplierAccountNum, account.OwedToMember);
            }).ToList();
            var file = await admin.GenerateSepaPayoutAsync(owed, admin.GetSepaPayoutSettings().MaxPerTransfer);
            World.Require(file.Succeeded, $"The app made no payout file: {file.ErrorMessage}");
        });
        world.Cast.Add(KeyOf(plan), (await TransfersAsync(world)).MaxBy(t => t.GeneratedAt)!.FileId);
    }

    private static async Task AnswerAsync(World world, PayoutPlan plan)
    {
        var transfers = await TransfersAsync(world, plan);
        await world.Outside<PretendHolded>().WriteAsync(books =>
        {
            if (plan.Bank is BankAnswer.Together)
            {
                books.Statement(PretendHolded.Bank, world.Today, -transfers.Sum(t => t.Amount), "REMESA TRANSFERENCIAS SEPA");
                return;
            }

            foreach (var transfer in transfers)
            {
                var name = string.Create(CultureInfo.InvariantCulture, $"TRANSF. {transfer.SupplierAccountNum} - NCA - {transfer.CreditorName}");
                var (amount, text) = AnswerTo(world, plan, transfer) switch
                {
                    BankAnswer.Named => (transfer.Amount, name),
                    BankAnswer.Unnamed => (transfer.Amount, "TRANSFERENCIA SEPA"),
                    BankAnswer.LessFee => (transfer.Amount - 1m, name),
                    _ => (0m, ""),
                };
                if (amount != 0)
                    books.Statement(PretendHolded.Bank, world.Today, -amount, text);
            }
        });

        await world.RunJobAsync("sepa-bank-booking");
    }

    private static async Task SettleAsync(World world, PayoutPlan plan)
    {
        var transfers = await TransfersAsync(world, plan);
        var named = transfers.Where(t => t.CanBook && t.CandidateMatchedByText).ToList();
        var holded = world.Outside<PretendHolded>();
        holded.IsMatchingDown = plan.IsHalfMatched;
        await AsTreasurerAsync(world, async services =>
        {
            var admin = services.GetRequiredService<IFinanceAdminService>();
            var treasurer = world.Cast[NamedPeople.Treasurer].Id;
            var file = world.Cast.Id(KeyOf(plan));
            switch (plan.Bank)
            {
                case BankAnswer.Named:
                    foreach (var transfer in named)
                        Accepted(await admin.BookSepaTransferAsync(transfer.TransferId, transfer.CandidateBankMovementId!, treasurer));
                    break;
                case BankAnswer.Refused:
                    Accepted(await admin.CancelSepaFileAsync(file));
                    break;
                case BankAnswer.Together:
                    Accepted(await admin.BookSepaFileAsync(file, transfers[0].BatchLine!.MovementId, treasurer));
                    break;
                case BankAnswer.Unnamed:
                    Accepted(await admin.BookSepaFileMatchesAsync(file, treasurer));
                    break;
            }

            foreach (var stopped in transfers.Where(t => AnswerTo(world, plan, t) is BankAnswer.Stopped))
                Accepted(await admin.WithdrawSepaTransferAsync(stopped.TransferId));
        });
        holded.IsMatchingDown = false;
        if (plan.IsHalfMatched)
            await holded.WriteAsync(books =>
                books.BankLines.Single(l => string.Equals(l.Id, named[0].CandidateBankMovementId, StringComparison.Ordinal)).Status = "partial");
    }

    /// <summary>Two people the bookkeeper paid back outside the app. The app only sees accounts it doesn't know.</summary>
    private static Task MeetByHandAsync(World world) => world.Outside<PretendHolded>().WriteAsync(books =>
    {
        foreach (var (who, what, amount) in new[] { (NamedPeople.FormerOrganiser, "Llaves del trastero", 24m), (NamedPeople.Twice, "Billete de tren", 38.60m) })
        {
            var contact = books.Meet(LegalNameOf(who), isMember: true);
            books.Approve(books.Draft(contact, world.Today, what, number: null, [new HoldedBooks.BillRow(what, amount, BookkeepingPlans.Rent)]), world.Now);
        }
    });

    private static async Task BindAsync(World world)
    {
        await world.RunJobAsync("holded-sync");
        await AsTreasurerAsync(world, async services =>
        {
            var account = (await services.GetRequiredService<IFinanceService>().ListCreditorAccountsAsync()).Accounts
                .Single(a => string.Equals(a.Name, LegalNameOf(NamedPeople.Twice), StringComparison.Ordinal)).SupplierAccountNum;
            var bound = await services.GetRequiredService<IFinanceAdminService>().SetCreditorContactAsync(world.Cast[NamedPeople.Twice].Id, account);
            World.Require(bound.ErrorMessage is null, $"The app would not say who has account {account}: {bound.ErrorMessage}");
        });
    }

    /// <summary>One got a second account, one has none any more, one was paid twice, and one claim is in the books twice.</summary>
    private static Task ConfuseAsync(World world) => world.Outside<PretendHolded>().WriteAsync(books =>
    {
        var moved = ContactOf("welfare-lead");
        moved.Account = books.Open(books.Chart.Where(a => a.Number / 1000000 == 41).Max(a => a.Number) + 1, moved.Name).Number;
        books.Move(world.Today.PlusDays(-3), ContactOf("production-lead").Account!.Value, PretendHolded.Bank.Account, 52.35m, "Gasolina, pagado a mano");

        var stamps = ContactOf("gate-lead");
        var known = books.Bills.Last(b => string.Equals(b.ContactId, stamps.Id, StringComparison.Ordinal));
        books.Approve(books.Draft(stamps, world.Today, known.Text, number: null, [.. known.Rows], known.Notes), world.Now);

        ContactOf("gate-second").Account = null;

        HoldedBooks.Contact ContactOf(string who) => books.Contacts.Single(c => string.Equals(c.Name, LegalNameOf(who), StringComparison.Ordinal));
    });

    private static Task ChangeIbanAsync(World world)
    {
        var member = world.Cast["consent-lead"];
        return world.AsAsync(member, async services => World.Require(
            // An example from a bank's manual, like the others.
            await services.GetRequiredService<IFinanceWrite>().SetIbanAsync(member.Id, "BE68539007547034"),
            "The app would not take the new IBAN."));
    }

    private static string LegalNameOf(string who)
    {
        var person = NamedPeople.All.Single(p => string.Equals(p.Role, who, StringComparison.Ordinal));
        return $"{person.First} {person.Last}";
    }

    private static BankAnswer AnswerTo(World world, PayoutPlan plan, SepaPayoutTransferRow transfer) =>
        plan.But.GetValueOrDefault(plan.To.Single(who => world.Cast[who].Id == transfer.UserId), plan.Bank);

    private static async Task<List<SepaPayoutTransferRow>> TransfersAsync(World world, PayoutPlan plan) =>
        [.. (await TransfersAsync(world)).Where(t => t.FileId == world.Cast.Id(KeyOf(plan)))];

    private static Task<IReadOnlyList<SepaPayoutTransferRow>> TransfersAsync(World world) =>
        world.AsAsync(world.Cast[NamedPeople.Treasurer], async services => (await services.GetRequiredService<IFinanceAdminService>().GetSepaPayoutsAsync()).Rows);

    private static string KeyOf(PayoutPlan plan) => string.Create(CultureInfo.InvariantCulture, $"payout:{plan.Day}");

    private static void Accepted(SepaBookingResult result) => World.Require(result.Succeeded, $"The app would not do it: {result.Message}");

    private static Task AsTreasurerAsync(World world, Func<IServiceProvider, Task> act) => world.AsAsync(world.Cast[NamedPeople.Treasurer], act);
}
