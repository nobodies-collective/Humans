<!-- freshness:triggers
  src/Sections/Humans.Backdoor/Domain/**
  src/Sections/Humans.Backdoor/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Backdoor owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Backdoor data model

The rules are in [Backdoor.md](Backdoor.md).

## BackdoorApiKey

**Table:** `backdoor_api_keys`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | Owner; Users.User (scalar only) |
| KeyHash | string (64) | SHA-256 of the key, lowercase hex |
| DisplayPrefix | string (16) | First 12 characters of the key, so people can tell keys apart |
| Label | string (100) | What the key is for |
| CreatedAt | Instant | |
| CreatedByUserId | Guid? | Owner or Admin; null after their erasure |
| LastUsedAt | Instant? | Last successful call |
| ExpiresAt | Instant? | Null for a key made as Admin or Board |
| RevokedAt | Instant? | Null means not revoked |
| RevokedByUserId | Guid? | Null after their erasure |

**Constraints:** unique on `KeyHash`.

**Indexes:** `UserId`.

## BackdoorOAuthConnection

One person's Allow for one app; OpenIddict's authorization.

**Table:** `backdoor_oauth_connections`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | Users.User (scalar only) |
| ClientId | string (100) | The app's metadata address, or `humans-claude` |
| Status | string (50) | `valid` or `revoked` |
| Type | string (50) | `permanent` for an approval; `ad-hoc` for OpenIddict's own |
| Scopes | string (500) | Separated by spaces; only `offline_access` is granted |
| CreatedAt | Instant | |
| Properties | string? | OpenIddict's extras, JSON |

**Indexes:** `UserId`.

## BackdoorOAuthToken

Codes, access tokens and refresh tokens of a connection.

**Table:** `backdoor_oauth_tokens`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ConnectionId | Guid? | FK to `backdoor_oauth_connections`, cascade |
| ClientId | string? | As on the connection |
| UserId | Guid? | Users.User (scalar only) |
| Type | string | OpenIddict's token type |
| Status | string | `valid`, `inactive`, `redeemed`, `rejected` or `revoked` |
| CreatedAt, ExpiresAt, RedeemedAt | Instant? | |
| ReferenceId | string? | Only for reference tokens |
| Payload | string? | The protected token, only for reference tokens |
| Properties | string? | OpenIddict's extras, JSON |

**Constraints:** unique on `ReferenceId`.

**Indexes:** `UserId`.
