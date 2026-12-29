using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Workgroups.Domain;
using Humans.Workgroups.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Workgroups;

/// <summary>Plays every step of every working group on its day, as the person who took it.</summary>
internal static class WorkgroupScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        new(-480, "The secretary chooses a folder for the working groups", world => AsAsync(world, NamedPeople.Secretary, async groups =>
            Done(await groups.SetRootDriveFolderIdAsync("https://drive.google.com/drive/folders/Grupos-de-trabajo"), "choose the folder"))),

        .. WorkgroupPlans.All.SelectMany(plan => plan.Steps
            .Select((step, i) => new Scene(step.Day, $"{plan.Name}: {step.GetType().Name}", world => PlayAsync(world, plan, step)) { Time = new LocalTime(11, 0).PlusMinutes(i * 7) })
            .Prepend(new Scene(plan.Day, $"{plan.Name}: asked for", world => ApplyAsync(world, plan)) { Time = new LocalTime(10, 30) })),

        .. new[] { WorkgroupPlans.Reminded, -75 }.Select(day =>
            new Scene(day, "The app reminds working groups", world => world.RunJobAsync("workgroups-rhythm")) { Time = new LocalTime(23, 0) }),
    ];

    private static Task ApplyAsync(World world, GroupPlan plan)
    {
        var application = new WorkgroupApplication(plan.Name, plan.Purpose, plan.Deliverable, plan.Kind, plan.Audience, DateOf(world, plan.Due),
            plan.Discord, plan.Second is null ? null : world.Cast[plan.Second].Id, plan.IsSensitive);
        return AsAsync(world, plan.IsOlder ? NamedPeople.Secretary : plan.Lead, async groups => world.Cast.Add(KeyOf(plan), plan.IsOlder
            ? Done(await groups.RegisterExistingAsync(new WorkgroupBootstrap(application, world.Cast[plan.Lead].Id, world.At(plan.Day - 300, LocalTime.Noon))), "write down the group")
            : Done(await groups.ApplyAsync(application), "ask for the group")));
    }

    private static Task PlayAsync(World world, GroupPlan plan, Step step) => AsAsync(world, step.Who, async groups =>
    {
        var group = world.Cast.Id(KeyOf(plan));
        var what = $"{step} for {plan.Name}";
        switch (step)
        {
            case Decide decide:
                Done(await DecideAsync(groups, group, decide), what);
                break;
            case GoogleGroup address:
                Done(await groups.SetGoogleGroupAsync(group, address.Name), what);
                break;
            case Join join:
                Done(await groups.JoinAsync(group), what);
                break;
            case TurnDown turnDown:
                Done(await groups.DeclineMemberAsync(group, world.Cast[turnDown.Person].Id), what);
                break;
            case Leave:
                Done(await groups.LeaveAsync(group, replacementCoordinatorUserId: null), what);
                break;
            case Lead lead:
                Done(await groups.SetCoordinatorsAsync(group, [.. lead.Coordinators.Select(c => world.Cast[c].Id)]), what);
                break;
            case ChangeScope change:
                Done(await groups.EditRegisterAsync(group, new WorkgroupRegisterEdit(plan.Name, plan.Purpose, change.Deliverable, plan.Kind, plan.Audience,
                    DateOf(world, change.Due), plan.Discord, plan.IsSensitive)), what);
                break;
            case Tell tell:
                Done(await groups.AddLogEntryAsync(group, new WorkgroupLogEntrySave(tell.Kind, world.Today, tell.Title, tell.Text,
                    tell.Meeting is null ? null : world.Cast.Id(MeetingOf(plan, tell.Meeting)))), what);
                break;
            case AskHowItGoes ask:
                Done(await groups.RequestStatusAsync(group, ask.Question), what);
                break;
            case Meet meet:
                var starts = world.At(meet.On, new LocalTime(19, 0));
                world.Cast.Add(MeetingOf(plan, meet.Title), Done(await groups.CreateMeetingAsync(group, new WorkgroupMeetingSave(meet.Title, starts, starts + Duration.FromMinutes(75),
                    meet.Place, meet.Link, meet.IsPublic, meet.About, meet.IsWeekly ? "FREQ=WEEKLY;COUNT=20" : null, meet.IsWeekly ? World.Zone.Id : null)), what));
                break;
            default:
                await PlayPaperAsync(world, plan, step, groups, group);
                break;
        }

        if (step is Join { LetInBy: { } host })
        {
            await AsAsync(world, host, async hosts => Done(await hosts.ApproveMemberAsync(group, world.Cast[step.Who].Id), what));
        }
    });

    private static async Task PlayPaperAsync(World world, GroupPlan plan, Step step, IWorkgroupService groups, Guid group)
    {
        var what = $"{step} for {plan.Name}";
        switch (step)
        {
            case Write write:
                world.Cast.Add(PaperOf(plan, write.Paper), Done(await groups.CreateDocumentAsync(group, new WorkgroupDocumentSave(write.Paper, write.Kind, write.Text)), what));
                break;
            case Publish publish:
                Done(await groups.PublishDocumentAsync(world.Cast.Id(PaperOf(plan, publish.Paper))), what);
                break;
            case Ask ask:
                Done(await groups.OpenCommentsAsync(world.Cast.Id(PaperOf(plan, ask.Paper)),
                    new WorkgroupCommentWindow(world.Now, world.At(ask.Until, new LocalTime(20, 0)), ask.About)), what);
                break;
            case Comment comment:
                world.Cast.Add(CommentOf(plan, comment.Paper, comment.Who), Done(await groups.AddCommentAsync(world.Cast.Id(PaperOf(plan, comment.Paper)), comment.About, comment.Text), what));
                break;
            case Answer { To: "Order" } answer:
                Done(await groups.RespondToCategoryAsync(world.Cast.Id(PaperOf(plan, answer.Paper)), answer.To, answer.Disposition, answer.Text), what);
                break;
            case Answer answer:
                Done(await groups.RespondToCommentAsync(world.Cast.Id(CommentOf(plan, answer.Paper, answer.To)), answer.Disposition, answer.Text), what);
                break;
            case Hide hide:
                Done(await groups.HideCommentAsync(world.Cast.Id(CommentOf(plan, hide.Paper, hide.From)), hide.Reason), what);
                break;
            case Deliver deliver:
                Done(await groups.DeliverDocumentAsync(world.Cast.Id(PaperOf(plan, deliver.Paper))), what);
                break;
            case Judge judge:
                Done(await groups.RecordDispositionAsync(world.Cast.Id(PaperOf(plan, judge.Paper)), judge.Disposition, judge.Text), what);
                break;
            case Finish finish:
                Done(await groups.MarkDoneAsync(group, finish.Reason), what);
                break;
            default:
                throw new InvalidOperationException($"Nobody knows how to play {what}.");
        }
    }

    private static async Task<WorkgroupMutationResult> DecideAsync(IWorkgroupService groups, Guid group, Decide decide) => decide.Status switch
    {
        WorkgroupStatus.Active when (await groups.GetByIdAsync(group))!.Status is WorkgroupStatus.Dormant => await groups.ReactivateAsync(group),
        WorkgroupStatus.Active => await groups.RegisterAsync(group),
        WorkgroupStatus.Referred => await groups.ReferAsync(group, decide.Reasons),
        WorkgroupStatus.Refused => await groups.RefuseAsync(group, decide.Reasons!),
        WorkgroupStatus.Withdrawn => await groups.WithdrawAsync(group, decide.Reasons!),
        _ => await groups.CloseAsync(group, decide.Reasons!),
    };

    private static Task AsAsync(World world, string who, Func<IWorkgroupService, Task> act) =>
        world.AsAsync(world.Cast[who], services => act(services.GetRequiredService<IWorkgroupService>()));

    private static LocalDate? DateOf(World world, int? day) => day is { } days ? world.Gate.PlusDays(days) : null;

    private static string KeyOf(GroupPlan plan) => $"workgroup:{plan.Key}";
    private static string MeetingOf(GroupPlan plan, string title) => $"{KeyOf(plan)}:meeting:{title}";
    private static string PaperOf(GroupPlan plan, string title) => $"{KeyOf(plan)}:paper:{title}";
    private static string CommentOf(GroupPlan plan, string paper, string who) => $"{PaperOf(plan, paper)}:{who}";

    private static void Done(WorkgroupMutationResult result, string what) =>
        World.Require(result.Refusal is null, $"The app would not {what}: {result.Refusal?.Key}.");

    private static T Done<T>(WorkgroupMutationResult<T> result, string what)
    {
        Done((WorkgroupMutationResult)result, what);
        return result.Value!;
    }
}
