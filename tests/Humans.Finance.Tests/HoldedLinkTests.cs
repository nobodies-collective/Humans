using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Caching;
using Humans.Base.Helpers;
using Humans.Budget.Contracts;
using Humans.Email.Contracts;
using Humans.Expenses.Contracts;
using Humans.Finance.Contracts;
using Humans.Finance.Data;
using Humans.Finance.Domain;
using Humans.Finance.Models;
using Humans.Finance.Services;
using Humans.Holded.Contracts;
using Humans.Users.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Humans.Finance.Tests;

/// <summary>A member is one Holded account, linked once; a changed name or IBAN waits for a finance admin.</summary>
public sealed class HoldedLinkTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 1, 4, 0);
    private const string Iban = "ES9121000418450200051332";
    private const string OtherIban = "DE89370400440532013000";
    private const int Account = 41000004;

    private readonly Guid _member = Guid.NewGuid();
    private FakeCurrentUserContext Caller { get; } = new();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly TestDbContextFactory<FinanceDbContext> _factory = new(TestDbOptions.InMemory<FinanceDbContext>());
    private readonly IHoldedService _holded = TestContacts.Holded();
    private readonly IHoldedWrite _write = Substitute.For<IHoldedWrite>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly IPaymentDetailsManagement _paymentDetails = Substitute.For<IPaymentDetailsManagement>();

    public HoldedLinkTests()
    {
        _holded.IsConfigured.Returns(true);
        _holded.SyncContactsAsync(Arg.Any<CancellationToken>()).Returns(true);
        _holded.GetAccountBalancesAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<int, decimal> { [Account] = -100m });
        _holded.GetPurchaseDocumentsAsync(Arg.Any<CancellationToken>()).Returns(TestPurchaseMirror.Of([]));
        _users.GetUserInfoAsync(_member, Arg.Any<CancellationToken>())
            .Returns(UserInfo.Create(new User { Id = _member, FirstName = "Ana", LastName = "García" }, [], [], null));
        _users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, UserInfo>());
        _paymentDetails.GetIbanAsync(_member, Arg.Any<CancellationToken>()).Returns(Iban);
        _write.CreateContactAsync(Arg.Any<HoldedContactInput>(), Arg.Any<CancellationToken>()).Returns("c-new");
        _roles.IsUserAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        Contacts();
    }

    private Service MakeService()
    {
        var expenses = Substitute.For<IExpenseHoldedBookingService>();
        expenses.GetHoldedBookingsAsync(Arg.Any<CancellationToken>()).Returns(new List<ExpenseHoldedBooking>());
        return new Service(
            FixedOrgTimeZone.Madrid, new Repository(_factory), Substitute.For<IBudgetService>(), _holded, _write,
            expenses, new FakeClock(Now), _audit, _users,
            Substitute.For<IEmailService>(), TestFinanceEmails.Create(), Options.Create(new SepaOptions
            {
                CreditorName = "Nobodies Collective",
                CreditorIban = Iban,
                CreditorIdentifier = "G12345678901",
            }),
            new TrackedCache<string, Dictionary<string, int>>(
                "Finance.SepaStuckBankLines", warmOnStartup: false, NullLogger<Service>.Instance),
            _paymentDetails, TestFinanceCaller.Create(Caller, _roles), NullLogger<Service>.Instance);
    }

    private void Contacts(params HoldedContactDto[] contacts) =>
        _holded.GetContactsAsync(Arg.Any<CancellationToken>()).Returns(TestContacts.Synced(contacts));

    private static HoldedContactDto Contact(string id, int? num, string name = "Ana García", string? iban = Iban) =>
        new() { Id = id, SupplierAccountNum = num, Name = name, Iban = iban };

    private async Task LinkAsync(Guid userId, string contactId, int? account = Account)
    {
        await using var ctx = await _factory.CreateDbContextAsync();
        ctx.HoldedCreditorContacts.Add(new HoldedCreditorContact
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SupplierAccountNum = account,
            HoldedContactId = contactId,
            Source = CreditorContactSource.Auto,
            CreatedAt = Now,
            UpdatedAt = Now,
        });
        await ctx.SaveChangesAsync();
    }

    private async Task PaidAsync(Instant? withdrawnAt = null)
    {
        await using var ctx = await _factory.CreateDbContextAsync();
        var file = new SepaPayoutFile { Id = Guid.NewGuid(), FileName = "f.xml", Xml = "<x/>", GeneratedAt = Now };
        ctx.SepaPayoutFiles.Add(file);
        ctx.SepaPayoutTransfers.Add(new SepaPayoutTransfer
        {
            Id = Guid.NewGuid(),
            FileId = file.Id,
            UserId = _member,
            SupplierAccountNum = Account,
            CreditorName = "Ana",
            Iban = Iban,
            IbanMasked = "ES91",
            Amount = 1m,
            WithdrawnAt = withdrawnAt,
        });
        await ctx.SaveChangesAsync();
    }

    private async Task<int?> LinkedAccountAsync() =>
        (await new Repository(_factory).GetCreditorContactByUserAsync(_member))?.SupplierAccountNum;

    private Task<string> PushAsync(string? burnerName = null, string? iban = Iban) =>
        MakeService().EnsureCreditorContactAsync(_member, "Ana García", burnerName, iban, "TestJob");

    private Task NoContactUpdatedAsync() =>
        _write.DidNotReceiveWithAnyArgs().UpdateContactIdentityAsync(default!, default, default, default);

    [HumansFact]
    public async Task Push_LinkedMember_UsesTheContactOnTheirAccount()
    {
        await LinkAsync(_member, "c1");
        Contacts(Contact("c1", 41000099), Contact("c2", Account, name: "Old Name", iban: OtherIban));

        (await PushAsync()).Should().Be("c2");

        await _write.DidNotReceiveWithAnyArgs().CreateContactAsync(default!);
        (await LinkedAccountAsync()).Should().Be(Account);
    }

    [HumansTheory]
    [InlineData(41000099, 41000098)]
    [InlineData(Account, Account)]
    public async Task Push_NotOneContactOnTheAccount_Stops(int first, int second)
    {
        await LinkAsync(_member, "c1");
        Contacts(Contact("c1", first), Contact("c2", second));

        await FluentActions.Awaiting(() => PushAsync()).Should().ThrowAsync<HoldedPermanentException>().WithMessage("*41000004*exactly one*");

        await _write.DidNotReceiveWithAnyArgs().CreateContactAsync(default!);
    }

    [HumansFact]
    public async Task Push_NewMember_LinksOneNewContact()
    {
        (await PushAsync(burnerName: "Sparkle")).Should().Be("c-new");
        (await PushAsync(burnerName: "Sparkle")).Should().Be("c-new");

        await _write.Received(1).CreateContactAsync(
            Arg.Is<HoldedContactInput>(i => i.Name == "Ana García" && i.TradeName == "Sparkle" && i.Type == "creditor" && i.Iban == Iban),
            Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task FirstExpense_HoldedNumbersTheContact_NumberIsKept()
    {
        await PushAsync();
        Contacts(Contact("c-new", null));
        (await MakeService().SaveCreditorAccountNumAsync(_member, "TestJob")).Should().BeNull();

        Contacts(Contact("c-new", Account));
        (await MakeService().SaveCreditorAccountNumAsync(_member, "TestJob")).Should().Be(Account);

        Contacts(Contact("c-new", 41000060));
        (await MakeService().SaveCreditorAccountNumAsync(_member, "TestJob")).Should().Be(Account);
        await MakeService().SyncCreditorContactsAsync();
        (await LinkedAccountAsync()).Should().Be(Account);
        await _audit.Received(1).LogAsync(FinanceAuditActions.HoldedCreditorAccountNumChanged, Arg.Any<string>(), _member,
            Arg.Is<string>(d => d.Contains("41000004")), "TestJob", _member, Arg.Any<string?>());
    }

    [HumansFact]
    public async Task NightlySync_MemberWithoutANumber_SavesIt()
    {
        await LinkAsync(_member, "c1", account: null);
        Contacts(Contact("c1", Account));

        await MakeService().SyncCreditorContactsAsync();

        (await LinkedAccountAsync()).Should().Be(Account);
    }

    [HumansFact]
    public async Task Push_BurnerSameAsLegalName_OmitsTradeName()
    {
        await PushAsync(burnerName: "Ana García");

        await _write.Received(1).CreateContactAsync(Arg.Is<HoldedContactInput>(i => i.TradeName == null), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData("ana  garcía", "ES91 2100 0418 4502 0005 1332", Account, "c1")]
    [InlineData("Ana García", Iban, null, "c1")]
    [InlineData("Someone Else", Iban, Account, "c-new")]
    [InlineData("Ana García", OtherIban, Account, "c-new")]
    [InlineData("Ana García", Iban, 43000001, "c-new")]
    public async Task Push_ContactAlreadyInHolded_MustMatchTheMember(string name, string iban, int? account, string used)
    {
        Contacts(Contact("c1", account, name, iban));

        (await PushAsync()).Should().Be(used);
    }

    [HumansFact]
    public async Task Push_MatchingContactOfOtherMember_CreatesNewContact()
    {
        await LinkAsync(Guid.NewGuid(), "c1");
        Contacts(Contact("c1", Account));

        (await PushAsync()).Should().Be("c-new");
    }

    [HumansFact]
    public async Task Push_MatchSharesItsAccount_StopsWithoutLinking()
    {
        Contacts(Contact("c1", Account), Contact("c2", Account, name: "Someone Else", iban: OtherIban));

        await FluentActions.Awaiting(() => PushAsync()).Should().ThrowAsync<HoldedPermanentException>().WithMessage("*41000004*exactly one*");

        (await new Repository(_factory).GetCreditorContactByUserAsync(_member)).Should().BeNull();
        await _write.DidNotReceiveWithAnyArgs().CreateContactAsync(default!);
    }

    [HumansFact]
    public async Task Push_NoIban_MatchesNoContact()
    {
        Contacts(Contact("c1", Account, iban: null));

        (await PushAsync(iban: null)).Should().Be("c-new");
    }

    [HumansFact]
    public async Task HoldedMovesTheContact_MemberKeepsTheirAccountUnpaid()
    {
        await LinkAsync(_member, "c1");
        Contacts(Contact("c1", 41000060));

        (await MakeService().GetCreditorContactByUserAsync(_member))!.SupplierAccountNum.Should().Be(Account);
        (await PreviewAsync()).ErrorMessage.Should().Contain("41000004").And.Contain("exactly one contact");
    }

    private Task<CreditorLinkResult> LinkByHandAsync(int account) =>
        MakeService().As(Caller, Guid.NewGuid()).SetCreditorContactAsync(_member, account);

    [HumansFact]
    public async Task Link_UnlinkedMember_IsLinked()
    {
        Contacts(Contact("c1", Account, name: "A. Garcia"));

        (await LinkByHandAsync(Account)).Should().Be(CreditorLinkResult.Success);

        (await LinkedAccountAsync()).Should().Be(Account);
        await _audit.Received(1).LogAsync(FinanceAuditActions.HoldedCreditorBound, Arg.Any<string>(), _member,
            Arg.Is<string>(d => d.Contains("41000004")), _member, Arg.Any<string?>());
    }

    [HumansFact]
    public async Task Link_LinkedMember_IsRefused()
    {
        await LinkAsync(_member, "c1", 41000003);
        Contacts(Contact("c1", 41000003), Contact("c2", Account));

        (await LinkByHandAsync(Account)).ErrorMessage.Should().Contain("already has a Holded account");

        (await LinkedAccountAsync()).Should().Be(41000003);
    }

    [HumansFact]
    public async Task Link_AccountOfOtherMember_IsRefused()
    {
        await LinkAsync(Guid.NewGuid(), "c1");
        Contacts(Contact("c1", Account));

        (await LinkByHandAsync(Account)).ErrorMessage.Should().Contain("already belongs to another member");

        (await LinkedAccountAsync()).Should().BeNull();
    }

    [HumansTheory]
    [InlineData(39999999, "not a member's account")]
    [InlineData(42000000, "not a member's account")]
    [InlineData(41999999, "0 contacts in Holded")]
    [InlineData(40000000, "0 contacts in Holded")]
    public async Task Link_WrongAccount_IsRefused(int account, string why) =>
        (await LinkByHandAsync(account)).ErrorMessage.Should().Contain(why);

    private Task<CreditorLinkResult> UnlinkAsync() =>
        MakeService().As(Caller, Guid.NewGuid()).ClearCreditorContactAsync(_member);

    [HumansFact]
    public async Task Unlink_NeverPaid_RemovesTheLink()
    {
        await LinkAsync(_member, "c1");
        await PaidAsync(withdrawnAt: Now);

        (await UnlinkAsync()).Should().Be(CreditorLinkResult.Success);

        (await LinkedAccountAsync()).Should().BeNull();
    }

    [HumansFact]
    public async Task Unlink_PaidMember_IsRefused()
    {
        await LinkAsync(_member, "c1");
        await PaidAsync();

        (await UnlinkAsync()).ErrorMessage.Should().Contain("permanent");

        (await LinkedAccountAsync()).Should().Be(Account);
    }

    [HumansFact]
    public async Task Unlink_FinanceAdmin_IsDenied()
    {
        await LinkAsync(_member, "c1");
        _roles.IsUserAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        _roles.HasActiveRoleAsync(Arg.Any<Guid>(), FinanceRoles.FinanceAdmin, Arg.Any<CancellationToken>()).Returns(true);

        await FluentActions.Awaiting(UnlinkAsync).Should().ThrowAsync<AccessDeniedException>();

        (await LinkedAccountAsync()).Should().Be(Account);
    }

    private const string ChangedIban = "IBAN from DE89****000 to ES91****332";

    private async Task<IReadOnlyList<FrozenPayee>> FrozenAsync() => await MakeService().GetFrozenPayeesAsync();

    [HumansTheory]
    [InlineData("Ana García", OtherIban, ChangedIban)]
    [InlineData("Ana Garcia", Iban, "name from \"Ana Garcia\" to \"Ana García\"")]
    public async Task NightlySync_DetailsChanged_Freezes(string name, string iban, string change)
    {
        await LinkAsync(_member, "c1");
        Contacts(Contact("c1", Account, name, iban));

        await MakeService().SyncCreditorContactsAsync();

        await NoContactUpdatedAsync();
        (await FrozenAsync()).Select(f => (f.SupplierAccountNum, f.UserId, f.Change)).Should().Equal((Account, _member, change));
        (await MakeService().ListCreditorAccountsAsync()).Accounts.Should().ContainSingle().Which.NotPayableReason
            .Should().Contain("frozen until a finance admin confirms").And.Contain(change);
    }

    [HumansFact]
    public async Task NightlySync_FirstIban_CopiesItWithoutFreezing()
    {
        await LinkAsync(_member, "c1");
        Contacts(Contact("c1", Account, iban: null));

        (await FrozenAsync()).Should().BeEmpty();
        await MakeService().SyncCreditorContactsAsync();

        await _write.Received(1).UpdateContactIdentityAsync("c1", Account, null, Iban, Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(FinanceAuditActions.HoldedCreditorContactUpdated, Arg.Any<string>(), _member,
            Arg.Is<string>(d => d.Contains("(none)") && !d.Contains(Iban)), Service.CreditorContactSyncJobName, _member, Arg.Any<string?>());
    }

    private Task<CreditorLinkResult> ConfirmAsync(string change = ChangedIban) =>
        MakeService().As(Caller, Guid.NewGuid()).ConfirmPayeeChangeAsync(_member, change);

    private async Task ChangedIbanAsync()
    {
        await LinkAsync(_member, "c1");
        Contacts(Contact("c1", Account, iban: OtherIban));
    }

    [HumansFact]
    public async Task Confirm_ChangedIban_LiftsFreeze()
    {
        await ChangedIbanAsync();
        _write.When(w => w.UpdateContactIdentityAsync("c1", Account, null, Iban, Arg.Any<CancellationToken>()))
            .Do(_ => Contacts(Contact("c1", Account)));

        (await ConfirmAsync()).Should().Be(CreditorLinkResult.Success);

        await _write.Received(1).UpdateContactIdentityAsync("c1", Account, null, Iban, Arg.Any<CancellationToken>());
        // The overload without a job name: the entry names the signed-in admin.
        await _audit.Received(1).LogAsync(FinanceAuditActions.HoldedCreditorContactUpdated, Arg.Any<string>(), _member,
            Arg.Is<string>(d => d.Contains(ChangedIban)), _member, Arg.Any<string?>());
        (await FrozenAsync()).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Confirm_HoldedRefuses_StaysFrozen()
    {
        await ChangedIbanAsync();
        _write.UpdateContactIdentityAsync(default!, default, default, default)
            .ThrowsAsyncForAnyArgs(new HoldedPermanentException("no"));

        (await ConfirmAsync()).ErrorMessage.Should().Contain("Holded did not accept the change");

        (await FrozenAsync()).Should().ContainSingle();
        _audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task Confirm_ReadBackFails_AuditsAsUnverified()
    {
        await ChangedIbanAsync();
        // Holded took the update and the mirror shows it; reading the contact back afterwards failed.
        _write.When(w => w.UpdateContactIdentityAsync("c1", Account, null, Iban, Arg.Any<CancellationToken>()))
            .Do(_ =>
            {
                Contacts(Contact("c1", Account));
                throw new HoldedTransientException("no");
            });

        (await ConfirmAsync()).ErrorMessage.Should().Contain("copied to Holded").And.Contain("could not be read back");

        await _audit.Received(1).LogAsync(FinanceAuditActions.HoldedCreditorContactUpdated, Arg.Any<string>(), _member,
            Arg.Is<string>(d => d.Contains(ChangedIban)), _member, Arg.Any<string?>());
    }

    [HumansFact]
    public async Task Confirm_DetailsChangedAgain_WritesNothing()
    {
        await ChangedIbanAsync();

        (await ConfirmAsync("IBAN from DE89****000 to FR14****606")).ErrorMessage.Should().Contain("changed again");

        await NoContactUpdatedAsync();
    }

    [HumansFact]
    public async Task Confirm_NotFinanceAdmin_IsDenied()
    {
        await ChangedIbanAsync();
        _roles.IsUserAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);

        await FluentActions.Awaiting(() => ConfirmAsync()).Should().ThrowAsync<AccessDeniedException>();

        await NoContactUpdatedAsync();
    }

    [HumansTheory]
    [InlineData(Iban, Iban)]
    [InlineData(null, OtherIban)]
    public async Task NightlySync_NothingToCarry_WritesNothing(string? inHumans, string inHolded)
    {
        await LinkAsync(_member, "c1");
        _paymentDetails.GetIbanAsync(_member, Arg.Any<CancellationToken>()).Returns(inHumans);
        Contacts(Contact("c1", Account, iban: inHolded));

        await MakeService().SyncCreditorContactsAsync();

        await NoContactUpdatedAsync();
    }

    [HumansTheory]
    [InlineData(false, Account)]
    [InlineData(true, null)]
    public async Task NightlySync_NoKeyOrNoAccountYet_WritesNothing(bool configured, int? account)
    {
        await LinkAsync(_member, "c1", account);
        _holded.IsConfigured.Returns(configured);
        Contacts(Contact("c1", account, iban: null));

        await MakeService().SyncCreditorContactsAsync();

        await NoContactUpdatedAsync();
    }

    [HumansFact]
    public async Task NightlySync_AccountOfTwoMembers_WritesNothing()
    {
        await LinkAsync(_member, "c1");
        await LinkAsync(Guid.NewGuid(), "c1");
        Contacts(Contact("c1", Account, iban: null));

        await MakeService().SyncCreditorContactsAsync();

        await NoContactUpdatedAsync();
    }

    private Task<SepaPayoutPreview> PreviewAsync() =>
        MakeService().As(Caller, Guid.NewGuid()).PreviewSepaPayoutAsync([new SepaPayoutSelection(Account, 100m)], 1000m);

    [HumansFact]
    public async Task Payout_IbanChanged_IsRefused()
    {
        await ChangedIbanAsync();

        (await PreviewAsync()).ErrorMessage.Should().Contain("frozen").And.Contain(ChangedIban);

        await NoContactUpdatedAsync();
    }

    [HumansFact]
    public async Task Payout_FirstIban_IsPaid()
    {
        await LinkAsync(_member, "c1");
        Contacts(Contact("c1", Account, iban: null));
        _write.When(w => w.UpdateContactIdentityAsync("c1", Account, null, Iban, Arg.Any<CancellationToken>()))
            .Do(_ => Contacts(Contact("c1", Account)));

        var preview = await PreviewAsync();

        preview.ErrorMessage.Should().BeNull();
        preview.Lines.Should().ContainSingle().Which.IbanMasked.Should().Be(IbanFormatter.Mask(Iban));
    }

    [HumansFact]
    public async Task Payout_HoldedRefusesTheUpdate_PaysNobody()
    {
        await LinkAsync(_member, "c1");
        Contacts(Contact("c1", Account, iban: null));
        _write.UpdateContactIdentityAsync(default!, default, default, default)
            .ThrowsAsyncForAnyArgs(new HoldedPermanentException("no"));

        (await PreviewAsync()).ErrorMessage.Should().Contain("on account 41000004").And.Contain("no payout was made");
    }

    [HumansFact]
    public async Task Payout_FirstIbanNotReadBack_PaysNobody()
    {
        await LinkAsync(_member, "c1");
        // Holded takes the update, but re-reading the contacts afterwards failed: they still show no IBAN.
        Contacts(Contact("c1", Account, iban: null));

        (await PreviewAsync()).ErrorMessage.Should().Contain("41000004").And.Contain("no IBAN");
    }

    [HumansFact]
    public async Task Payout_OtherMembers_AreNotUpdated()
    {
        await LinkAsync(_member, "c1", 41000009);
        Contacts(Contact("c1", 41000009, iban: null));

        await PreviewAsync();

        await NoContactUpdatedAsync();
    }
}
