using Humans.Base.Configuration;

namespace Humans.LLMs;

internal static class AnthropicCredentials
{
    internal static readonly CredentialSetup ApiKey = new()
    {
        Name = "Anthropic API key",
        CreateAt = "[Claude Console](https://platform.claude.com) → **API keys** → **Create key**.",
        PermissionsNote = "Anthropic keys have no per-call scopes. The key must be scoped to **one workspace**, not the organization: "
            + "Humans sends no workspace header, and an organization-scoped key is refused on every call. "
            + "Humans calls Messages (streaming) and token counting only.",
        Steps =
        [
            "Sign in to the Claude Console as an organization admin.",
            "Name the key, e.g. `humans-production`.",
            "Scope: the workspace Humans uses, not Organization.",
            "Linked account: a service account if offered, so the key outlives the person who made it.",
            "Expiry: it cannot be changed later, and an expired key refuses every call. Put the date in the calendar.",
            "Copy the key at once. The Console shows it once.",
            "Check the organization has credit: with none, calls fail and `/LLMs` flags it.",
        ],
        Environments = "Without a key the assistant and the survey wording check are off. Which environments carry one is not verified.",
        Verify = "No button tests the key: `/health` only checks that Anthropic is reachable. "
            + "It is proven by a real call: ask the in-app assistant a question, then `/LLMs` (Board or Admin) shows the call or the problem.",
        Unverified =
        [
            "The Console's field labels in the create-key dialog.",
            "That the workspace may call every model family an admin can pick on `/LLMs`.",
        ],
    };

    internal static readonly CredentialSetup AdminApiKey = new()
    {
        Name = "Anthropic admin API key",
        CreateAt = "[Claude Console](https://platform.claude.com) → **Settings** → **Admin keys** → **Create admin key**.",
        PermissionsNote = "Admin keys have no scopes: this key can also manage the organization's members, workspaces and API keys. "
            + "Humans only reads what the organization spent (`GET /v1/organizations/analytics/cost`), for the credit figure on `/LLMs`.",
        Steps =
        [
            "Sign in to the Claude Console as an organization admin. An individual account cannot make admin keys: set up an organization first.",
            "Make a key for Humans alone, e.g. `humans-production-cost`, so it can be revoked without touching anything else.",
            "Expiry: an expired key leaves `/LLMs` without the credit figure. Put the date in the calendar.",
            "Copy the key at once. The Console shows it once.",
        ],
        Environments = "Optional. Without it `/LLMs` shows no credit figure; model calls are unaffected. Which environments carry one is not verified.",
        Verify = "Open `/LLMs` (Board or Admin): the first tile shows the spend, or the reason Anthropic gave.",
        Unverified =
        [
            "The Console's menu path and field labels for admin keys.",
            "That the organization may use the cost analytics beta (`analytics-usage-cost-2026-08-24`).",
        ],
    };
}
