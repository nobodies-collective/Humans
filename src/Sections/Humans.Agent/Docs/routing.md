<!-- freshness:triggers
  src/Sections/Humans.Agent/Controllers/**
  src/Sections/Humans.Agent/Mcp/**
  src/Sections/Humans.Backdoor/Controllers/BackdoorAgentController.cs
-->
<!-- freshness:flag-on-change
  The pages, API and agent tools over Agent's data: review when a route or tool is added, renamed or removed.
-->

# Agent routes

Who may use them: [authorization](authorization.md).

| Page | Shows or does |
|------|---------------|
| `POST /Agent/Ask` | Answers one question as a stream. 400 for an empty question or one over 4,000 characters, 429 over a limit, 503 while switched off, 403 for somebody else's conversation |
| `/Agent/Conversations` | The member's own conversations; for Board and Admin, everyone's |
| `/Agent/Conversation/{id}` | One of the member's own conversations, with what the Assistant knows about them |
| `/Agent/Conversations/{id}` | The same with token counts and lookups; any conversation for Board and Admin |
| `/Agent/Admin/Status` | Use, estimated cost, unanswered turns and the most read documents |
| `/Agent/Admin/Conversations/{id}/Prompt` | What would be sent for the conversation's next question |
| `/Settings#agent` | The settings; saved through `POST /Agent/Admin/Settings` |
| `POST /Agent/Admin/ReloadCommunityFaq` | Fetches the Community FAQ again |

| API (Backdoor, read only) | Returns |
|---|---|
| `/api/backdoor/agent/conversations` | Conversations with counts, filtered by `unansweredOnly`, `handoffsOnly` and `userId`; `take` 1 to 200 |
| `/api/backdoor/agent/conversations/{id}` | One conversation with its messages |
| `/api/backdoor/agent/conversations/{id}/messages` | Only the messages |

| Agent tool | Returns |
|---|---|
| `agent_conversations` | Conversations, newest first: burner name, times, counts and the start of the last question |
| `agent_conversation` | One conversation: its messages and what each reply looked up |
