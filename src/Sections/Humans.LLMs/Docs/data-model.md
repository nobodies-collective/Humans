<!-- freshness:triggers
  src/Sections/Humans.LLMs/Domain/**
  src/Sections/Humans.LLMs/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The table LLMs owns and what its fields mean: review when the entity or its EF configuration changes.
-->

# LLMs data model

The rules are in [LLMs.md](LLMs.md).

## LLMCall

One call to a language model.

**Table:** `llm_calls`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Caller | string (100) | The calling feature |
| Model | string (100) | The exact model used |
| StartedAt | Instant | |
| DurationMs | int | |
| InputTokens | int | |
| OutputTokens | int | |
| CacheReadTokens | int | |
| CacheCreationTokens | int | |
| Outcome | LLMCallOutcome | Stored as string (16) |
| Error | string (200)? | The provider's error type or the exception's type name |

**Indexes:** `StartedAt`.

## LLMCallOutcome

| Value | Description |
|-------|-------------|
| Succeeded | The model answered |
| Refused | The model declined to answer |
| OutOfCredit | Anthropic refused the call for billing |
| Failed | Any other provider or network failure |
| Interrupted | The caller stopped reading before the end |
