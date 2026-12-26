using System.Globalization;
using Humans.Campaigns.Services;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Campaigns;

/// <summary>The founder hands out codes, one team after the other. The ticket team asks the shop for some of them.</summary>
internal static class CampaignScenes
{
    private const string Admin = "/Campaigns/Admin";

    public static readonly IReadOnlyList<Scene> All =
    [
        .. CampaignPlans.All.Select(plan => new Scene(plan.Day, "The founder prepares codes to hand out", world => WriteAsync(world, plan))),
        .. CampaignPlans.All.Where(p => p.FromShop is not null).Select(plan =>
            new Scene(plan.FromShop!.Value.Day, "The ticket shop makes discount codes", world => GenerateAsync(world, plan))),
        .. CampaignPlans.All.Where(p => p.Started is not null).Select(plan =>
            new Scene(plan.Started!.Value, "The codes are ready", world => PressAsync(world, plan, "Activate"))),
        .. CampaignPlans.All.SelectMany(plan => plan.Waves.Select((wave, i) =>
            new Scene(wave.Day, "A team gets its codes", world => SendAsync(world, plan, wave.Team)) { Time = new LocalTime(11, 0).PlusMinutes(i * 7) })),
        .. CampaignPlans.All.Where(p => p.SentAgain is not null).Select(plan =>
            new Scene(plan.SentAgain!.Value.Day, "Somebody asks for their code again", world => SendAgainAsync(world, plan)) { Time = new LocalTime(18, 0) }),
        .. CampaignPlans.All.Where(p => p.Finished is not null).Select(plan =>
            new Scene(plan.Finished!.Value, "All codes are out", world => PressAsync(world, plan, "Complete"))),
    ];

    private static async Task WriteAsync(World world, CampaignPlan plan)
    {
        var browser = await FounderAsync(world);
        var page = await browser.SubmitAsync($"{Admin}/Create", "form[action$='/Create']",
            ("title", plan.Title), ("description", plan.About), ("emailSubject", plan.Subject), ("emailBodyTemplate", plan.Message), ("replyToAddress", plan.AnswersTo ?? ""));
        world.Cast.Add(KeyOf(plan), Guid.Parse(page.Location.PathName.Split('/')[^1]));
        if (plan.Count == 0)
            return;

        // The page takes a file, and the story's browser can't choose one.
        await world.AsAsync(world.Cast[CampaignPlans.Writer], async services =>
        {
            var imported = await services.GetRequiredService<CampaignService>().ImportCodesAsync(world.Cast.Id(KeyOf(plan)), Enumerable.Range(1, plan.Count).Select(n => Code(plan.Prefix, n)));
            World.Require(imported.Success, $"The codes for {plan.Title} were not taken: {imported.ErrorKey}.");
        });
    }

    private static async Task GenerateAsync(World world, CampaignPlan plan)
    {
        var (_, count, percent) = plan.FromShop!.Value;
        var browser = await world.BrowseAsync(world.Cast[NamedPeople.TicketsAdmin]);
        await browser.SubmitAsync(PageOf(world, plan), "form[action$='/GenerateCodes']", ("count", $"{count}"), ("discountType", "Percentage"), ("discountValue", $"{percent}"));
    }

    private static async Task PressAsync(World world, CampaignPlan plan, string button) =>
        await (await FounderAsync(world)).SubmitAsync(PageOf(world, plan), $"form[action$='/{button}']");

    private static async Task SendAsync(World world, CampaignPlan plan, string team) =>
        await (await FounderAsync(world)).SubmitAsync($"{PageOf(world, plan)}/SendWave?teamId={world.Cast.Id(team)}", "form[action$='/SendWave']");

    private static async Task SendAgainAsync(World world, CampaignPlan plan)
    {
        var campaign = await world.AsAsync(world.Cast[CampaignPlans.Writer], services =>
            services.GetRequiredService<CampaignService>().GetDetailPageAsync(world.Cast.Id(KeyOf(plan))));
        var grant = campaign!.Campaign.Grants.Single(g => g.UserId == world.Cast[plan.SentAgain!.Value.Who].Id);
        await (await FounderAsync(world)).SubmitAsync(PageOf(world, plan), $"form[action$='/Grants/{grant.Id}/Resend']");
    }

    private static Task<Browser> FounderAsync(World world) => world.BrowseAsync(world.Cast[CampaignPlans.Writer]);

    private static string PageOf(World world, CampaignPlan plan) => $"{Admin}/{world.Cast.Id(KeyOf(plan))}";

    private static string KeyOf(CampaignPlan plan) => $"campaign:{plan.Key}";

    /// <summary>Looks drawn by lot, and is the same in every story.</summary>
    private static string Code(string prefix, int number)
    {
        const string letters = "ACDEFGHJKLMNPQRTUVWXY34679";
        var rest = 7_340_033L * (number + prefix.Length * 131) % 308_915_776L;
        var code = string.Concat(Enumerable.Range(0, 6).Select(_ =>
        {
            var letter = letters[(int)(rest % letters.Length)];
            rest /= letters.Length;
            return letter;
        }));
        return string.Create(CultureInfo.InvariantCulture, $"{prefix}-{code[..3]}-{code[3..]}");
    }
}
