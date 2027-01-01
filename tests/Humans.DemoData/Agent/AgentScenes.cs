using System.Globalization;
using Humans.Agent.Models;
using Humans.Agent.Services;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Agent;

/// <summary>People ask the assistant at every hour of the day.</summary>
internal static class AgentScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        new(-140, "The founder switches the assistant on", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
            await browser.SubmitAsync("/Settings", "form[action='/Agent/Admin/Settings']",
                ("Enabled", "true"), ("HourlyMessageCap", AgentPlans.PerHour.ToString(CultureInfo.InvariantCulture)));
        }),
        new(-140, "The founder notes the credit the company gives each month", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.Founder]);
            await browser.SubmitAsync("/LLMs", "form[action='/LLMs/Credit']", ("allowanceUsd", "100"), ("resetDay", "1"));
        }),
        .. AgentPlans.All.Select((talk, i) => new Scene(talk.Day, "Somebody asks the assistant", world => AskAsync(world, talk))
        {
            Time = new LocalTime(7, 0).PlusMinutes(i * 173 % 960),
        }),
    ];

    /// <summary>The chat is a script on the page, so this asks the assistant behind it.</summary>
    private static Task AskAsync(World world, Talk talk) => world.AsAsync(world.Cast[talk.Who], async services =>
    {
        var assistant = services.GetRequiredService<IAgentService>();
        var conversation = Guid.Empty;
        foreach (var turn in talk.Turns)
        {
            await foreach (var token in assistant.AskAsync(new AgentTurnRequest(conversation, world.Cast[talk.Who].Id, turn.Question, PeopleScenes.Of(talk.Who).Language)))
            {
                if (token.Finalizer is { } end && end.ConversationId != Guid.Empty)
                    conversation = end.ConversationId;
            }

            // Reading the answer and typing the next question.
            world.MoveTo(world.Now + Duration.FromSeconds(50 + turn.Answer.Length / 4));
        }
    });
}
