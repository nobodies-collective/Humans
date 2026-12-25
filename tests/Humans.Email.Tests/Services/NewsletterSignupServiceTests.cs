using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Base.Configuration;
using Humans.Email.Contracts;
using Humans.Email.Data;
using Humans.Email.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Email.Tests.Services;

/// <summary>Real preference and outbox services over one database: "pending" has to hold where mail is sent.</summary>
public sealed class NewsletterSignupServiceTests : IDisposable
{
    private const string Address = "sam@example.com";
    private static readonly RequestOrigin Form = new("10.0.0.1", "form browser");
    private static readonly RequestOrigin Click = new("10.0.0.2", "click browser");

    private readonly EmailDbContext _db;
    private readonly FakeClock _clock = new(Instant.FromUtc(2026, 12, 1, 12, 0));
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly IUserEmailService _userEmails = Substitute.For<IUserEmailService>();
    private readonly IUserWrite _userWrite = Substitute.For<IUserWrite>();
    private readonly IAccountProvisioningService _provisioning = Substitute.For<IAccountProvisioningService>();
    private readonly CommunicationPreferenceService _preferences;
    private readonly OutboxEmailService _outbox;
    private readonly NewsletterSignupService _service;
    private readonly Guid _contactId = Guid.NewGuid();

    public NewsletterSignupServiceTests()
    {
        var options = TestDbOptions.InMemory<EmailDbContext>();
        _db = new EmailDbContext(options);
        var factory = new TestDbContextFactory<EmailDbContext>(options);
        var settings = Options.Create(new EmailSettings { BaseUrl = "https://test.example.com" });
        var dataProtection = new EphemeralDataProtectionProvider();
        var tokens = new UnsubscribeTokenProvider(dataProtection, settings, NullLogger<UnsubscribeTokenProvider>.Instance);
        var audit = Substitute.For<IAuditLogService>();
        var caller = new FakeCurrentUserContext().AsUser(Guid.NewGuid());

        _preferences = new CommunicationPreferenceService(new CommunicationPreferenceRepository(factory),
            _users, tokens, [], _clock, audit, caller, NullLogger<CommunicationPreferenceService>.Instance);

        var composer = Substitute.For<IEmailBodyComposer>();
        composer.Compose(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>()).Returns(ci => ((string)ci[0], "text"));
        _outbox = new OutboxEmailService(new EmailOutboxRepository(factory), composer,
            Substitute.For<IImmediateOutboxProcessor>(), Substitute.For<IEmailTransport>(), _clock, _preferences,
            NullLogger<OutboxEmailService>.Instance);

        var localizer = Substitute.For<IStringLocalizer<EmailResource>>();
        localizer[Arg.Any<string>()].Returns(ci => new LocalizedString(ci.Arg<string>(), ci.Arg<string>()));
        localizer[Arg.Any<string>(), Arg.Any<object[]>()]
            .Returns(ci => new LocalizedString(ci.Arg<string>(), (string)ci.Arg<object[]>()[1]));

        _service = new NewsletterSignupService(new NewsletterSignupRepository(factory), _userEmails, _users, _userWrite,
            _provisioning, _preferences, tokens, _outbox,
            new NewsletterEmails(localizer, NullLogger<NewsletterEmails>.Instance), dataProtection, settings,
            _clock, NullLogger<NewsletterSignupService>.Instance);

        AddressRows();
        Account(_contactId, ContactSource.SelfSignup);
        _provisioning.FindOrCreateUserByEmailAsync(Address, Arg.Any<string?>(), ContactSource.SelfSignup, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(_contactId, Created: true));
    }

    public void Dispose() => _db.Dispose();

    private void AddressRows(params UserEmailRowSnapshot[] rows) =>
        _userEmails.FindByAddressAsync(Address, true, false, Arg.Any<CancellationToken>()).Returns(rows);

    private void Account(Guid id, ContactSource? source, Instant? lastSignInAt = null) =>
        _users.GetUserInfoAsync(id, Arg.Any<CancellationToken>()).Returns(new ValueTask<UserInfo?>(UserInfo.Create(
            new User { Id = id, BurnerName = "Sam", ContactSource = source, LastSignInAt = lastSignInAt }, [], [], profile: null)));

    private async Task<string> SignUpAsync(params MessageCategory[] categories)
    {
        await _service.RequestAsync(new NewsletterSignupRequest(Address, "Sam", "es", categories), Form);
        return (await LinksAsync())[^1];
    }

    private async Task<List<string>> LinksAsync() =>
        [.. (await _db.EmailOutboxMessages.AsNoTracking().OrderBy(m => m.CreatedAt).ToListAsync())
            .Where(m => string.Equals(m.TemplateName, "newsletter_signup_confirm", StringComparison.Ordinal))
            .Select(m => Uri.UnescapeDataString(m.HtmlBody[(m.HtmlBody.LastIndexOf('/') + 1)..]))];

    private Task<bool> MarketingOffAsync(Guid userId) => _preferences.IsOptedOutAsync(userId, MessageCategory.Marketing);

    private async Task<bool> MarketingMailQueuesAsync(Guid userId)
    {
        await _outbox.SendAsync(new EmailMessage(Address, "Sam", userId, "News", "<p>News</p>", "news", MessageCategory.Marketing));
        return await _db.EmailOutboxMessages.AnyAsync(m => m.TemplateName == "news");
    }

    [HumansFact]
    public async Task Request_MarketingTicked_StaysUnmailableUntilConfirmed()
    {
        var token = await SignUpAsync(MessageCategory.Marketing);

        (await MarketingOffAsync(_contactId)).Should().BeTrue();
        (await MarketingMailQueuesAsync(_contactId)).Should().BeFalse();
        // A recorded opt-out would drop a ticket holder from every audience, so pending must record nothing.
        (await _db.CommunicationPreferences.AnyAsync()).Should().BeFalse();

        (await _service.CheckAsync(token)).Status.Should().Be(NewsletterLinkStatus.Pending);
        (await MarketingOffAsync(_contactId)).Should().BeTrue("a mail scanner opening the link confirms nothing");

        (await _service.ConfirmAsync(token, Click)).SignedUp.Should().BeTrue();
        (await MarketingMailQueuesAsync(_contactId)).Should().BeTrue();
    }

    [HumansFact]
    public async Task Confirm_FirstClick_RecordsConsentEvidence()
    {
        var token = await SignUpAsync(MessageCategory.Marketing);
        var requestedAt = _clock.GetCurrentInstant();
        _clock.AdvanceHours(5);

        await _service.ConfirmAsync(token, Click);

        var marketing = await _preferences.GetPreferenceOrNullAsync(_contactId, MessageCategory.Marketing);
        marketing!.SubscribedAt.Should().Be(requestedAt + Duration.FromHours(5));
        marketing.UpdateSource.Should().Be("NewsletterSignup");
        var signup = await _db.NewsletterSignups.AsNoTracking().SingleAsync();
        (signup.RequestedAt, signup.RequestIpAddress, signup.RequestUserAgent).Should().Be((requestedAt, "10.0.0.1", "form browser"));
        (signup.ConfirmedAt, signup.ConfirmIpAddress, signup.ConfirmUserAgent)
            .Should().Be((requestedAt + Duration.FromHours(5), "10.0.0.2", "click browser"));
    }

    [HumansFact]
    public async Task Confirm_SecondClick_DoesNotUndoLaterUnsubscribe()
    {
        var token = await SignUpAsync(MessageCategory.Marketing);
        await _service.ConfirmAsync(token, Click);
        _clock.AdvanceHours(1);
        await _preferences.UpdatePreferenceAsync(_contactId, MessageCategory.Marketing, optedOut: true, "OneClick");

        var again = await _service.ConfirmAsync(token, Click);

        again.Status.Should().Be(NewsletterLinkStatus.Confirmed);
        again.SignedUp.Should().BeFalse();
        (await MarketingOffAsync(_contactId)).Should().BeTrue();
    }

    [HumansFact]
    public async Task Confirm_UnsubscribedWhilePending_StaysOff()
    {
        var token = await SignUpAsync(MessageCategory.Marketing);
        _clock.AdvanceHours(1);
        await _preferences.UpdatePreferenceAsync(_contactId, MessageCategory.Marketing, optedOut: true, "OneClick");

        (await _service.ConfirmAsync(token, Click)).SignedUp.Should().BeFalse();

        (await MarketingOffAsync(_contactId)).Should().BeTrue();
    }

    [HumansFact]
    public async Task Confirm_OptedOutBeforeSigningUp_OptsBackIn()
    {
        await _preferences.UpdatePreferenceAsync(_contactId, MessageCategory.Marketing, optedOut: true, "OneClick");
        _clock.AdvanceHours(1);

        await _service.ConfirmAsync(await SignUpAsync(MessageCategory.Marketing), Click);

        (await MarketingOffAsync(_contactId)).Should().BeFalse();
    }

    [HumansFact]
    public async Task Confirm_AlreadyOptedIn_RenewsConsentTime()
    {
        await _preferences.UpdatePreferenceAsync(_contactId, MessageCategory.Marketing, optedOut: false, "MailerLiteSync");
        var firstOptIn = _clock.GetCurrentInstant();
        _clock.AdvanceHours(1);

        await _service.ConfirmAsync(await SignUpAsync(MessageCategory.Marketing), Click);

        var marketing = await _preferences.GetPreferenceOrNullAsync(_contactId, MessageCategory.Marketing);
        (marketing!.UpdatedAt, marketing.UpdateSource, marketing.SubscribedAt)
            .Should().Be((_clock.GetCurrentInstant(), "NewsletterSignup", (Instant?)firstOptIn));
    }

    [HumansFact]
    public async Task Confirm_NewContact_RecordsUntickedAsOff()
    {
        await _service.ConfirmAsync(await SignUpAsync(MessageCategory.Marketing, MessageCategory.Ticketing), Click);

        (await _preferences.IsOptedOutAsync(_contactId, MessageCategory.Ticketing)).Should().BeFalse();
        (await _preferences.IsOptedOutAsync(_contactId, MessageCategory.Governance)).Should().BeTrue();
    }

    [HumansFact]
    public async Task Confirm_ExistingMember_KeepsUntickedChoices()
    {
        var memberId = Guid.NewGuid();
        Account(memberId, source: null, lastSignInAt: _clock.GetCurrentInstant());
        AddressRows(Row(memberId, verified: true));

        await _service.ConfirmAsync(await SignUpAsync(MessageCategory.Marketing), Click);

        (await MarketingOffAsync(memberId)).Should().BeFalse();
        (await _db.CommunicationPreferences.SingleAsync()).Category.Should().Be(MessageCategory.Marketing);
        await _provisioning.DidNotReceiveWithAnyArgs().FindOrCreateUserByEmailAsync(default!, default, default, default);
    }

    [HumansFact]
    public async Task Request_NewAddress_CreatesNoAccount()
    {
        await SignUpAsync(MessageCategory.Marketing);

        await _provisioning.DidNotReceiveWithAnyArgs().FindOrCreateUserByEmailAsync(default!, default, default, default);
        (await _db.NewsletterSignups.AnyAsync()).Should().BeFalse();
    }

    [HumansFact]
    public async Task Confirm_UnverifiedClaimElsewhere_SignsUpNewContact()
    {
        var claimantId = Guid.NewGuid();
        var row = Row(claimantId, verified: false);
        AddressRows(row);
        _provisioning.ReplaceUnverifiedEmailAsync(claimantId, row.Id, Address, Arg.Any<string?>(), ContactSource.SelfSignup, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(_contactId, Created: true));

        var token = await SignUpAsync(MessageCategory.Marketing);
        await _provisioning.DidNotReceiveWithAnyArgs().ReplaceUnverifiedEmailAsync(default, default, default!, default, default, default);

        await _service.ConfirmAsync(token, Click);

        (await _db.NewsletterSignups.SingleAsync()).UserId.Should().Be(_contactId);
    }

    [HumansFact]
    public async Task Request_SameAddressTwice_SendsAnotherLink()
    {
        await SignUpAsync(MessageCategory.Marketing);
        _clock.AdvanceMinutes(1);
        AddressRows(Row(_contactId, verified: true));

        await SignUpAsync(MessageCategory.Marketing);

        (await LinksAsync()).Should().HaveCount(2);
    }

    [HumansFact]
    public async Task Confirm_ErasedAddress_IsRefused()
    {
        _provisioning.FindOrCreateUserByEmailAsync(Address, Arg.Any<string?>(), ContactSource.SelfSignup, Arg.Any<CancellationToken>())
            .Returns(new AccountProvisioningResult(UserId: null, Created: false));

        var result = await _service.ConfirmAsync(await SignUpAsync(MessageCategory.Marketing), Click);

        result.Status.Should().Be(NewsletterLinkStatus.Invalid);
        (await _db.NewsletterSignups.AnyAsync()).Should().BeFalse();
    }

    [HumansFact]
    public async Task Confirm_NewContact_StartsInChosenLanguage()
    {
        await _service.ConfirmAsync(await SignUpAsync(MessageCategory.Marketing), Click);

        await _userWrite.Received(1).SetPreferredLanguageAsync(_contactId, "es", Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Confirm_OldLink_ChangesNothing()
    {
        var token = await SignUpAsync(MessageCategory.Marketing);
        _clock.AdvanceDays(8);

        (await _service.ConfirmAsync(token, Click)).Status.Should().Be(NewsletterLinkStatus.Expired);

        (await MarketingOffAsync(_contactId)).Should().BeTrue();
    }

    [HumansFact]
    public async Task Confirm_ForgedToken_IsInvalid() =>
        (await _service.ConfirmAsync("not-a-token", Click)).Status.Should().Be(NewsletterLinkStatus.Invalid);

    [HumansFact]
    public async Task Merge_ConfirmedSignup_MovesToSurvivor()
    {
        var token = await SignUpAsync(MessageCategory.Marketing);
        var survivorId = Guid.NewGuid();
        await _service.ConfirmAsync(token, Click);

        await _service.ReassignAsync(_contactId, survivorId, Guid.NewGuid(), _clock.GetCurrentInstant(), default);

        (await _db.NewsletterSignups.SingleAsync()).UserId.Should().Be(survivorId);
    }

    [HumansFact]
    public async Task Erase_ConfirmedSignup_IsDeleted()
    {
        var token = await SignUpAsync(MessageCategory.Marketing);
        await _service.ConfirmAsync(token, Click);

        await _service.EraseForUserAsync(_contactId, default);

        (await _db.NewsletterSignups.AnyAsync()).Should().BeFalse();
    }

    private static UserEmailRowSnapshot Row(Guid userId, bool verified) =>
        new(Guid.NewGuid(), userId, Address, verified, Provider: null, ProviderKey: null, IsPrimary: false,
            Visibility: null, VerificationSentAt: null, Instant.MinValue, Instant.MinValue);
}
