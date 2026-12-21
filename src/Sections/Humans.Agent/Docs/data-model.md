<!-- freshness:triggers
  src/Sections/Humans.Agent/Domain/**
  src/Sections/Humans.Agent/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Agent owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Agent data model

The rules are in [Agent.md](Agent.md).

## AgentConversation

**Table:** `agent_conversations`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | Users.User (scalar only) |
| Locale | string (16) | The member's language when the conversation started |
| StartedAt | Instant | |
| LastMessageAt | Instant | The retention period counts from here |
| MessageCount | int | |

**Indexes:** `UserId`, `LastMessageAt`.

**Aggregate-local navs:** `AgentConversation.Messages`.

## AgentMessage

**Table:** `agent_messages`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ConversationId | Guid | FK → AgentConversation (`OnDelete: Cascade`) |
| Role | AgentRole | `User`, `Assistant` or `Tool`; stored as string (16) |
| Content | string | Markdown; empty on a turn that did not end in an answer |
| FetchedDocs | string[] | jsonb; what the turn looked up, handoffs included |
| Outcome | string (256)? | Null means answered; otherwise `limit_reached`, `distress_reply` or `failed`. Old rows may hold `rate_limited`, `self_harm_signal` or `error` |
| HandedOffToFeedbackId | Guid? | Old rows only; points at nothing |
| PromptTokens | int | Input, cache writes included |
| OutputTokens | int | |
| CachedTokens | int | Read from the provider's cache |
| Model | string (64) | Empty when no model was called |
| DurationMs | int | |
| CreatedAt | Instant | |

**Indexes:** `ConversationId`, `CreatedAt`, `Outcome`, `HandedOffToFeedbackId`.

## AgentSettings

One row, `Id` = 1, kept to one by `ck_agent_settings_singleton`.

**Table:** `agent_settings`

| Property | Type | Notes |
|----------|------|-------|
| Id | int | PK |
| Enabled | bool | Starts off |
| DailyMessageCap | int | Questions per member per UTC day |
| HourlyMessageCap | int | Questions per member per clock hour |
| DailyTokenCap | int | Tokens per member per UTC day |
| RetentionDays | int | |
| UpdatedAt | Instant | |
