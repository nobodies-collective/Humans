<!-- freshness:triggers
  src/Sections/Humans.Agent/**
  src/Humans.Base/Services/GitHubCommunityFaqContentSource.cs
  src/Humans.Base/Configuration/CommunityFaqSettings.cs
  src/Sections/Humans.Backdoor/Controllers/BackdoorAgentController.cs
-->
<!-- freshness:flag-on-change
  Agent conversation/message/settings invariants, the preload corpus + the tool surface (fetch_section_doc / fetch_feature_spec / fetch_community_faq / handoff / get_audit_history), the Community FAQ (separate nobodies-collective/knowledge-base repo, cached in RAM, admin-reloadable), rate-limit/distress gating, and the admin status/reload/prompt-preview surface — review when agent services, stores, the tool catalog, the preload/Community FAQ readers, or the agent controllers change.
-->

# Agent

## Purpose

Agent is the Assistant: the help chat members open from any page to ask how Humans, the association or the event works. It looks the answer up in our own documentation and in what the member may already see about themselves.

**What good looks like.** A member gets a short, correct answer in their own language at any hour, and a coordinator is not asked the same question for the tenth time. When the Assistant does not know, it says so and drafts an issue. Board can see how well it answers and what it costs.

**Deliberate choices.** The Assistant never acts for a member: it reads and drafts, and the member decides. Using it is a free choice, so there is a link to its terms and no consent step. Answers from the Community FAQ are marked as unofficial. A question that mentions self-harm gets a fixed reply pointing to people who can help, not an answer from a machine.

**Out of scope.** Handling the issue (Issues), the connection to Anthropic, the choice of model and the credit (LLMs), and the text of the terms (Consent).

What members, Board and Admin do here is in the [use cases](features/Agent-feature.md).

## Invariants

- **Agent-1.** Using the Assistant asks for no consent, and a link to its terms is always under the question box.
- **Agent-2.** While the Assistant is switched off, members do not see it and no question is answered.
- **Agent-3.** Each member has an hourly and a daily question limit, plus a daily limit on how much text the Assistant can process. The Assistant sends a question to Anthropic only if it is within those limits.
- **Agent-4.** The Assistant can only read the documentation of an approved list of sections, feature specs and the Community FAQ, and the asking member's own history and shifts.
- **Agent-6.** If the Assistant gives no answer, Humans records why. The member hit a limit, got the distress message, or the request failed.
- **Agent-7.** A member can continue and read only their own conversations, and cannot find out whether somebody else's exists by reading it.
- **Agent-8.** The Assistant can draft an issue. The member decides whether to file it.
- **Agent-9.** A conversation is deleted for good once its last message is older than the retention period an Admin set.
- **Agent-11.** A turn never ends with an empty reply.
- **Agent-14.** If a request stops early, it still counts toward the member's limits. So does the text already processed.
- **Agent-15.** A question with one of the known phrases about self-harm is never sent to Anthropic, and gets the fixed distress reply unless the member is over a limit.

### Personal data

- **Agent-16.** With each question Anthropic receives the conversation and the member's display name, language, tier, account state, roles, teams (hidden ones included), unsigned documents, number of open tickets and upcoming shifts.
- **Agent-17.** What Humans adds to a question about the member never includes their email address, phone, birthday, picture, dietary or medical details, or payment details.
- **Agent-18.** When a question is about the member's own history or a shift, Anthropic also receives lines of their audit history, which can name other members, or that shift's details.
- **Agent-19.** A personal data export includes all the member’s conversations, and erasure deletes them.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Active member | Ask questions. Read their own conversations |
| Board, Admin | Read every member's conversations, the status page with use, estimated cost and unanswered turns, and a preview of what would be sent for a conversation's next question |
| Admin | Switch the Assistant on or off, set the limits and the retention period, reload the Community FAQ |
| Personal API key, agent tools | Read conversations: the API under Backdoor's rules, the tools for Board and Admin only |

## Negative Access Rules

- Someone who is not signed in **cannot** see or use the Assistant.
- The Board **cannot** change the Assistant's settings or reload the Community FAQ.
- The Assistant **cannot** file an issue or change anything in Humans.
- The Assistant **cannot** look up another member's history or shifts.
- An Admin **cannot** bring back a deleted conversation; there is no archive.

## Concepts

The words of this section are in its [glossary](CONTEXT.md). The most used:

- **Turn**: one question and its answer, including the lookups in between.
- **Context**: what the Assistant is told about the member with each question.
- **Preload**: what it knows before looking anything up: a line per section, the glossaries, who may do what, and a few page addresses.
- **Handoff**: an issue the Assistant drafts when it cannot answer.
- **Community FAQ**: answers collected by the community in a repository of their own.

## Triggers

- **A handoff** opens the issue form with the draft filled in. Nothing is saved until the member files it.
- **Changing the settings** writes an audit entry with the new values and takes effect on the next question.
- **Every day** expired conversations are deleted.

## Architecture

**Owning services:** `AgentService` (turns, conversations, export, erasure, retention), `AgentToolDispatcher` (lookups), `AgentUserContextProvider` (what is sent about the member), `AgentPromptAssembler` (the prompt), `AgentPreloadCorpusBuilder` (the preload), `AgentSettingsService` (settings), `AgentAdminStatusService` (status page)
**Owned tables:** `agent_conversations`, `agent_messages`, `agent_settings`
**Caching:** settings and the counters behind the limits are held in memory. Documents fetched from GitHub are held until a restart; an Admin can reload the Community FAQ.

| Public interface | For |
|---|---|
| `IAgentTranscriptRead` | Backdoor's read-only API over conversations |
| `AgentSectionKeys` | The sections whose documentation the Assistant may read |

What the code does on purpose, and a change could easily break:

- **The Assistant reads section docs from GitHub's `main`, not from the deployed app.** It gets `Docs/<Section>.md` whole and can also read `Docs/features/*.md`. It cannot open the other files in `Docs/`.
- **Limits are checked twice**: before the stream starts, where a refusal is a plain error and nothing is saved, and again inside the turn, where Agent-6 applies.
- **The counters are lost on a restart.** They are not worth a table at this size.
- **The self-harm phrases are a short list in English, Spanish, French, Italian and German.** Catalan and Dutch have none. The limits are checked first.
- **One question per member at a time.** The next one waits, so two questions cannot both slip under a limit.
- **At most three lookups per turn.** After that the model must answer with what it has.
- **A reply cut off in the middle of a lookup continues the turn**, with the broken arguments replaced by an empty object. Anthropic refuses a lookup that is never answered.
- **Thinking blocks go back to the model unchanged**, or newer models reject the turn.
- **A lookup that finds nothing names the valid choices**, so the model can correct itself.
- **"I don't know" is an ordinary answer.** Counts of unanswered turns do not show gaps in the documentation; reading conversations does.
- **An incomplete preload or FAQ is used once and never kept.**

## Reference

- [Use cases](features/Agent-feature.md): what people do here, and the lookups
- [Routes](routing.md): pages, API and agent tools
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
