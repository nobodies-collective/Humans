<!-- freshness:triggers
  src/Sections/Humans.Holded/Controllers/**
  src/Sections/Humans.Holded/Mcp/**
-->
<!-- freshness:flag-on-change
  The Holded pages, actions and assistant tools: review when the controller or a tool changes.
-->

# Holded routes

Who may use them: [authorization](authorization.md). No page calls Holded to load.

| Page | Shows |
|---|---|
| `/Holded` | Each sync's last run, count and error; API usage; mismatched accounts |
| `/Holded/Accounts` | The chart by group, our total beside Holded's. `?mismatched=true`, `?archived=true` and `?empty=true` filter it |
| `/Holded/Accounts/{number}` | Every line of one account, with a link to it in Holded |
| `/Holded/Entries/{number}` | Every leg of one journal entry. No link into Holded: its address for an entry is unverified |
| `/Holded/Purchases` | Every purchase document, with a link to it in Holded |
| `/Holded/Calls` | API calls per endpoint and month |

| Action (POST) | Does |
|---|---|
| `/Holded/SyncNow` | Copies purchase documents, contacts, the recent ledger, and each copied bank feed's recent lines and older open ones |
| `/Holded/FullSync` | The same, with the whole ledger and the whole of each bank feed, one call per 200 lines |
| `/Holded/RefreshUsage` | Reads this month's call count from Holded |

Assistant tools, read only: `holded_sync` (the sync states) and `holded_accounts` (account balances). `holded_accounts` shows members' names on their creditor accounts, on purpose.

Standard Spanish account names are shown in English. Member accounts (40, 41) and the 629 accounts keep their own names.
