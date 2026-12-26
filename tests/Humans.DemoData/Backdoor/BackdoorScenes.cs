using AngleSharp.Dom;
using Humans.Backdoor.Services;
using Humans.DemoData.Telling;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Backdoor;

/// <summary>A few people let a script or an AI app act for them, and some take that back.</summary>
internal static class BackdoorScenes
{
    /// <summary>The app shows a key once. The story keeps it, as its owner does.</summary>
    private static readonly Texts Shown = [];

    public static readonly IReadOnlyList<Scene> All =
    [
        .. BackdoorPlans.Keys.Select(plan => new Scene(plan.Day, "Somebody makes a key for a script", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[plan.Owner]);
            Keep(plan, await browser.SubmitAsync("/Backdoor", "form[action$='/Backdoor/Create']", ("label", plan.Label)));
        }) { Time = new LocalTime(11, 10) }),
        .. BackdoorPlans.Keys.Where(p => p.RotatedOn is not null).Select(plan =>
            new Scene(plan.RotatedOn!.Value, "A key is replaced", async world => Keep(plan, await PressAsync(world, plan, "Rotate"))) { Time = new LocalTime(18, 20) }),
        .. BackdoorPlans.Keys.Where(p => p.RevokedOn is not null).Select(plan =>
            new Scene(plan.RevokedOn!.Value, "A key is taken back", world => PressAsync(world, plan, "Revoke")) { Time = new LocalTime(9, 35) }),
        .. BackdoorPlans.Keys.SelectMany(plan => plan.UsedOn.Select(day => new Scene(day, "A script uses its key", world => UseAsync(world, plan))
        {
            Time = new LocalTime(7, 5),
        })),

        .. BackdoorPlans.Connections.Select(plan => new Scene(plan.Day, "Somebody connects an app", world => ConnectAsync(world, plan))
        {
            Time = new LocalTime(21, 15),
        }),
        .. BackdoorPlans.Connections.Where(p => p.RevokedOn is not null).Select(plan =>
            new Scene(plan.RevokedOn!.Value, "Somebody disconnects an app", async world =>
            {
                var browser = await world.BrowseAsync(world.Cast[plan.Person]);
                await browser.SubmitAsync("/Backdoor", "form[action*='/Connections/'][action$='/Revoke']");
            })),
    ];

    private static void Keep(KeyPlan plan, IParentNode page) =>
        Shown[plan.Label] = page.QuerySelector(".alert-success code")?.TextContent
            ?? throw new InvalidOperationException($"The new key \"{plan.Label}\" was not shown.");

    private static async Task<IParentNode> PressAsync(World world, KeyPlan plan, string button)
    {
        var owner = world.Cast[plan.Owner];
        var key = await world.AsAsync(owner, async services =>
            (await services.GetRequiredService<IBackdoorApiKeyService>().ListAsync())
            .Single(k => !k.IsRevoked && string.Equals(k.Label, plan.Label, StringComparison.Ordinal)).Id);
        var browser = await world.BrowseAsync(owner);
        return await browser.SubmitAsync("/Backdoor", $"form[action$='/{key}/{button}']");
    }

    private static Task UseAsync(World world, KeyPlan plan) => world.AsVisitorAsync(async services =>
    {
        var owner = await services.GetRequiredService<IBackdoorApiKeyService>().ResolveOwnerAsync(Shown[plan.Label]);
        World.Require(owner is not null, $"The key \"{plan.Label}\" opens nothing.");
        return owner;
    });

    /// <summary>Not through the page: Allow sends the browser on to the app, which is not there.</summary>
    private static Task ConnectAsync(World world, ConnectionPlan plan) => world.AsAsync(world.Cast[plan.Person], async services =>
        World.Require(await services.GetRequiredService<IBackdoorConnectionService>().ApproveAsync(
            world.Cast[plan.Person].Id, plan.App, "http://localhost/mcp") is not null, $"{plan.Person} may not connect an app."));
}
