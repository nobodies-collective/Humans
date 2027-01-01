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

**Out of scope.** What is asked and who may ask. The Assistant (Agent), the survey wording check (Surveys) and the weekly name check (Consent) each decide that.

## Invariants

- **LLMs-1.** Every section reaches a language model only through LLMs.
- **LLMs-3.** The record of a call holds no question, no answer and nothing about a member.

### What is sent to Anthropic

| Caller | Sends |
|---|---|
| Agent | The Assistant's instructions, the conversation, and the member's context and lookups: see [Agent-16 to Agent-18](../../Humans.Agent/Docs/Agent.md#personal-data) |
| Consent | New and changed legal names of active people, numbered, once a week after an Admin starts the first run. No user ids, no hold list, no reviewer notes: see [Consent-43](../../Humans.Consent/Docs/Consent.md#invariants) |
| Surveys | One survey draft in its default language, and its audience as counts and facts: recipients, teams, how many people read named answers and how many of those coordinate recipients, and languages. No names, no user ids, no answers |

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board, Admin | See `/LLMs`: the credit left this month, calls and tokens per caller and per day, failed calls, the credit warning and the default model |
| Admin | Choose the default family and effort; set the monthly credit and the day it starts again |

## Concepts

- **Caller**: the feature that makes a call, such as `Agent`.
- **Outcome**: Succeeded, Refused (the model declined to answer), Out of credit, Failed, or Interrupted (the caller stopped reading).
- **Family**: a line of models, such as Sonnet or Opus. Each family has one current model.
- **Effort**: how much the model thinks before it answers, from `low` to `max`.

## Triggers

None.

## Architecture

**Owning services:** `LLMsService` (calls, the record, the default, the credit left), `AnthropicClient` (the only code that uses Anthropic's library), `LLMModelCatalog` (models and prices)
**Owned tables:** `llm_calls`
**Caching:** none.

| Public interface | For |
|---|---|
| `ILLMsService` | Agent, Consent and Surveys: ask the model, count tokens, look up a price |

What the code does on purpose, and a change could easily break:

- **Anthropic has no way to ask for the balance.** Out of credit is known only from a refused call: HTTP 402, `billing_error`, or a 400 that says the balance is too low.
- **Credit left is worked out, not read.** It is the monthly credit an Admin entered, minus what Anthropic says the whole organization spent since the last reset day (UTC). That spend needs the admin key and runs hours behind. When it cannot be read, the page says why and shows no figure.
- **A provider failure is not an exception.** The stream ends with an event that says why; only the caller's own cancellation is thrown.
- **A new model or price is a code change** in `LLMModelCatalog`. An unknown model is priced as Sonnet 4.6, so cost figures are estimates.
- **An effort level the model does not accept is adjusted or dropped, never sent.**
- **Counting tokens is not recorded**, because it is free.
- **If the record cannot be saved, the caller still gets the answer** and the failure is logged.

## Reference

- [Data model](data-model.md): table and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
