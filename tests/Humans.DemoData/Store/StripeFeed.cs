using Humans.DemoData.Host;
using Humans.DemoData.Telling;

namespace Humans.DemoData.Store;

/// <summary>Holded reads the Store's Stripe account itself, a line for whatever moves on it.</summary>
internal static class StripeFeed
{
    public static async Task CatchUpAsync(World world)
    {
        var (movements, _) = await world.Outside<PretendStripe>().StatementAsync(PretendStripe.Store);
        await world.Outside<PretendHolded>().WriteAsync(books =>
        {
            // Money that is only set aside doesn't move.
            foreach (var movement in movements.Where(m => m.Currency is "eur" && m.Category is not ("payout_minimum_balance_hold" or "payout_minimum_balance_release") && books.FedByStripe.Add(m.Id)))
            {
                if (movement.At < world.At(-365, default) && string.Equals(movement.Email, StorePlans.NotInHolded, StringComparison.Ordinal))
                    continue;
                // The app ties what barrios paid to their invoices; the bookkeeper does the rest.
                books.Feed(PretendHolded.StoreTill, movement.At, movement.Amount / 100m, movement.Text ?? "", isMatched: movement.Type is not ("charge" or "refund"));
                if (movement.Fee != 0)
                    books.Feed(PretendHolded.StoreTill, movement.At, -movement.Fee / 100m, "Stripe fee", isMatched: true);
            }
        });
    }
}
