using Humans.Base.Demo;
using Humans.Tickets.Contracts;
using Humans.Tickets.Services.Checkout;
using Humans.Tickets.Services.Delivery;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Tickets.Services.Demo;

/// <summary>The moment the story is telling, so a sale can have happened weeks ago.</summary>
internal sealed class DemoClock : IClock
{
    public Instant Now { get; set; }

    /// <summary>A moment later on each read, so the steps of one action keep their order on the timeline.</summary>
    public Instant GetCurrentInstant() => Now += Duration.FromMilliseconds(1);
}

/// <summary>
/// The checkout on the story's own clock. It starts no background mail run, which would save the same ticket while the
/// story's next step changes it: the story delivers each order itself.
/// </summary>
internal sealed record DemoCheckout(DemoClock Clock, ITicketSeeding Checkout, TicketDeliveryService Delivery)
{
    public static DemoCheckout Create(IServiceProvider services)
    {
        var clock = new DemoClock();
        var checkout = ActivatorUtilities.CreateInstance<TicketCheckoutService>(services, clock, Array.Empty<ITicketDelivery>());
        return new DemoCheckout(clock, checkout, ActivatorUtilities.CreateInstance<TicketDeliveryService>(services, clock, checkout));
    }
}

internal static class TicketsDemoRegistration
{
    /// <summary>The demo platform and the story that sells through it; neither exists in Production.</summary>
    public static void AddTicketsDemo(this IServiceCollection services, IConfiguration configuration)
    {
        if (!DemoRegistration.IsDemoEnvironment(configuration))
            return;
        services.AddScoped<DemoTicketingPlatform>();
        services.AddScoped<ITicketingPlatform>(sp => sp.GetRequiredService<DemoTicketingPlatform>());
        services.AddScoped(DemoCheckout.Create);
        services.AddDemoStory<TicketsDemoStory>(configuration);
        services.AddScoped<ITicketArchiveDemoWrites, TicketArchiveDemoWrites>();
        services.AddDemoStory<TicketArchiveDemoStory>(configuration);
    }
}
