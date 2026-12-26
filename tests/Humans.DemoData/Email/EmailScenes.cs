using System.Globalization;
using System.Net;
using AngleSharp.Html.Parser;
using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Email.Contracts;
using Humans.Email.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Email;

/// <summary>
/// People write to each other, choose what they want to hear about, and sign up for the newsletter. Sending stops once,
/// and two addresses refuse their mail.
/// </summary>
internal static class EmailScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        .. EmailPlans.Messages.Select((plan, i) => new Scene(plan.Day, "Somebody writes to somebody else", world => WriteAsync(world, plan))
        {
            Time = new LocalTime(9 + i % 12, 25),
        }),
        .. EmailPlans.Choices.Select(plan => new Scene(plan.Day, "Somebody chooses what mail they get", world => ChooseAsync(world, plan))
        {
            Time = new LocalTime(20, 40),
        }),

        new(EmailPlans.Misspelt.Day, "An address is copied down wrong", world => world.AsVisitorAsync(services =>
        {
            services.GetRequiredService<PretendPostOffice>().Refuse(EmailPlans.Misspelt.Address, EmailPlans.NoSuchMailbox);
            return Task.FromResult(true);
        })),
        .. EmailPlans.Newsletter.Select(plan => new Scene(plan.Day, "People sign up for the newsletter", world => SignUpAsync(world, plan))
        {
            Time = new LocalTime(17, 0),
        }),
        .. EmailPlans.Newsletter.Where(p => p.ConfirmedOn is not null).Select(plan =>
            new Scene(plan.ConfirmedOn!.Value, "Somebody confirms the newsletter", world => ConfirmAsync(world, plan)) { Time = new LocalTime(19, 30) }),
        new(-86, "Somebody unsubscribes from a mail", UnsubscribeAsync),

        new(EmailPlans.MailboxFullFrom, "Somebody's mailbox is full", world => world.AsVisitorAsync(services =>
        {
            services.GetRequiredService<PretendPostOffice>().Refuse(world.Cast[EmailPlans.FullsTheirMailbox].Email, EmailPlans.FullMailbox);
            return Task.FromResult(true);
        })),

        new(-192, "The founder stops all mail", world => SwitchAsync(world, "Pause")) { Time = new LocalTime(22, 10) },
        new(-191, "Mail goes out again", world => SwitchAsync(world, "Resume")) { Time = new LocalTime(8, 15) },
    ];

    private static async Task WriteAsync(World world, MessagePlan plan)
    {
        var browser = await world.BrowseAsync(world.Cast[plan.From]);
        await browser.SubmitAsync($"/Email/SendMessage/{world.Cast[plan.To].Id}", "form[action*='/Email/SendMessage/']",
            ("Message", plan.Text), ("IncludeContactInfo", plan.SharesAddress ? "true" : "false"));
    }

    private static Task ChooseAsync(World world, ChoicePlan plan) => world.AsAsync(world.Cast[plan.Person], async services =>
    {
        var outcome = await services.GetRequiredService<ICommunicationPreferenceManagement>()
            .UpdateOwnPreferenceAsync(plan.Category, optedOut: !plan.Email, inboxEnabled: plan.Alert, "Profile");
        World.Require(outcome == PreferenceUpdateOutcome.Success, $"{plan.Person} could not change {plan.Category}: {outcome}.");
    });

    private static async Task SwitchAsync(World world, string button)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        await browser.SubmitAsync("/Settings", $"form[action$='/EmailOutbox/{button}']");
    }

    /// <summary>The founder types in what people wrote on the list. The boxes start as a new account's would.</summary>
    private static async Task SignUpAsync(World world, NewsletterPlan plan)
    {
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
        (string, string)[] filled = [("Email", plan.Address), ("Name", plan.Name), ("Language", plan.Language)];
        await browser.SubmitAsync("/Email/NewsletterSignup", "form[action$='/NewsletterSignup']",
            plan.WantsNews ? [.. filled, ("Categories", nameof(MessageCategory.Marketing))] : filled);
    }

    private static async Task ConfirmAsync(World world, NewsletterPlan plan)
    {
        await world.RunJobAsync("email-outbox-process");
        var letter = await world.AsVisitorAsync(services => Task.FromResult(services.GetRequiredService<PretendPostOffice>().LastTo(plan.Address)))
            ?? throw new InvalidOperationException($"No mail reached {plan.Name}.");
        var mail = await new HtmlParser().ParseDocumentAsync(letter.Html);
        var link = mail.QuerySelector("a[href*='/Email/Newsletter/']")?.GetAttribute("href")
            ?? throw new InvalidOperationException($"The mail \"{letter.Subject}\" to {plan.Name} has no link to press.");
        using var browser = world.NewBrowser(plan.Name);
        await browser.SubmitAsync(new Uri(link).PathAndQuery, "form[method='post']:has(button.btn-lg)");
    }

    /// <summary>Their mail app's own button, which reads the address from the mail's headers. System mail has none.</summary>
    private static Task UnsubscribeAsync(World world) => world.AsVisitorAsync(async services =>
    {
        const string Start = "?token=";
        var post = services.GetRequiredService<PretendPostOffice>();
        var header = Enumerable.Range(80, 50)
            .Select(n => post.LastTo(world.Cast[string.Create(CultureInfo.InvariantCulture, $"person-{n:000}")].Email)?.Headers?.GetValueOrDefault("List-Unsubscribe"))
            .First(h => h is not null)!;
        var token = header[(header.IndexOf(Start, StringComparison.Ordinal) + Start.Length)..header.IndexOf('>', StringComparison.Ordinal)];
        var result = await services.GetRequiredService<IUnsubscribeService>().ConfirmUnsubscribeAsync(WebUtility.UrlDecode(token), "OneClick");
        World.Require(result.IsValid, "The unsubscribe button does nothing.");
        return result;
    });
}
