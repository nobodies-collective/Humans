using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Humans.Surveys.Contracts;
using Humans.Surveys.Domain;
using Humans.Surveys.Services;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Surveys;

/// <summary>Anybody writes a survey, whoever looks after them sends it out, and people answer in their own time.</summary>
internal static class SurveyScenes
{
    private static readonly Dictionary<(string Survey, int Place, string Language), int> Wrote = [];

    private const string Keeper = "consent-lead";

    /// <summary>The last day anything happens before the app opens.</summary>
    private const int Yesterday = -71;

    public static readonly IReadOnlyList<Scene> All =
    [
        .. SurveyPlans.All.Select(plan => new Scene(plan.Day, "Somebody writes a survey", world => WriteAsync(world, plan)) { Time = new LocalTime(19, 0) }),
        .. SurveyPlans.All.Where(p => p.Submitted is not null).Select(plan =>
            new Scene(plan.Submitted!.Value, "A survey is sent in", world => SubmitAsync(world, plan)) { Time = new LocalTime(19, 30) }),
        .. SurveyPlans.All.Where(p => p.GivenBack is not null).Select(plan =>
            new Scene(plan.GivenBack!.Value.Day, "A survey is given back", world => GiveBackAsync(world, plan))),
        .. SurveyPlans.All.Where(p => p.Opened is not null).Select(plan =>
            new Scene(plan.Opened!.Value, "A survey goes out", world => OpenAsync(world, plan)) { Time = new LocalTime(9, 0) }),
        .. SurveyPlans.All.Where(p => p.Opened is not null).SelectMany(plan => AnswerDays(plan).Select(day =>
            new Scene(day, "People answer a survey", world => AnswerAsync(world, plan, day)) { Time = new LocalTime(20, 0) })),
        .. SurveyPlans.All.Where(p => p.StruckOut is not null).Select(plan =>
            new Scene(plan.StruckOut!.Value.Day, "The winner turns out to be impossible", world => StrikeOutAsync(world, plan))),

        new(-335, "The app reminds whoever has not answered", world => world.RunJobAsync("surveys-reminder")),
    ];

    private static async Task WriteAsync(World world, SurveyPlan plan)
    {
        var written = await world.AsAsync(world.Cast[plan.Maker], services => services.GetRequiredService<ISurveyService>().CreateAsync(new SurveyEditInput(
            Localized(plan.Title), Localized(plan.Intro), Localized(plan.Thanks), LocalizedText.Empty, LocalizedText.Empty, plan.Language, plan.AllowsAnonymous,
            plan.Window?.From is { } from ? world.At(from, new LocalTime(9, 0)) : null,
            plan.Window is { } window ? world.At(window.Until, new LocalTime(22, 0)) : null,
            plan.Audience, plan.Team is null ? null : world.Cast.Id(plan.Team), AudienceLoggedInSince: null, plan.Slug, QuestionsOf(plan),
            plan.IsVote, plan.Group is null ? null : world.Cast.Id($"workgroup:{plan.Group}"), plan.IsShared)));
        World.Require(written.Succeeded, $"The survey {plan.Key} was not saved: {written.Error?.DiagnosticMessage}");
        world.Cast.Add(KeyOf(plan), written.SurveyId!.Value);
    }

    private static List<QuestionInput> QuestionsOf(SurveyPlan plan)
    {
        var ids = plan.Questions.Select(_ => Guid.NewGuid()).ToList();
        return [.. plan.Questions.Select((question, i) => new QuestionInput(
            ids[i], question.Page, i + 1, question.Type, Localized(question.Prompt), Localized(question.Help), question.IsRequired,
            question.Stars is null ? null : 1, question.Stars is null ? null : 5,
            Localized(question.Stars?.Low ?? []), Localized(question.Stars?.High ?? []),
            question.OnlyAfter is not { } after ? null : new BranchCondition
            {
                Clauses = [new BranchClause { QuestionId = ids[after.Question], Operator = BranchOperator.Is, OptionValues = [after.Choice] }],
            },
            [.. question.Choices.Select((choice, n) => new OptionInput(null, n + 1, choice.Value, Localized(choice.Label)))],
            question.Type is not SurveyQuestionType.Grid ? null : question.TakesSeveral ? GridSelectionMode.Multiple : GridSelectionMode.Single,
            question.Type is not SurveyQuestionType.Grid ? null : [.. question.Rows.Select(row => new SurveyGridRow(row.Value, Localized(row.Label)))],
            RankedSettings: question.Type is not SurveyQuestionType.RankedChoice ? null
                : RankedQuestionSettings.Default with { AllowReject = question.Ballots.Any(b => b.Contains('!', StringComparison.Ordinal)) },
            Comment: question.Why is not { } why ? null : new SurveyCommentSettings(Localized(why.Prompt), [why.Choice])))];
    }

    private static Task SubmitAsync(World world, SurveyPlan plan) => world.AsAsync(world.Cast[plan.Maker], async services =>
    {
        var sent = await services.GetRequiredService<ISurveyService>().SubmitForApprovalAsync(world.Cast.Id(KeyOf(plan)));
        World.Require(sent.Succeeded, $"The survey {plan.Key} was not sent in: {sent.ErrorKey}.");
    });

    private static Task GiveBackAsync(World world, SurveyPlan plan) => world.AsAsync(world.Cast[Keeper], async services =>
        Done(await services.GetRequiredService<ISurveyService>().RejectAsync(world.Cast.Id(KeyOf(plan)), plan.GivenBack!.Value.Why), plan));

    private static Task OpenAsync(World world, SurveyPlan plan) => world.AsAsync(world.Cast[Keeper], async services =>
    {
        var surveys = services.GetRequiredService<ISurveyService>();
        var id = world.Cast.Id(KeyOf(plan));
        if (plan.Submitted is not null)
        {
            Done(await surveys.ApproveAsync(id), plan);
            return;
        }

        Done(await surveys.OpenAsync(id), plan);
        if (plan.Audience is null)
            return;
        var invited = await services.GetRequiredService<ISurveyInvitations>().SendInvitesAsync(id);
        World.Require(invited is { Succeeded: true, Failed: 0 }, $"The invitations for {plan.Key} were not sent: {invited.Refusal}.");
    });

    private static Task StrikeOutAsync(World world, SurveyPlan plan) => world.AsAsync(world.Cast[Keeper], async services =>
    {
        var surveys = services.GetRequiredService<ISurveyService>();
        var id = world.Cast.Id(KeyOf(plan));
        var question = (await surveys.GetForEditAsync(id))!.Editable.Questions.First(q => q.Type is SurveyQuestionType.RankedChoice);
        var struck = await surveys.SetRankedAvailabilityAsync(id, question.Id!.Value, [plan.StruckOut!.Value.Choice]);
        World.Require(struck.Succeeded, $"The choice in {plan.Key} was not struck out: {struck.Error?.DiagnosticMessage}");
    });

    private static IEnumerable<int> AnswerDays(SurveyPlan plan) =>
        Enumerable.Range(plan.Opened!.Value, Math.Min(plan.Window!.Value.Until - 1, Yesterday) - plan.Opened.Value + 1);

    /// <summary>Lets everybody who answers <paramref name="plan"/> on <paramref name="day"/> do so.</summary>
    private static async Task AnswerAsync(World world, SurveyPlan plan, int day)
    {
        var id = world.Cast.Id(KeyOf(plan));
        var people = plan.Audience is null ? [] : await world.AsAsync(world.Cast[Keeper], async services =>
        {
            var invited = (await services.GetRequiredService<ISurveyInvitations>().GetInviteStatusesAsync(id)).Select(i => i.UserId).ToHashSet();
            return PeopleScenes.Everybody
                .Where(p => world.Cast.Find(p.Role) is { } person && invited.Contains(person.Id) && (p.Number * 29 + plan.Key.Length * 17) % 100 < plan.Share)
                .ToList();
        });

        var days = AnswerDays(plan).ToList();
        var spoken = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < people.Count + plan.Visitors; i++)
        {
            var person = i < people.Count ? people[i] : null;
            var language = person?.Language ?? plan.Language;
            var turn = spoken[language] = spoken.GetValueOrDefault(language) + 1;

            // Most people answer right away, the last ones just before it closes.
            var late = (i * 37 + 11) % 100 / 100.0;
            if (days[(int)(late * late * days.Count)] != day)
                continue;

            var sheet = new Sheet(plan, i, language, turn - 1);
            if (person is null)
                await world.AsVisitorAsync(async services => await FillInAsync(services, id, null, sheet));
            else
                await world.AsAsync(world.Cast[person.Role], services => FillInAsync(services, id, world.Cast[person.Role].Id, sheet));
        }
    }

    private static async Task<bool> FillInAsync(IServiceProvider services, Guid survey, Guid? person, Sheet sheet)
    {
        var responses = services.GetRequiredService<ISurveyResponses>();
        var state = await StartAsync(services, responses, survey, person, sheet);
        while (true)
        {
            var page = await responses.GetWizardContextAsync(state);
            World.Require(page.ClosedReason is null, $"The survey {sheet.Plan.Key} could not be answered: {page.ClosedReason}.");
            state.CurrentPage = page.Page;

            var next = await responses.AdvanceWizardAsync(state, page.Page, back: false, [.. page.Questions.Select(q => sheet.Answer(q.Id!.Value, q.Order - 1))]);
            if (next.Outcome is SurveyWizardOutcome.Submitted)
                return true;
            World.Require(next.Outcome is SurveyWizardOutcome.Navigated, $"The survey {sheet.Plan.Key} did not take a page: {next.Outcome}.");

            // Some people mean to finish it later.
            if (state.Anonymity is ResponseAnonymity.Identified && sheet.Number % 9 == 4)
                return false;
        }
    }

    /// <summary>Through the link in the invitation, or the public one for whoever has none.</summary>
    private static async Task<SurveyWizardState> StartAsync(IServiceProvider services, ISurveyResponses responses, Guid survey, Guid? person, Sheet sheet)
    {
        var state = new SurveyWizardState
        {
            SurveyId = survey,
            UserId = person,
            Culture = sheet.Language,
            InputMethod = SurveyInputMethod.Slug,
            Anonymity = ResponseAnonymity.Anonymous,
        };
        var link = person is { } id ? await services.GetRequiredService<ISurveyService>().GetOfficialLinkAsync(survey, id) : null;
        if (link?.InvitationToken is not { } token)
        {
            await responses.StartPublicAsync(survey, null, state.Anonymity, state.Culture);
            return state;
        }

        var invitation = (await responses.ResolveAnswerContextAsync(token)).Context
            ?? throw new InvalidOperationException($"The invitation to {sheet.Plan.Key} did not open.");
        state.Anonymity = invitation.FixedAnonymity ?? (sheet.Number % 10) switch
        {
            < 7 => ResponseAnonymity.Identified,
            < 9 => ResponseAnonymity.CompletionTracked,
            _ => ResponseAnonymity.Anonymous,
        };
        state.InputMethod = SurveyInputMethod.UserSpecificLink;
        state.InvitationId = invitation.InvitationId;
        state.DraftResponseId = await responses.StartInvitedAsync(survey, invitation.InvitationId, invitation.UserId, state.Anonymity, state.Culture);
        if (state.Anonymity is ResponseAnonymity.Anonymous)
            state.UserId = null;
        return state;
    }

    private static LocalizedText Localized(Texts texts) => new(texts);

    private static string KeyOf(SurveyPlan plan) => $"survey:{plan.Key}";

    private static void Done(SurveyReviewResult result, SurveyPlan plan) =>
        World.Require(result.Succeeded && result.Send is not { Failed: > 0 }, $"The survey {plan.Key} could not move on: {result.Refusal}.");

    /// <summary>
    /// What the <paramref name="Number"/>th person answers. They are the <paramref name="Turn"/>th to answer in their
    /// language, which decides what they write.
    /// </summary>
    private sealed record Sheet(SurveyPlan Plan, int Number, string Language, int Turn)
    {
        public SurveyAnswerInput Answer(Guid id, int place)
        {
            var question = Plan.Questions[place];
            string[] picked = question.Type switch
            {
                SurveyQuestionType.SingleChoice => [question.Choices[Pick([.. question.Choices.Select(c => c.Weight)], place)].Value],
                SurveyQuestionType.MultiChoice => [.. Several(question, place)],
                _ => [],
            };
            var saysWhy = question.Why is { } why && picked.Contains(why.Choice, StringComparer.Ordinal);
            var writes = question.Type is SurveyQuestionType.ShortText or SurveyQuestionType.LongText || saysWhy;
            return new SurveyAnswerInput(id, picked,
                writes ? question.Said.Where(s => string.Equals(s.Language, Language, StringComparison.Ordinal)).Select(s => s.Text).ElementAtOrDefault(TurnAt(question, place)) : null,
                question.Stars is { } stars ? Pick(stars.Weights, place) + 1 : null,
                question.Rows.Length == 0 ? null : question.Rows.Select((row, i) => (row.Value, Columns: Columns(question, row, place * 10 + i)))
                    .ToDictionary(r => r.Value, r => r.Columns, StringComparer.Ordinal),
                question.Ballots.Length == 0 ? null : Ranked(question.Ballots[Number % question.Ballots.Length]));
        }

        /// <summary>Where a question only comes after a certain answer, turns count for whoever got that far.</summary>
        private int TurnAt(Question question, int place)
        {
            if (question.OnlyAfter is null && question.Why is null)
                return Turn;
            var asked = (Plan.Key, place, Language);
            return (Wrote[asked] = Wrote.GetValueOrDefault(asked) + 1) - 1;
        }

        private IEnumerable<string> Several(Question question, int place)
        {
            var picked = question.Choices.Where((choice, i) => Spread(place * 7 + i, 10) < choice.Weight).Select(c => c.Value).ToList();
            if (question.Choices.FirstOrDefault(c => c.IsAlone && picked.Contains(c.Value, StringComparer.Ordinal)) is { } alone)
                return [alone.Value];
            return picked.Count > 0 ? picked : [question.Choices.MaxBy(c => c.Weight)!.Value];
        }

        private IReadOnlyList<string> Columns(Question question, Row row, int seed) => question.TakesSeveral
            ? [.. question.Choices.Where((_, i) => Spread(seed + i * 5, 7) < row.Weights[i]).Select(c => c.Value)]
            : [question.Choices[Pick(row.Weights, seed)].Value];

        private int Pick(int[] weights, int seed)
        {
            var left = Spread(seed, weights.Sum());
            return Array.FindIndex(weights, weight => (left -= weight) < 0);
        }

        /// <summary>A number below <paramref name="below"/> that looks thrown, and is the same in every story.</summary>
        private int Spread(int seed, int below)
        {
            var mixed = (uint)((Number + 1) * 7919 + (seed + 3) * 104729);
            mixed = (mixed ^ (mixed >> 13)) * 1274126177u;
            return (int)((mixed ^ (mixed >> 16)) % (uint)below);
        }

        private static RankedAnswer Ranked(string ballot)
        {
            var parts = ballot.Split(' ');
            return new RankedAnswer(
                [.. parts.Where(p => p[0] != '!').Select(p => p.Split('='))],
                [.. parts.Where(p => p[0] == '!').Select(p => p[1..])]);
        }
    }
}
