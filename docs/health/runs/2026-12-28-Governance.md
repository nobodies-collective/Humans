# section-doctor — Governance — 2026-12-28

- Invocation: unattended, started by the maintenance dispatcher (cloud)
- Anchor commit: `f6d8fe3ed` (origin/main at branch point); branch `section-doctor/2026-12-28T061140Z`.
- Budget: 2.5h.
- PR: nobodies-collective/Humans#1686

## Assessment summary

The voting core is sound: secrecy, the frozen voter list, the audited peek and the single count all
hold. What had drifted sits around it. An application already decided still showed its vote and
finalize forms, two rules were decided in the controller and again in the service, and the guide,
the member help and many comments described an older app.

- Independence check: pass. Findings 1, 2, 5, 6 and 10 come from the target, not from a scan.
- Cache bypass: clean.
- In flight: nobodies-collective/Humans#1674 and nobodies-collective/Humans#1685 change lines here. The run kept off those lines.
- 2026-12-28: no page was rendered during the strikes. The screens are captured after the PR is opened.

## Findings

1. An application already decided still showed the Board's vote form and the Admin's finalize form.
   Both could only be refused.
2. Who sees and manages a body's group and files was decided once in the service and again in the controller.
3. The section docs, the guide and the member help said things the app does not do: who can stop or
   peek, when a term ends, where the tier is kept, who gets the reminder, which routes exist.
4. Comments were false: a closing time that is announced, ties broken by order, a merge order that matters.
5. The cancel reason was checked twice, and a reason over the limit was refused as if it were missing.
6. "Results are new to you" is worked out on the governance page and on the dashboard card.
7. The acta and audit texts said a vote closed at its "announced" time. No closing time is announced.
8. Saving an item that was no longer a draft was refused with a message about adding items.
9. Dead code: a repository method, form fields, the runoff blocks of the peek page, test enums.
10. `AssemblyVoteService` repeated its recipient lookup, its text check and its election filter.
11. "Has a pending application" looked only at the newest application on `/Governance`, while
    submitting looks at all of them.
12. Tests: one passed for the wrong reason, some repeated others, some names said something else,
    and several refusals had no test.
13. Changing the seats of an open election is marked temporary, for the December test assembly, and is still there.
14. `BoardVote.Note` is never written.
15. Moving a draft to an assembly whose voting has opened, and saving an item that is no longer a draft, gave
    one joined message.
16. On screen: a withdrawn applicant has no link to apply again; the binding-text notice shows a language
    code; the agenda item form says nothing can change after opening; decided applications show no outcome;
    several headings, labels and buttons break `docs/design/screen-rules.md`.
17. The Governance page tells everyone but the Board that nothing is open for a decision, also during a vote.
18. The Applications statistics card pushes the list down and disagrees with its total.
19. The agenda item form opens seven titles and seven editors at once.

## Debt verified

No open rows in Docs/debt.yml (preflight skipped 3f).

## Worked

- 1: both forms show only while the application is undecided. Reviewer approved.
- 2: the service alone decides; the page shows what it is given. Reviewer approved.
- 3: corrected in the section docs, `docs/guide/Governance.md`, `docs/guide/Admin.md`,
  `docs/guide/Glossary.md` and the member help.
- 4: rewritten or deleted. Reviewer corrected one more, on what the shred count reads; applied.
- 5, 8: the messages now say what was refused.
- 7: reworded to "its deadline".
- 9: deleted. Reviewer found no caller left. `AssemblyVoteExtended` stays, for old audit rows.
- 10: one helper each. The order of steps in opening, closing and mailing is unchanged. Reviewer approved.
- 11: any submitted application now blocks applying, as submitting already did.
- 12: fixed, deleted and renamed; tests added for a vote on a decided application, a peek whose audit
  fails, a shred while a close is finishing, one voter-list row per person, an older pending application,
  and the Admin-only assembly actions. Reviewer removed the guards in a copy: each new service test failed.
  The reviewer first rejected the peek test for a too-broad exception check; it now names the message.
- 14: filed as GOVERNANCE-20.
- 15: each cause has its own result and message; test added. Found in review of the pull request.
- 16: fixed and looked at again on local demo data; the full list is in the screens comment on the pull request.

## Skipped

- 6: the two callers filter differently, and merging them needs another interface method.
- Board seats stay on Auth's own policy, which is Auth's decision.
- `AssemblyVoteDetail` and the assembly result and voting pages were left to the open pull requests named above.
- Passed over by the selector: none blocked.

## Retro

**Selector.** A fair pick: much had been built here since the last run, and the docs had not followed.

**Wasted motion.** The first edits were applied as one batch across the section, so they could not be
split into one commit per finding afterwards. The docs and the code are separate commits; the code is one.

**What striking revealed.** Writing the shred test showed that a closed vote without a result is
finished by the next reader, so the guard matters only while another request is finishing it.

**What the target diff says.** The old target described applications first and votes as an addition.
The new one is written around three jobs: tiers, assemblies, bodies.

## Needs Peter

- [x] 13 — remove the seat change on open elections? Yes (Peter, 2026-12-28).
- [x] 17 — show "Needs a decision" only to someone who has something to decide? Yes (Peter, 2026-12-28).
- [x] 18 — remove the statistics card above the applications list? Yes (Peter, 2026-12-28).
- [x] 19 — open only the official language on the agenda item form? Yes (Peter, 2026-12-28).

## File coverage

| Path | Disposition |
|---|---|
| `docs/guide/Governance.md` | changed |
| `src/Sections/Humans.Governance/Contracts/IGovernanceService.cs` | reviewed |
| `src/Sections/Humans.Governance/Contracts/MembershipTier.cs` | reviewed |
| `src/Sections/Humans.Governance/Controllers/GovernanceApplicationsController.cs` | reviewed |
| `src/Sections/Humans.Governance/Controllers/GovernanceAssemblyAdminController.cs` | reviewed |
| `src/Sections/Humans.Governance/Controllers/GovernanceBoardVotingController.cs` | changed |
| `src/Sections/Humans.Governance/Controllers/GovernanceController.cs` | changed |
| `src/Sections/Humans.Governance/Controllers/GovernanceVotesAdminController.cs` | changed |
| `src/Sections/Humans.Governance/Controllers/GovernanceVotesController.cs` | changed |
| `src/Sections/Humans.Governance/Data/ApplicationRepository.cs` | changed |
| `src/Sections/Humans.Governance/Data/AssemblyVoteRepository.cs` | changed |
| `src/Sections/Humans.Governance/Data/Configurations/ApplicationConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/AssemblyBallotConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/AssemblyBallotHistoryConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/AssemblyVoteConfiguration.cs` | changed |
| `src/Sections/Humans.Governance/Data/Configurations/AssemblyVoteOptionConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/AssemblyVotePeekConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/AssemblyVoteRosterConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/BoardVoteConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/GeneralAssemblyConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/GovernanceBodyLinksConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/GovernanceJson.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Configurations/MembershipTierRecordConfiguration.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/GovernanceBodyLinksHandover.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/GovernanceBodyRepository.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/GovernanceDbContext.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/GovernanceDbContextFactory.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/IApplicationRepository.cs` | changed |
| `src/Sections/Humans.Governance/Data/IAssemblyVoteRepository.cs` | changed |
| `src/Sections/Humans.Governance/Data/IGovernanceBodyRepository.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/IMembershipTierRepository.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20260809124929_BaselineGovernance.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20260809124929_BaselineGovernance.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20260910220748_AddAssemblyVotes.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20260910220748_AddAssemblyVotes.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261021011610_GovernanceMembershipTiers.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261021011610_GovernanceMembershipTiers.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261112195814_RenameTablesToSectionPrefix.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261112195814_RenameTablesToSectionPrefix.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261119160403_GovernanceBodyLinks.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261119160403_GovernanceBodyLinks.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261121001559_GovernanceBoardPositions.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261121001559_GovernanceBoardPositions.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261121133716_DropApplicationReviewStartedAt.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261121133716_DropApplicationReviewStartedAt.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261128190711_DropApplicationReviewNotes.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261128190711_DropApplicationReviewNotes.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261130211334_GeneralAssemblyAgenda.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261130211334_GeneralAssemblyAgenda.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261201114000_AssemblyVoteSeats.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261201114000_AssemblyVoteSeats.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261201155445_AssemblyVoteOptionUser.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261201155445_AssemblyVoteOptionUser.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261201222846_AssemblyVoteOptionUrl.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261201222846_AssemblyVoteOptionUrl.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261202183658_DropApplicationStateHistory.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261202183658_DropApplicationStateHistory.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261219180122_AddAsociadoCriteria.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261219180122_AddAsociadoCriteria.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261220203914_AssemblyBallotChoiceNullable.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261220203914_AssemblyBallotChoiceNullable.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/20261225165436_DropAssemblyVoteBallotDisclosure.Designer.cs` | generated |
| `src/Sections/Humans.Governance/Data/Migrations/20261225165436_DropAssemblyVoteBallotDisclosure.cs` | reviewed |
| `src/Sections/Humans.Governance/Data/Migrations/GovernanceDbContextModelSnapshot.cs` | generated |
| `src/Sections/Humans.Governance/Docs/Governance.md` | changed |
| `src/Sections/Humans.Governance/Docs/authorization.md` | changed |
| `src/Sections/Humans.Governance/Docs/data-access.md` | changed |
| `src/Sections/Humans.Governance/Docs/data-model.md` | changed |
| `src/Sections/Humans.Governance/Docs/debt.yml` | changed |
| `src/Sections/Humans.Governance/Docs/features/asociado-applications.md` | changed |
| `src/Sections/Humans.Governance/Docs/features/assembly-votes.md` | reviewed |
| `src/Sections/Humans.Governance/Docs/features/board-voting.md` | reviewed |
| `src/Sections/Humans.Governance/Docs/features/general-assembly.md` | changed |
| `src/Sections/Humans.Governance/Docs/features/membership-tiers.md` | reviewed |
| `src/Sections/Humans.Governance/Docs/health.md` | changed |
| `src/Sections/Humans.Governance/Docs/help/Governance.glossary.md` | changed |
| `src/Sections/Humans.Governance/Docs/help/Governance.guide.md` | changed |
| `src/Sections/Humans.Governance/Docs/routing.md` | changed |
| `src/Sections/Humans.Governance/Domain/Application.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/ApplicationStatus.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/ApplicationTrigger.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/AsociadoCriteria.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/AssemblyBallot.cs` | changed |
| `src/Sections/Humans.Governance/Domain/AssemblyBallotChoice.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/AssemblyBallotHistory.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/AssemblyVote.cs` | changed |
| `src/Sections/Humans.Governance/Domain/AssemblyVoteKind.cs` | changed |
| `src/Sections/Humans.Governance/Domain/AssemblyVoteOption.cs` | changed |
| `src/Sections/Humans.Governance/Domain/AssemblyVotePeek.cs` | changed |
| `src/Sections/Humans.Governance/Domain/AssemblyVoteRoster.cs` | changed |
| `src/Sections/Humans.Governance/Domain/AssemblyVoteStatus.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/BoardPosition.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/BoardVote.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/GeneralAssembly.cs` | changed |
| `src/Sections/Humans.Governance/Domain/GovernanceBoardPosition.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/GovernanceBody.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/GovernanceBodyFile.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/GovernanceBodyLinks.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/GovernanceLocalizedText.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/IndicativeAudience.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/MembershipTierRecord.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/RequiredMajority.cs` | reviewed |
| `src/Sections/Humans.Governance/Domain/VoteChoice.cs` | reviewed |
| `src/Sections/Humans.Governance/GovernanceAuditActions.cs` | changed |
| `src/Sections/Humans.Governance/GovernanceNotificationSources.cs` | reviewed |
| `src/Sections/Humans.Governance/GovernanceResource.ca.resx` | reviewed (keys) |
| `src/Sections/Humans.Governance/GovernanceResource.cs` | reviewed |
| `src/Sections/Humans.Governance/GovernanceResource.de.resx` | reviewed (keys) |
| `src/Sections/Humans.Governance/GovernanceResource.es.resx` | reviewed (keys) |
| `src/Sections/Humans.Governance/GovernanceResource.fr.resx` | reviewed (keys) |
| `src/Sections/Humans.Governance/GovernanceResource.it.resx` | reviewed (keys) |
| `src/Sections/Humans.Governance/GovernanceResource.nl.resx` | reviewed (keys) |
| `src/Sections/Humans.Governance/GovernanceResource.resx` | reviewed (keys) |
| `src/Sections/Humans.Governance/Humans.Governance.csproj` | reviewed |
| `src/Sections/Humans.Governance/Jobs/AssemblyVoteLapseJob.cs` | reviewed |
| `src/Sections/Humans.Governance/Jobs/MembershipTierExpiryJob.cs` | changed |
| `src/Sections/Humans.Governance/Jobs/TermRenewalReminderJob.cs` | reviewed |
| `src/Sections/Humans.Governance/Models/AdminApplicationViewModels.cs` | reviewed |
| `src/Sections/Humans.Governance/Models/ApplicationViewModels.cs` | reviewed |
| `src/Sections/Humans.Governance/Models/AssemblyVoteViewModels.cs` | changed |
| `src/Sections/Humans.Governance/Models/BoardVotingViewModels.cs` | changed |
| `src/Sections/Humans.Governance/Models/GeneralAssemblyViewModels.cs` | reviewed |
| `src/Sections/Humans.Governance/Models/GovernanceViewModels.cs` | changed |
| `src/Sections/Humans.Governance/Properties/AssemblyInfo.cs` | reviewed |
| `src/Sections/Humans.Governance/Section.cs` | changed |
| `src/Sections/Humans.Governance/Services/ApplicationDecisionService.cs` | changed |
| `src/Sections/Humans.Governance/Services/AssemblyVoteCounting.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/AssemblyVotePresentation.cs` | changed |
| `src/Sections/Humans.Governance/Services/AssemblyVoteService.cs` | changed |
| `src/Sections/Humans.Governance/Services/AssemblyVoteSteps.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/CachingGovernanceManagement.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/CachingGovernanceService.cs` | changed |
| `src/Sections/Humans.Governance/Services/Contributors/GeneralAssemblyCalendarContributor.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/ApplicationAdminDetailDto.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/ApplicationAdminRowDto.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/ApplicationRecords.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/ApplicationSnapshots.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/ApplicationStateHistoryDto.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/ApplicationUserDetailDto.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/AssemblyVoteResult.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/AssemblyVoteViews.cs` | changed |
| `src/Sections/Humans.Governance/Services/Dtos/BoardVoteRow.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/BoardVotingDashboardData.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/BoardVotingDashboardRow.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/Dtos/BoardVotingDetailData.cs` | changed |
| `src/Sections/Humans.Governance/Services/Dtos/GeneralAssemblyViews.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GitHubPullRequestSource.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceAuditSubjectTypes.cs` | changed |
| `src/Sections/Humans.Governance/Services/GovernanceBoardSeats.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceBodyGoogleSource.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceBodyLinksService.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceBodyRosters.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceBodySync.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceCaller.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceEmailPreviews.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceEmails.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceIndexService.cs` | changed |
| `src/Sections/Humans.Governance/Services/GovernanceMetricsService.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/GovernanceNotificationMeters.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/IAssemblyVoteService.cs` | changed |
| `src/Sections/Humans.Governance/Services/IGovernanceIndexService.cs` | changed |
| `src/Sections/Humans.Governance/Services/IGovernanceManagement.cs` | changed |
| `src/Sections/Humans.Governance/Services/MembershipTierService.cs` | reviewed |
| `src/Sections/Humans.Governance/Services/TermExpiryCalculator.cs` | reviewed |
| `src/Sections/Humans.Governance/ViewComponents/AssemblyVotesCardViewComponent.cs` | reviewed |
| `src/Sections/Humans.Governance/ViewComponents/GovernanceApplicationsTileViewComponent.cs` | reviewed |
| `src/Sections/Humans.Governance/ViewComponents/GovernanceGalleryViewComponent.cs` | reviewed |
| `src/Sections/Humans.Governance/ViewComponents/MemberTermStatusViewComponent.cs` | reviewed |
| `src/Sections/Humans.Governance/ViewComponents/MembershipTierBadgeViewComponent.cs` | reviewed |
| `src/Sections/Humans.Governance/ViewComponents/PullRequestPreviewViewComponent.cs` | reviewed |
| `src/Sections/Humans.Governance/ViewComponents/TierApplicationsCardViewComponent.cs` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Applications/Admin.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Applications/AdminDetail.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Applications/Create.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Applications/Details.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Applications/Index.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly/Admin/Edit.cshtml` | changed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly/Admin/Index.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly/Results.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly/Summary.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly/Vote.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly/_CandidateName.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly/_ElectionResult.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Assembly/_MotionResult.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/BoardVoting/Detail.cshtml` | changed |
| `src/Sections/Humans.Governance/Views/Governance/BoardVoting/Index.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Body.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Index.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/Admin/Create.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/Admin/Edit.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/Admin/Peek.cshtml` | changed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/Admin/_AgendaItemSettings.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/Admin/_ElectionItem.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/Details.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/Index.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/_Ballot.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/_Candidates.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/_RankedOutcome.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/_RankedSentences.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/Votes/_RankedSteps.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/_AssemblyCard.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/_AssemblyOutcome.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/_AssemblyResultsCard.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/_AssemblyVoteButton.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Governance/_AssemblyVoteMarker.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/Components/AssemblyVotesCard/Default.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/Components/GovernanceApplicationsTile/Default.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/Components/GovernanceGallery/Default.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/Components/MemberTermStatus/Default.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/Components/MembershipTierBadge/Default.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/Components/PullRequestPreview/Default.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/Components/TierApplicationsCard/Default.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/_ApplicationHistory.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/_ApplicationResponseSections.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/_ApplicationsListContent.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/_AsociadoCriteria.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/Shared/_BodyLinks.cshtml` | reviewed |
| `src/Sections/Humans.Governance/Views/_ViewImports.cshtml` | reviewed |
| `tests/Humans.Governance.Tests/Controllers/AssemblyVoteFlowTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Controllers/GovernanceAuthorizationTests.cs` | changed |
| `tests/Humans.Governance.Tests/Data/ApplicationRepositoryTests.cs` | changed |
| `tests/Humans.Governance.Tests/Domain/ApplicationTests.cs` | changed |
| `tests/Humans.Governance.Tests/Domain/GovernanceLocalizedTextTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Enums/EnumStringStabilityTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Humans.Governance.Tests.csproj` | reviewed |
| `tests/Humans.Governance.Tests/Infrastructure/AssemblyVoteServiceFixture.cs` | changed |
| `tests/Humans.Governance.Tests/Infrastructure/TestGovernanceCaller.cs` | reviewed |
| `tests/Humans.Governance.Tests/Infrastructure/TestGovernanceEmails.cs` | reviewed |
| `tests/Humans.Governance.Tests/Models/AssemblyBallotFormViewModelTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Models/AssemblyVoteDraftFormViewModelTests.cs` | changed |
| `tests/Humans.Governance.Tests/Models/GovernanceViewTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/SectionAccessMatrixTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/SectionHelpTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/ApplicationDecisionServiceTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/AssemblyVoteAccessTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/AssemblyVoteCandidateLinkTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/AssemblyVoteCountingTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/AssemblyVoteEmbargoTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/AssemblyVoteRosterTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/AssemblyVoteServiceTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/GeneralAssemblyCalendarContributorTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/GeneralAssemblyTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/GitHubPullRequestSourceTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/GovernanceBoardSeatsTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/GovernanceBodyGoogleSourceTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/GovernanceBodyLinksServiceTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/GovernanceEmailsTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/GovernanceIndexServiceTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/GovernanceNotificationMetersTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/MembershipTierExpiryJobTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/MembershipTierServiceTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/Services/TermExpiryCalculatorTests.cs` | changed |
| `tests/Humans.Governance.Tests/Services/TermRenewalReminderJobTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/ViewComponents/AssemblyVotesCardViewComponentTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/ViewComponents/MemberTermStatusViewComponentTests.cs` | reviewed |
| `tests/Humans.Governance.Tests/ViewComponents/MembershipTierBadgeViewComponentTests.cs` | reviewed |

## Threads

| Thread | How it ran | Model | Findings |
|---|---|---|---|
| Shape | main | opus | 10 |
| Behavior & bugs | main | opus | none |
| Controller intent | subagent (`doctor-reader`) | opus-low | 1, 2, 5, 6, 8, 11, 13 |
| Freshness | subagent (`doctor-reader`) | opus-low | 3, 14 |
| Conformance | main | opus | none |
| Tests | subagent (`doctor-reader`) | opus-low | 9, 12 |
| Prose & surface | subagent (`general-purpose`) | haiku | none |
| History | main | opus | none |
| Comments | subagent (`doctor-reader`) | opus-low | 4, 7 |
| Inbox | main | opus | none |
| Screens | two subagents (`doctor-reader`) | opus-low | 16, 17, 18, 19 |
