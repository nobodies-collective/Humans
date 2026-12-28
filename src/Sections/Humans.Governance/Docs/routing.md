<!-- freshness:triggers
  src/Sections/Humans.Governance/Controllers/**
-->
<!-- freshness:flag-on-change
  The Governance routes: review when a page or action is added, moved or removed.
-->

# Governance routes

Who may use them: [authorization](authorization.md). A page a person may not know about yet, such as an agenda before its announcement, answers 404.

## For members

| Page | Shows |
|------|-------|
| `/Governance` | The association's home: bodies, assemblies, statutes, your own membership |
| `/Governance/Asociados`, `/Colaboradores`, `/Board` | Who is in the body, and its Google group and files |
| `/Governance/Applications` | Your own applications |
| `/Governance/Applications/Create`, `/Details/{id}` | The form; one of your applications |
| `/Governance/Votes`, `/Votes/{voteId}` | Every vote; one vote with its text and turnout |
| `/Governance/Votes/{voteId}/Results`, `/Results.csv` | One vote's stored result: its item on the assembly's results page, and the figures as a download |
| `/Governance/Assembly/{id}` | The agenda |
| `/Governance/Assembly/{id}/Vote`, `/Vote/{voteId}`, `/Vote/Summary` | Voting item by item; "Your votes" |
| `/Governance/Assembly/{id}/Results` | The results of the whole assembly |

`POST /Governance/Votes/{voteId}/Ballot` casts or changes a ballot, from the voting flow. `POST /Governance/Applications/Withdraw/{id}` withdraws your pending application.

## For the Board and Admins

| Page | Shows |
|------|-------|
| `/Governance/Applications/Admin`, `/Admin/{id}` | All applications; one application. `?userId=` lists one person's |
| `/Governance/BoardVoting`, `/BoardVoting/{applicationId}` | Applications to vote on; one of them |
| `/Governance/Assembly/Admin` | Every assembly, with Create and Edit |
| `/Governance/Assembly/Admin/{id}/Edit` | An assembly, its items, and every action on them. Votes have no admin list of their own |
| `/Governance/Assembly/Admin/{id}/AnnouncePreview`, `/VotingOpenedPreview` | The email, before it is sent |
| `/Governance/Votes/Admin/Create?assemblyId=`, `/Admin/{voteId}/Edit` | One agenda item's form |
| `/Governance/Votes/Admin/{voteId}/Peek` | The running totals. Opening the page while the vote is open is what gets recorded |

| Action (POST) | Does |
|------|-------|
| `/Governance/Board/Add`, `/End`, `/Position` | Board seats and offices, for Users Admin and Admin |
| `/Governance/{body}/Group`, `/Files/*` | A body's Google group and files |
| `/Governance/BoardVoting/Vote`, `/Finalize` | A Board member's vote; the decision |
| `/Governance/Assembly/Admin/{id}/Announce`, `/OpenVoting`, `/MailVotingOpened`, `/StopVoting`, `/ShredBallots`, `/Delete` | Actions on a whole agenda |
| `/Governance/Assembly/Admin/{id}/Items/{voteId}/Seats` | Change the seats of an open election |
| `/Governance/Assembly/Admin/{id}/AnnounceToMe`, `/VotingOpenedToMe` | Send the email to yourself only |
| `/Governance/Votes/Admin/{voteId}/Stop`, `/Cancel`, `/Delete` | Actions on one item |
