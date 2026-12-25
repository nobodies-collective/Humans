<!-- freshness:triggers
  src/Sections/Humans.Agent/**
-->
<!-- freshness:flag-on-change
  Agent use cases: grounded questions, conversation history, quality review, emergency disable and operational status. Functional rules live in Agent.md.
-->

# Agent use cases

The Assistant helps humans understand Nobodies operations using the system's documentation and their own account context. It reduces routine questions to coordinators and helps a human draft an issue when an answer needs follow-up.

The rules are in [Agent.md](../Agent.md), the pages in [routes](../routing.md).

## US-40.1 — Ask a grounded question

As a signed-in human, I want to ask how the system works and receive an answer grounded in the documentation and my current state, in the language I write in. When the answer needs a coordinator, I want a drafted issue that I can review before submitting.

## US-40.2 — See my past conversations

As a signed-in human, I want to review my previous conversations so I can find an earlier answer or pick up a thread.

## US-40.3 — Review agent behavior

As a Board member or Admin, I want to review conversations, unanswered turns and the context sent to the provider so I can spot-check answer quality and improve the grounding documentation.

## US-40.4 — Disable the agent

As an Admin, I want to disable the agent globally so I can respond to abuse or a provider outage.

## US-40.5 — See operational status

As a Board member or Admin, I want to see usage, estimated spend and unanswered turns together so I can assess the agent's operation without opening each conversation.

## What the Assistant can look up

| Lookup | Gives |
|---|---|
| `fetch_section_doc` | The main doc of a section on the approved list; everyday names such as "Barrios" or "Profile" also work |
| `fetch_feature_spec` | A feature spec, by file name |
| `fetch_community_faq` | A Community FAQ topic, marked as unofficial |
| `get_audit_history` | The latest lines of the member's own audit history, 20 by default and 50 at most |
| `get_shift_details` | One of the member's own shifts: dates, hours, status and where to show up |
| `handoff` | Nothing; it drafts an issue with a title, a category and a description |
