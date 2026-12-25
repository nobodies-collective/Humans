using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Humans.Base.Authorization;
using Humans.Integration.Tests.Infrastructure;
using Humans.Users.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Humans.Integration.Tests.Gdpr;

/// <summary>
/// Erasure over the whole database: every row that can point at a person is planted, the nightly job runs, and what is
/// left has to be on these lists. A new column fails here until somebody erases it or decides, with a reason in the
/// section's erasure declaration, that it stays.
/// </summary>
public class ErasureTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    /// <summary>Columns that may still hold the id of an erased person: <c>table.column</c>.</summary>
    private const string KeptIds = """
        # The account itself stays as a tombstone (Users: Account), with the profile key, the tier and who merged into whom.
        user_account_merge_requests.SourceUserId
        user_account_merge_requests.TargetUserId
        user_profiles.UserId
        users.Id
        users.MergedToUserId
        # The audit log (Audit-13).
        audit_log_entries.ActorUserId
        audit_log_entries.Description
        audit_log_entries.SubjectId
        audit_log_entries.TargetId
        # What the person agreed to and how they were admitted (Consent: Consents, ConsentReview).
        consent_records.UserId
        consent_reviews.UserId
        # The association's register: offices, tiers, applications, votes, teams, activities (LO 1/2002).
        auth_role_assignments.UserId
        governance_applications.UserId
        governance_assembly_vote_peeks.AdminUserId
        governance_board_votes.BoardMemberUserId
        governance_membership_tiers.UserId
        shift_signups.UserId
        team_members.UserId
        ticket_event_participations.UserId
        # The books: expenses, payouts, ticket sales (financial records are never erased).
        expense_reports.SubmitterUserId
        finance_sepa_payout_transfers.UserId
        ticket_checkout_order_events.ActorUserId
        ticket_checkout_orders.BuyerUserId
        ticket_checkout_tickets.HolderUserId
        ticket_companion_requests.CompanionUserId
        ticket_companion_requests.HolderUserId
        ticket_resale_offers.HolderUserId
        ticket_transfer_requests.ReceiverUserId
        ticket_transfer_requests.SenderUserId
        # The programme of what ran, and its moderation (Events).
        event_moderation_actions.ActorUserId
        events.SubmitterUserId
        # Identity's own tables. Nothing here writes them.
        user_claims.UserId
        user_roles.UserId
        user_tokens.UserId
        """;

    /// <summary>Text that may survive on a row that pointed at an erased person: where it pointed, then the columns.</summary>
    private const string KeptTexts = """
        # The audit log (Audit-13).
        audit_log_entries.ActorUserId: Action, Description, JobName, SubjectType, TargetType
        user_account_merge_requests.SourceUserId: audit_log_entries.Description
        user_account_merge_requests.TargetUserId: audit_log_entries.Description
        # What the person agreed to, and where from (Consent: Consents).
        consent_records.UserId: ContentHash, IpAddress, UserAgent
        # Which office they held (Auth-18), and the language of their application.
        auth_role_assignments.UserId: RoleName
        governance_applications.UserId: Language
        # Assembly votes: ballots no longer tied to anyone, and who stood (Governance: AssemblyVotes, AssemblyVoteCandidacies).
        governance_assembly_ballots of governance_assembly_vote_roster_entries.UserId: Ranking
        governance_assembly_vote_options.UserId: Key
        # The books: expenses and payouts, IBAN included (Expenses, Finance).
        expense_lines of expense_reports.SubmitterUserId: DeclinedReason, Description, HoldedDocId, NoReceiptReason
        expense_reports.SubmitterUserId: HoldedAccountId, HoldedContactId, HoldedDocId, LastRejectionReason, Note, PayeeIban, PayeeName
        finance_sepa_payout_transfers.UserId: CreditorName, HoldedBankMovementId, HoldedContactId, HoldedPaymentRefs, Iban, IbanMasked
        # Ticket sales without the person's name or address. An attendee or a transfer's other party is somebody else.
        ticket_attendees of ticket_orders.MatchedUserId: AttendeeEmail, AttendeeName, Barcode, TicketTypeName, VendorEventId, VendorTicketId
        ticket_attendees.MatchedUserId: Barcode, TicketTypeName, VendorEventId, VendorTicketId
        ticket_checkout_order_events.ActorUserId: Detail
        ticket_checkout_orders.BuyerUserId: AdminUrl, BackendKey, BackendOrderId, Culture, PaymentMethod, PaymentUrl, TermsFolder, TermsVersion, audit_log_entries.Description
        ticket_checkout_tickets.HolderUserId: Barcode, ClassLabel, WaveName
        ticket_orders.MatchedUserId: DiscountCode, PaymentMethod, PaymentMethodDetail, StripePaymentIntentId, VendorDashboardUrl, VendorEventId, VendorOrderId
        ticket_transfer_requests of ticket_attendees.MatchedUserId: AdminNotes, NewVendorTicketId, ReceiverEmail, ReceiverLegalName, SenderReason, VendorHoldId, VendorMessage
        ticket_transfer_requests.ReceiverUserId: NewVendorTicketId, SenderReason, VendorHoldId, VendorMessage
        ticket_transfer_requests.SenderUserId: NewVendorTicketId, ReceiverEmail, ReceiverLegalName, VendorHoldId, VendorMessage
        # The gate's record, without who it was (Gate: GateScans).
        gate_scan_events.GuestUserId: AdmitDedupeKey, Barcode, LaneId, Note, UndoReason
        # The programme of what ran, and its moderation (Events).
        event_moderation_actions of events.SubmitterUserId: Reason
        event_moderation_actions.ActorUserId: Reason
        events.SubmitterUserId: AdminNotes, Description, LocationNote, RecurrenceDays, Title
        # Content that stays without its author: comments on others' issues, survey answers, working-group records.
        issue_comments.SenderUserId: Content
        survey_answers of survey_responses.UserId: SelectedOptionValues, TextValue
        survey_responses of survey_invitations.UserId: Culture
        survey_responses.UserId: Culture
        workgroup_document_comments.AuthorUserId: Body, Category, HiddenReason, Response
        workgroup_log_entries.AuthorUserId: Body, Title
        # Somebody else's issue that was assigned to them.
        issue_comments of issues.AssigneeUserId: Content
        issues.AssigneeUserId: AdditionalContext, Description, PageUrl, ScreenshotContentType, ScreenshotFileName, ScreenshotStoragePath, Section, Title, UserAgent
        # Identity's own columns. Nothing here writes them, and there are no passwords.
        user_claims.UserId: ClaimType, ClaimValue
        user_tokens.UserId: LoginProvider, Name, Value
        users: ConcurrencyStamp, PasswordHash
        """;

    [HumansFact(Timeout = 300000)]
    public async Task Erasure_WholeDatabase_LeavesOnlyDeclared()
    {
        var planter = new PersonRowPlanter(Guid.NewGuid());
        await planter.PlantAsync(Factory.Services);

        // A second host: the first one's caches were loaded before the rows were there.
        await using var host = Factory.WithWebHostBuilder(_ => { });
        using (var scope = host.Services.CreateScope())
        {
            using var caller = scope.ServiceProvider.GetRequiredService<ISystemCallerScope>()
                .Enter(nameof(ProcessAccountDeletionsJob));
            await scope.ServiceProvider.GetRequiredService<ProcessAccountDeletionsJob>().ExecuteAsync();
        }

        await using var connection = await Factory.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        var left = await planter.FindTracesAsync(connection);

        using var both = new AssertionScope();
        ShouldMatch(left.Ids, KeptIds);
        ShouldMatch(left.Texts, KeptTexts);
    }

    private static void ShouldMatch(IReadOnlyCollection<string> left, string list)
    {
        var kept = list.Split('\n', StringSplitOptions.TrimEntries).Where(line => !line.StartsWith('#')).ToList();

        // As one string, because a failing collection assertion names only the first item.
        string.Join('\n', left.Except(kept, StringComparer.Ordinal))
            .Should().BeEmpty("erasure has to clear it, or a declaration has to say why it stays");
        string.Join('\n', kept.Except(left, StringComparer.Ordinal))
            .Should().BeEmpty("the list must not name what erasure clears");
    }
}
