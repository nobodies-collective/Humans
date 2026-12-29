using System.Security.Claims;
using AwesomeAssertions;
using Humans.Camps.Contracts;
using Humans.Containers.Contracts;
using Humans.Containers.Controllers;
using Humans.Containers.Models;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Humans.Containers.Tests;

public sealed class ContainerControllerTests
{
    [HumansFact]
    public async Task Create_Refused_KeepsTheForm()
    {
        var camp = new CampInfo(Guid.NewGuid(), "camp", "", "", false, 0, []);
        var camps = Substitute.For<ICampService>();
        camps.GetCampBySlugAsync("camp", Arg.Any<CancellationToken>()).Returns(camp);
        var containers = Substitute.For<IContainerService>();
        containers.GetByCampAsync(camp.Id, Arg.Any<CancellationToken>()).Returns([]);
        containers.GetPlacementsForEventAsync(TestEvents.Event.Id, Arg.Any<CancellationToken>()).Returns([]);
        containers.CreateAsync(Arg.Any<ContainerData>(), Arg.Any<CancellationToken>())
            .Returns(new ContainerMutationResult<ContainerDto>(null, "TooBig") { ErrorField = "Images" });
        var authorization = Substitute.For<IAuthorizationService>();
        authorization.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<IEnumerable<IAuthorizationRequirement>>())
            .Returns(AuthorizationResult.Success());
        var localizer = Substitute.For<IStringLocalizer<ContainersResource>>();
        localizer[Arg.Any<string>()].Returns(new LocalizedString("key", "text"));
        localizer["TooBig", Arg.Any<object[]>()].Returns(new LocalizedString("TooBig", "Too big"));
        var controller = new ContainerController(camps, containers, TestEvents.Settings(), authorization,
            Substitute.For<IUserService>(), localizer, NullLogger<ContainerController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        var typed = new ContainerFormModel { Name = "Box" };

        var result = await controller.Create("camp", typed);

        var page = result.Should().BeOfType<ViewResult>()
            .Which.Model.Should().BeOfType<ContainerIndexViewModel>().Subject;
        page.RefusedKey.Should().Be(camp.Id);
        page.Refused.Should().BeSameAs(typed);
        controller.ModelState["Images"]!.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Too big");
    }
}
