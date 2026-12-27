using Humans.Base.Authorization;
using AwesomeAssertions;
using Humans.Base.Interfaces;
using Humans.Workgroups.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Humans.Workgroups.Services;
using Humans.Workgroups.ViewComponents;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using NodaTime;
using NSubstitute;
using System.Security.Claims;

namespace Humans.Workgroups.Tests.ViewComponents;

public sealed class MyWorkgroupsViewComponentTests
{
    public enum MemberSurface
    {
        Dashboard,
        Tasks,
    }

    [HumansTheory]
    [Xunit.InlineData(MemberSurface.Dashboard)]
    [Xunit.InlineData(MemberSurface.Tasks)]
    public async Task MemberSurfaces_Coordinator_ShowTheirWorkgroup(MemberSurface surface)
    {
        var userId = Guid.NewGuid();
        var joined = Instant.FromUtc(2026, 1, 1, 0, 0);
        var group = new WorkgroupInfo(Guid.NewGuid(), "group", "Group", "Purpose", "Report",
            WorkgroupDeliverableKind.Report, WorkgroupAudience.Board, null, WorkgroupStatus.Active,
            null, null, null, null, joined, joined, null,
            [new WorkgroupMemberInfo(userId, WorkgroupMemberRole.Coordinator, joined, null),
                new WorkgroupMemberInfo(Guid.NewGuid(), WorkgroupMemberRole.Member, joined, null, true)],
            [], [], [], null, null, null);
        var workgroups = Substitute.For<IWorkgroupService>();
        workgroups.GetForMemberAsync(userId).Returns([group]);
        var localizer = Substitute.For<IStringLocalizer<WorkgroupsResource>>().AddFormatting();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        using var services = new ServiceCollection().AddSingleton(workgroups)
            .AddSingleton<IClock>(SystemClock.Instance).AddSingleton(localizer)
            .AddSingleton<ICurrentUserContext>(new FakeCurrentUserContext().AsUser(userId)).BuildServiceProvider();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test"));
        if (surface == MemberSurface.Tasks)
        {
            (await ((ISectionThingsToDo)new Section()).EntriesAsync(services))
                .Should().Contain(entry => entry.Key == $"workgroup-requests-{group.Id}");
            return;
        }

        var component = ActivatorUtilities.CreateInstance<MyWorkgroupsViewComponent>(services);
        component.ViewComponentContext = new ViewComponentContext
        {
            ViewContext = new ViewContext { HttpContext = new DefaultHttpContext { User = principal } },
        };
        var model = (await component.InvokeAsync()).Should().BeOfType<ViewViewComponentResult>().Subject.ViewData!.Model
            .Should().BeOfType<MyWorkgroupsViewModel>().Subject;
        model.Mine.Should().ContainSingle().Which.Id.Should().Be(group.Id);
    }
}
