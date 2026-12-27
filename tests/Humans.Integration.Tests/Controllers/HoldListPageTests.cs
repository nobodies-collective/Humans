using AwesomeAssertions;
using Humans.Consent.Data;
using Humans.Integration.Tests.Infrastructure;
using Humans.Users.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.Controllers;

public sealed class HoldListPageTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private const string HoldList = "/Consent/HoldList";
    private const string NameCheck = "/Consent/ReviewQueue/Names";

    [HumansFact(Timeout = 60000)]
    public async Task HoldList_NameMatches_ReviewerSeesNoNote()
    {
        var member = await AddMemberAsync("Nova", "Estrella");
        // The app reads its members at startup, so a second one sees the row written above.
        await using var app = Factory.WithWebHostBuilder(_ => { });
        using var admin = await SignInAsync(app, "admin");
        using var reviewer = await SignInAsync(app, "consent-admin");
        (await reviewer.GetStringAsync(NameCheck)).Should().NotContain(member);

        await admin.PostFormAsync(HoldList, $"{HoldList}/Add", ("Name", "NOVA ESTRELLA"), ("Note", "Banned in Nowhere"));

        (await admin.GetStringAsync(HoldList)).Should().Contain("Banned in Nowhere");
        (await reviewer.GetStringAsync(NameCheck)).Should().Contain(member, "the name matches (Consent-25)")
            .And.NotContain("Banned in Nowhere", "a reviewer never learns what the list says (Consent-26)");

        using var scope = app.Services.CreateScope();
        var entry = await scope.ServiceProvider.GetRequiredService<LegalDbContext>().HoldNames.Select(h => h.Id).SingleAsync();
        await admin.PostFormAsync(HoldList, $"{HoldList}/{entry}/Remove");
        (await reviewer.GetStringAsync(NameCheck)).Should().NotContain(member);
    }

    /// <summary>The volunteer persona under another name and as a real account: the name check leaves test accounts out.</summary>
    private async Task<string> AddMemberAsync(string firstName, string lastName)
    {
        var id = await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Volunteer);
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<UsersDbContext>().Users.Where(u => u.Id == id)
            .ExecuteUpdateAsync(u => u
                .SetProperty(x => x.FirstName, firstName)
                .SetProperty(x => x.LastName, lastName)
                .SetProperty(x => x.MarkedFakeAt, (Instant?)null));
        return id.ToString();
    }

    private static async Task<HttpClient> SignInAsync(WebApplicationFactory<Program> app, string persona)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        (await client.GetAsync($"/dev/login/{persona}")).Dispose();
        return client;
    }
}
