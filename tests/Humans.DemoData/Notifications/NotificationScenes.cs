using Humans.DemoData.Telling;
using Humans.Notifications.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Notifications;

/// <summary>People look at the bell. Everything in it was sent by what happened elsewhere in the story.</summary>
internal static class NotificationScenes
{
    private const int AFew = 2;

    public static readonly IReadOnlyList<Scene> All =
    [
        .. NotificationPlans.All.Select(plan => new Scene(plan.Day, "People look at the bell", world => LookAsync(world, plan)) { Time = new LocalTime(21, 45) }),
    ];

    private static Task LookAsync(World world, LookPlan plan) => world.AsAsync(world.Cast[plan.Person], async services =>
    {
        var bell = services.GetRequiredService<INotificationInboxService>();
        var unread = (await bell.GetInboxAsync()).Unread.OrderBy(n => n.CreatedAt).Select(n => n.Id);
        List<Guid> read = [.. plan.ReadsAll ? unread : unread.Take(AFew)];
        World.Require(read.Count == 0 || await bell.MarkReadAsync(read), $"{plan.Person} could not mark anything as read.");
    });
}
