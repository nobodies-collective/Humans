using AwesomeAssertions;
using Humans.Backdoor.Domain;
using Humans.Backdoor.OAuth;
using Humans.Backdoor.Tests.Mcp;
using NodaTime;
using NodaTime.Testing;
using OpenIddict.Abstractions;

namespace Humans.Backdoor.Tests.OAuth;

public sealed class BackdoorOAuthConnectionStoreTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 25, 12, 0);

    private readonly InMemoryOAuthRepository _repository = new();

    /// <summary>A connection without a token cannot be renewed, so the page must stop listing it as connected.</summary>
    [HumansFact]
    public async Task PruneAsync_NoTokenLeft_DropsConnection()
    {
        var live = await ConnectAsync(Now - Duration.FromDays(20));
        await _repository.AddTokenAsync(new BackdoorOAuthToken { Id = Guid.NewGuid(), ConnectionId = live });
        await ConnectAsync(Now - Duration.FromDays(31));
        var justApproved = await ConnectAsync(Now - Duration.FromMinutes(1));

        await new BackdoorOAuthConnectionStore(_repository, new FakeClock(Now))
            .PruneAsync((Now - Duration.FromDays(1)).ToDateTimeOffset(), CancellationToken.None);

        (await _repository.GetConnectionsAsync()).Select(c => c.Id).Should().BeEquivalentTo([live, justApproved]);
    }

    private async Task<Guid> ConnectAsync(Instant at)
    {
        var id = Guid.NewGuid();
        await _repository.AddConnectionAsync(new BackdoorOAuthConnection
        {
            Id = id,
            UserId = Guid.NewGuid(),
            CreatedAt = at,
            Status = OpenIddictConstants.Statuses.Valid,
            Type = OpenIddictConstants.AuthorizationTypes.Permanent, // what BackdoorConnectionService makes
        });
        return id;
    }
}
