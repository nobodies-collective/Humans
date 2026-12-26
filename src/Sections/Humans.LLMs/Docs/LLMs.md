<!-- freshness:triggers
  src/Sections/Humans.LLMs/**
-->
<!-- freshness:flag-on-change
  The caller register (who sends what to Anthropic), the call log's no-prompt rule, and how out-of-credit is detected.
-->

# LLMs

## Purpose

LLMs is the one door from Humans to a language model, today Anthropic's Claude. Other sections ask through it, and it keeps a record of every call.

**What good looks like.** Board and Admin can see on one page which part of Humans uses the model, how much, and whether something is failing. When the credit runs out, somebody knows the same day. An Admin changes the model for everyone in one place.

**Deliberate choices.** The record says who called, how much and how it ended, and never what was asked or answered. What each section may send is written down here, so anyone can check it. The default is a family of models, not one exact model, so Humans moves along when Anthropic releases a new one. Prices and models are a list in the code, because Anthropic publishes none that a program can read.

**Out of scope.** What is asked and who may ask: the Assistant (Agent) and the wording check for surveys (Surveys) and the weekly name check (Consent) decide that themselves.

## Invariants

- **LLMs-2.** Every call to a language model is recorded with its section, model, tokens and outcome, even if it stops before the full answer arrives.
- **LLMs-3.** The record of a language model call never holds the question, the answer, an error message or anything about a member.
- **LLMs-4.** Nothing is sent to Anthropic that is not described under *What is sent to Anthropic*.
- **LLMs-5.** When Anthropic refuses a call for lack of credit, Humans shows a warning until the model answers a call again.
- **LLMs-6.** Only a family and effort level from the model list can become the default.
- **LLMs-7.** Call records are kept for 90 days.

### What is sent to Anthropic

| Caller | Sends |
|---|---|
| Agent | The Assistant's instructions, the conversation, and the member's context and lookups: see [Agent-16 to Agent-18 and Agent-25](../../Humans.Agent/Docs/Agent.md#personal-data) |
| Consent | New and changed legal names of active people, numbered, once a week after an Admin starts the first run. No user ids, no hold list, no reviewer notes: see [Consent-27](../../Humans.Consent/Docs/Consent.md#the-consent-admins-review) |
| Surveys | One survey draft in its default language, and its audience as counts and facts: recipients, teams, how many people read named answers and how many of those coordinate recipients, and languages. No names, no user ids, no answers |

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board, Admin | See `/LLMs`: calls and tokens per caller and per day, failed calls, the credit warning and the default model |
| Admin | Choose the default family and effort |

## Negative Access Rules

- The Board **cannot** change the default model.
- Nobody but Board and Admin **can** see `/LLMs`.

## Concepts

- **Caller**: the feature that makes a call, such as `Agent`.
- **Outcome**: Succeeded, Refused (the model declined to answer), Out of credit, Failed, or Interrupted (the caller stopped reading).
- **Family**: a line of models, such as Sonnet or Opus. Each family has one current model.
- **Effort**: how much the model thinks before it answers, from `low` to `max`.

## Triggers

- **Changing the default language model** writes an audit entry with the old and the new choice.
- **Running out of Anthropic credit** logs an error.
- **Running out of Anthropic credit** turns the Anthropic health check red.
- **Every day at 03:55 UTC** old call records are deleted.

## Architecture

**Owning services:** `LLMsService` (calls, the record, the default), `AnthropicClient` (the only code that uses Anthropic's library), `LLMModelCatalog` (models and prices)
**Owned tables:** `llm_calls`
**Caching:** none.

| Public interface | For |
|---|---|
| `ILLMsService` | Agent, Consent and Surveys: ask the model, count tokens, look up a price |

What the code does on purpose, and a change could easily break:

- **Anthropic has no way to ask for the balance.** Out of credit is known only from a refused call: HTTP 402, `billing_error`, or a 400 that says the balance is too low.
- **A provider failure is not an exception.** The stream ends with an event that says why; only the caller's own cancellation is thrown.
- **A new model or price is a code change** in `LLMModelCatalog`. An unknown model is priced as Sonnet 4.6, so cost figures are estimates.
- **An effort level the model does not accept is adjusted or dropped, never sent.**
- **Counting tokens is not recorded**, because it is free.
- **If the record cannot be saved, the caller still gets the answer** and the failure is logged.

## Reference

- [Data model](data-model.md): table and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
