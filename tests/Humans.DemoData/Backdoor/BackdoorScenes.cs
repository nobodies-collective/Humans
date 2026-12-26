using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AngleSharp.Dom;
using Humans.Backdoor.Services;
using Humans.DemoData.Telling;
using Microsoft.AspNetCore.WebUtilities;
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

    /// <summary>The person presses Allow, and the app trades what it gets back for its own way in.</summary>
    private static async Task ConnectAsync(World world, ConnectionPlan plan)
    {
        var secret = $"{plan.App}/{plan.Person}/{plan.Day.ToString(CultureInfo.InvariantCulture)}".PadRight(64, '-').Replace('/', '.').Replace(':', '.');
        var challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(secret)));
        var browser = await world.BrowseAsync(world.Cast[plan.Person]);
        var back = await browser.LeaveAsync(
            $"/Backdoor/OAuth/Authorize?response_type=code&client_id={Uri.EscapeDataString(plan.App)}&redirect_uri={Uri.EscapeDataString(plan.ReturnAddress)}&code_challenge={challenge}&code_challenge_method=S256",
            "form[action$='/OAuth/Authorize']", ("decision", "allow"));
        var code = QueryHelpers.ParseQuery(back.Query)["code"].ToString();

        using var app = world.NewBrowser(plan.App);
        await app.PostAsync("/api/backdoor/oauth/token",
            ("grant_type", "authorization_code"), ("client_id", plan.App), ("redirect_uri", plan.ReturnAddress), ("code", code), ("code_verifier", secret));
    }
}
