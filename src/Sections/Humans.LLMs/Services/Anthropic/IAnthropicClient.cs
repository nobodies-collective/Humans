using Humans.LLMs.Contracts;
using NodaTime;

namespace Humans.LLMs.Services.Anthropic;

/// <summary>The raw provider client. Sections call <see cref="ILLMsService"/>, which logs every call.</summary>
internal interface IAnthropicClient
{
    IAsyncEnumerable<LLMStreamEvent> StreamAsync(LLMRequest request, CancellationToken cancellationToken = default);

    Task<int> CountTokensAsync(string model, string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// What Anthropic billed the whole organization from <paramref name="since"/> until now, before credits. Needs the
    /// admin key. Never throws for a provider failure: <see cref="LLMCost.Error"/> says why.
    /// </summary>
    Task<LLMCost> GetCostAsync(Instant since, CancellationToken cancellationToken = default);
}

/// <summary>
/// <c>Usd</c> is null while Anthropic has no figures for the period, and on an error. <c>DataTo</c> is where its
/// figures end: they run hours behind. <c>Error</c> is a short code, never the provider's message.
/// </summary>
internal sealed record LLMCost(decimal? Usd, Instant? DataTo, string? Error = null)
{
    /// <summary>The <c>Error</c> when no <c>Anthropic:AdminApiKey</c> is set, so nothing was asked.</summary>
    public const string NoAdminKey = "no_admin_key";
}
