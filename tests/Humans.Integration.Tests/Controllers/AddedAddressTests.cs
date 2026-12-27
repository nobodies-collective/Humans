using AwesomeAssertions;
using Humans.AuditLog.Data;
using Humans.Integration.Tests.Infrastructure;
using Humans.Users;
using Humans.Users.Contracts;
using Humans.Users.Data;
using Humans.Users.Domain;
using Humans.Users.Helpers;
using Humans.Users.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.Controllers;

/// <summary>An address a person adds to their own account, up to the button behind the emailed link.</summary>
public sealed class AddedAddressTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string Address = "nova@example.org";
    private const string EmailsPage = "/Profile/Me/Emails";
    private const string ErasedPage = "/Users/Admin/ErasedAddresses";

    [HumansFact(Timeout = 60000)]
    public async Task Confirm_LinkOpened_WaitsForButton()
    {
        var link = await AddAddressAsync(await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Volunteer));

        using (await Client.GetAsync(link)) { }
        (await IsConfirmedAsync()).Should().BeFalse("mail scanners open links, so opening one changes nothing");

        await PressAsync(Client, link);
        (await IsConfirmedAsync()).Should().BeTrue();
    }

    [HumansFact(Timeout = 60000)]
    public async Task Confirm_SomebodyElsesSession_ChangesNothing()
    {
        var link = await AddAddressAsync(await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Volunteer));
        using var other = await SignInAsync("coordinator");

        (await other.GetStringAsync(link)).Should().NotContain(Address, "nothing about the address is shown to another account");
        await PressAsync(other, link);

        (await IsConfirmedAsync()).Should().BeFalse("the link proves the mailbox, only the session proves the account");
    }

    [HumansFact(Timeout = 60000)]
    public async Task Merge_AddressOnOtherAccount_KeepsTheChosen()
    {
        var otherId = await Factory.SignInAsFullyOnboardedAsync(Client, "coordinator");
        await PressAsync(Client, await AddAddressAsync(otherId));
        using var browser = NewBrowser();
        var askingId = await Factory.SignInAsFullyOnboardedAsync(browser, DevPersona.Volunteer);
        var link = await AddAddressAsync(askingId, browser);

        await browser.PostFormAsync(link, "/Users/Emails/Merge", ("token", TokenOf(link)));
        (await StateAsync(otherId)).Should().Be(UserState.Active, "both accounts are filled in, so the person has to choose");

        await browser.PostFormAsync(link, "/Users/Emails/Merge", ("token", TokenOf(link)), ("keepUserId", askingId.ToString()));

        (await StateAsync(otherId)).Should().Be(UserState.Merged);
        using var scope = Factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<UsersDbContext>().UserEmails.SingleAsync(e => e.Email == Address))
            .UserId.Should().Be(askingId, "a confirmed address belongs to one account only (Users-5)");
    }

    [HumansFact(Timeout = 60000)]
    public async Task Confirm_OnErasedList_RefusedUntilRemoved()
    {
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
            db.ErasedAddresses.Add(new ErasedAddress
            {
                Fingerprint = ErasedAddressFingerprint.Compute(Address),
                ErasedOn = new LocalDate(2026, 3, 1),
            });
            await db.SaveChangesAsync();
        }
        var userId = await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Volunteer);
        await PressAsync(Client, await AddAddressAsync(userId));
        (await PendingIdAsync(userId)).Should().BeNull("an erased address does not come back by being added (Users-13)");
        using var admin = await SignInAsync(DevPersona.Admin.Slug);

        await admin.PostFormAsync(ErasedPage, $"{ErasedPage}/Remove", ("email", " NOVA@example.org "));

        await PressAsync(Client, await AddAddressAsync(userId));
        (await IsConfirmedAsync()).Should().BeTrue();
        using var after = Factory.Services.CreateScope();
        (await after.ServiceProvider.GetRequiredService<AuditLogDbContext>().AuditLogEntries
                .SingleAsync(a => a.Action == UsersAuditActions.ErasedAddressRemoved.Name))
            .Description.Should().NotContainEquivalentOf(Address, "the log must not bring back what was erased");
    }

    private HttpClient NewBrowser() => Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpClient> SignInAsync(string slug)
    {
        var browser = NewBrowser();
        await Factory.SignInAsFullyOnboardedAsync(browser, slug);
        return browser;
    }

    /// <summary>Adds the address on the person's own page.</summary>
    /// <returns>The link they are sent.</returns>
    private async Task<string> AddAddressAsync(Guid userId, HttpClient? browser = null)
    {
        await (browser ?? Client).PostFormAsync(EmailsPage, $"{EmailsPage}/Add", ("NewEmail", Address));
        var token = EmailConfirmationService.CreateToken(
            Factory.Services.GetRequiredService<IDataProtectionProvider>(), userId, (await PendingIdAsync(userId))!.Value);
        return $"/Users/Emails/Confirm?token={Uri.EscapeDataString(token)}";
    }

    private static Task<HttpResponseMessage> PressAsync(HttpClient browser, string link) =>
        browser.PostFormAsync(link, "/Users/Emails/Confirm", ("token", TokenOf(link)));

    private static string TokenOf(string link) => Uri.UnescapeDataString(link[(link.IndexOf('=', StringComparison.Ordinal) + 1)..]);

    private async Task<Guid?> PendingIdAsync(Guid userId)
    {
        using var scope = Factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<UsersDbContext>().UserEmails
            .SingleOrDefaultAsync(e => e.UserId == userId && e.Email == Address))?.Id;
    }

    private async Task<bool> IsConfirmedAsync()
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UsersDbContext>().UserEmails
            .AnyAsync(e => e.Email == Address && e.IsVerified);
    }

    private async Task<UserState> StateAsync(Guid userId)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UsersDbContext>().Users
            .Where(u => u.Id == userId).Select(u => u.State).SingleAsync();
    }
}
