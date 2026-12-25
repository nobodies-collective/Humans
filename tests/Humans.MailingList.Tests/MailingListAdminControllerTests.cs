using AwesomeAssertions;
using Humans.MailingList.Controllers;
using Humans.MailingList.Models;
using Humans.MailingList.Services;
using Humans.Settings.Contracts;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Mvc;
using NodaTime;
using NSubstitute;

namespace Humans.MailingList.Tests;

public class MailingListAdminControllerTests
{
    [HumansFact]
    public async Task Audience_ProjectsSegmentationForTheSelectedEvent()
    {
        var older = Event(2025);
        var newer = Event(2026);
        var audience = Substitute.For<IAudienceSegmentationService>();
        audience.GetAudienceSegmentationAsync(newer.Id, Arg.Any<CancellationToken>())
            .Returns(new AudienceSegmentation(10, 6, 8, 5, 1, [older, newer], newer));
        var controller = new MailingListAdminController(Substitute.For<IUserService>(), audience);

        var result = await controller.Audience(newer.Id);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<AudienceSegmentationViewModel>().Subject;
        model.TotalAccounts.Should().Be(10);
        model.WithTicket.Should().Be(6);
        model.WithProfile.Should().Be(8);
        model.WithBoth.Should().Be(5);
        model.WithNeither.Should().Be(1);
        model.Events.Should().Equal(newer, older);
        model.SelectedEvent.Should().Be(newer);
    }

    private static EventSettingsInfo Event(int year) => new(
        Guid.NewGuid(), $"Burn {year}", year, "Europe/Madrid", new LocalDate(year, 7, 7), -7, 6, 9,
        new Dictionary<int, int>(), null, null);
}
