using Humans.DemoData.People;
using Humans.DemoData.Shifts;

namespace Humans.DemoData.Notifications;

/// <summary>
/// Somebody looks at the bell. The app shows thirty days, so only the last weeks matter.
/// <paramref name="ReadsAll"/> leaves nothing unread; the others follow the oldest few.
/// </summary>
internal sealed record LookPlan(int Day, string Person, bool ReadsAll);

internal static class NotificationPlans
{
    private const int LastDay = -71;

    /// <summary>Those who look every few days. Everybody else looks after their last signup, or never.</summary>
    private static readonly string[] Regulars = [NamedPeople.Keen, NamedPeople.Secretary, NamedPeople.ShiftsAdmin, "gate-lead"];

    public static readonly IReadOnlyList<LookPlan> All =
    [
        .. Regulars.SelectMany(person => new[] { -98, -91, -84, -77, -72 }.Select(day => new LookPlan(day, person, ReadsAll: true))),
        new(-80, NamedPeople.Chair, ReadsAll: false),
        .. SignupPlans.All.Where(s => !s.Rota.IsLastYear)
            .GroupBy(s => s.Person)
            .Where(g => g.Key.Role is not (NamedPeople.LongName or NamedPeople.Chair or NamedPeople.Volunteer) && !Regulars.Contains(g.Key.Role, StringComparer.Ordinal))
            .Select(g => new LookPlan(Math.Min(g.Max(s => s.On) + 2, LastDay), g.Key.Role, g.Key.Number % 2 == 0)),
    ];
}
