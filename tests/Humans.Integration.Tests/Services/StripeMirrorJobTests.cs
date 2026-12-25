using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Humans.Base.Authorization;
using Humans.Integration.Tests.Infrastructure;
using Humans.Stripe.Data;
using Humans.Stripe.Domain;
using Humans.Stripe.Jobs;
using Humans.Stripe.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Stripe;
using Xunit;

namespace Humans.Integration.Tests.Services;

/// <summary>The nightly copy of each Stripe account into Postgres, with Stripe answered at the HTTP edge.</summary>
public sealed class StripeMirrorJobTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string Tickets = "acct_tickets";
    private const string Store = "acct_store";

    private readonly FakeStripeAccounts _stripe = new();

    protected override HumansWebApplicationFactory CreateFactory(string connectionString) => new MirrorFactory(connectionString, _stripe);

    [HumansFact]
    public async Task Sync_RunAgain_FollowsStripe()
    {
        _stripe[Tickets] = new([("txn_1", 100), ("txn_2", 200)], [("po_1", 250, "paid")], 50);
        await RunAsync();
        (await CopyAsync(Tickets)).Should().Be("txn_1=100 txn_2=200 | po_1=250 paid | 50");

        await RunAsync();
        (await CopyAsync(Tickets)).Should().Be("txn_1=100 txn_2=200 | po_1=250 paid | 50", "nothing changed in Stripe");

        _stripe[Tickets] = new([("txn_2", 200), ("txn_3", 300)], [("po_1", 250, "failed")], 550);
        await RunAsync();
        (await CopyAsync(Tickets)).Should().Be("txn_2=200 txn_3=300 | po_1=250 failed | 550");
    }

    [HumansFact]
    public async Task Sync_AccountStopsHalfway_KeepsItsLastCopy()
    {
        _stripe[Tickets] = new([("txn_1", 100)], [("po_1", 90, "paid")], 10);
        _stripe[Store] = new([("txn_9", 900)], [], 900);
        await RunAsync();

        _stripe[Tickets] = new([("txn_1", 100), ("txn_2", 200)], [("po_1", 90, "paid")], 210) { PayoutsFail = true };
        _stripe[Store] = new([("txn_9", 900), ("txn_10", 50)], [], 950);
        await FluentActions.Awaiting(RunAsync).Should().ThrowAsync<InvalidOperationException>("Cron must show the run red");

        (await CopyAsync(Tickets)).Should().Be("txn_1=100 | po_1=90 paid | 10");
        (await CopyAsync(Store)).Should().Be("txn_10=50 txn_9=900 |  | 950");
        (await StatusAsync(Tickets), await StatusAsync(Store)).Should().Be((StripeSyncStatus.Error, StripeSyncStatus.Idle));

        _stripe[Tickets].PayoutsFail = false;
        await RunAsync();
        (await CopyAsync(Tickets)).Should().Be("txn_1=100 txn_2=200 | po_1=90 paid | 210");
        (await StatusAsync(Tickets)).Should().Be(StripeSyncStatus.Idle);
    }

    [HumansFact]
    public async Task Sync_DatabaseRefusesOneRow_KeepsWholeCopy()
    {
        _stripe[Tickets] = new([("txn_1", 100)], [("po_1", 90, "paid")], 10);
        await RunAsync();

        _stripe[Tickets] = new([("txn_1", 100), ("txn_2", 200)], [("po_" + new string('x', 64), 90, "paid")], 210);
        await FluentActions.Awaiting(RunAsync).Should().ThrowAsync<InvalidOperationException>();

        (await CopyAsync(Tickets)).Should().Be("txn_1=100 | po_1=90 paid | 10");
    }

    private Task RunAsync() => InScopeAsync(async sp =>
    {
        using var _ = sp.GetRequiredService<ISystemCallerScope>().Enter(nameof(StripeMirrorSyncJob));
        await sp.GetRequiredService<StripeMirrorSyncJob>().ExecuteAsync(TestContext.Current.CancellationToken);
        return true;
    });

    /// <summary>The account's stored transactions, payouts and balance, in one line.</summary>
    private Task<string> CopyAsync(string account) => InScopeAsync(async sp =>
    {
        var repository = sp.GetRequiredService<IStripeMirrorRepository>();
        var transactions = (await repository.GetTransactionsAsync()).Where(t => string.Equals(t.AccountId, account, StringComparison.Ordinal))
            .Select(t => $"{t.Id}={t.Net}").Order(StringComparer.Ordinal);
        var payouts = (await repository.GetPayoutsAsync()).Where(p => string.Equals(p.AccountId, account, StringComparison.Ordinal))
            .Select(p => $"{p.Id}={p.Amount} {p.Status}").Order(StringComparer.Ordinal);
        var balance = (await repository.GetBalancesAsync()).Where(b => string.Equals(b.AccountId, account, StringComparison.Ordinal)).Select(b => b.Available);
        return $"{string.Join(' ', transactions)} | {string.Join(' ', payouts)} | {string.Join(' ', balance)}";
    });

    private Task<StripeSyncStatus> StatusAsync(string account) => InScopeAsync(async sp =>
        (await sp.GetRequiredService<IStripeMirrorRepository>().GetSyncStatesAsync()).Single(s => string.Equals(s.AccountId, account, StringComparison.Ordinal)).SyncStatus);

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    private sealed class MirrorFactory(string connectionString, FakeStripeAccounts stripe) : HumansWebApplicationFactory(connectionString)
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<global::Stripe.IHttpClient>(new SystemNetHttpClient(new HttpClient(stripe), maxNetworkRetries: 0));
                services.PostConfigure<StripeMirrorOptions>(o => o.Accounts =
                [
                    new() { Name = "Tickets", Id = Tickets, ApiKey = "rk_test_fake" },
                    new() { Name = "Store", Id = Store, ApiKey = "rk_test_fake" },
                ]);
            });
        }
    }
}

/// <summary>What one Stripe account holds.</summary>
internal sealed record FakeStripeAccount(
    IReadOnlyList<(string Id, long Net)> Transactions, IReadOnlyList<(string Id, long Amount, string Status)> Payouts, long Available)
{
    /// <summary>Its payouts answer with a 500, after its transactions were read.</summary>
    public bool PayoutsFail { get; set; }
}

/// <summary>Several accounts behind one organization key, told apart by the <c>Stripe-Context</c> header.</summary>
internal sealed class FakeStripeAccounts : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, FakeStripeAccount> _accounts = new(StringComparer.Ordinal);

    public FakeStripeAccount this[string id]
    {
        get => _accounts.GetOrAdd(id, _ => new([], [], 0));
        set => _accounts[id] = value;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var account = this[request.Headers.GetValues("Stripe-Context").Single()];
        var ofPayout = QueryHelpers.ParseQuery(request.RequestUri!.Query).ContainsKey("payout");
        var body = request.RequestUri.AbsolutePath switch
        {
            "/v1/balance_transactions" => List(ofPayout ? [] : account.Transactions.Select(t => new JsonObject
            {
                ["id"] = t.Id,
                ["object"] = "balance_transaction",
                ["type"] = "charge",
                ["reporting_category"] = "charge",
                ["status"] = "available",
                ["currency"] = "eur",
                ["amount"] = t.Net,
                ["fee"] = 0,
                ["net"] = t.Net,
                ["created"] = 1_780_000_000,
                ["available_on"] = 1_780_100_000,
            })),
            "/v1/payouts" when !account.PayoutsFail => List(account.Payouts.Select(p => new JsonObject
            {
                ["id"] = p.Id,
                ["object"] = "payout",
                ["amount"] = p.Amount,
                ["currency"] = "eur",
                ["status"] = p.Status,
                ["automatic"] = true,
                ["created"] = 1_780_200_000,
                ["arrival_date"] = 1_780_300_000,
            })),
            "/v1/balance" => new JsonObject
            {
                ["object"] = "balance",
                ["available"] = new JsonArray(new JsonObject { ["currency"] = "eur", ["amount"] = account.Available }),
                ["pending"] = new JsonArray(),
            },
            "/v1/payouts" => null,
            var path => throw new InvalidOperationException($"FakeStripeAccounts has no answer for {path}."),
        };
        return Task.FromResult(new HttpResponseMessage(body is null ? HttpStatusCode.InternalServerError : HttpStatusCode.OK)
        {
            Content = new StringContent(
                (body ?? new JsonObject { ["error"] = new JsonObject { ["type"] = "api_error" } }).ToJsonString(), Encoding.UTF8, "application/json"),
        });
    }

    private static JsonObject List(IEnumerable<JsonObject> data) => new()
    {
        ["object"] = "list",
        ["url"] = "/v1/list",
        ["has_more"] = false,
        ["data"] = new JsonArray([.. data]),
    };
}
