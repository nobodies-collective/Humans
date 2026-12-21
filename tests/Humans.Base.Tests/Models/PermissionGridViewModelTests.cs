using AwesomeAssertions;
using Humans.Base.Models;

namespace Humans.Base.Tests.Models;

public class PermissionGridViewModelTests
{
    private static PermissionGridCell Cell(string key, string? nounName = null) => new(key, key, key, false, nounName);

    [HumansFact]
    public void Group_SharedNoun_OneRow()
    {
        var rows = PermissionGridViewModel.Group([Cell("Shifts.Manage"), Cell("Surveys.View"), Cell("Surveys.Manage")]);

        rows.Select(r => r.Noun).Should().Equal("Shifts", "Surveys");
        rows[0].View.Should().BeNull();
        rows[0].Manage!.Key.Should().Be("Shifts.Manage");
        rows[1].View!.Key.Should().Be("Surveys.View");
        rows[1].Manage!.Key.Should().Be("Surveys.Manage");
        rows[1].Admin.Should().BeNull();
    }

    [HumansFact]
    public void Group_NounNamed_LabelIsItsName()
    {
        var rows = PermissionGridViewModel.Group([Cell("Surveys.View", nounName: "Encuestas"), Cell("Surveys.Manage", nounName: "Encuestas")]);

        rows.Single().Label.Should().Be("Encuestas");
    }

    [HumansFact]
    public void Group_NounUnnamed_LabelIsTheKeyNoun()
    {
        var rows = PermissionGridViewModel.Group([Cell("Shifts.Manage")]);

        rows.Single().Label.Should().Be("Shifts");
    }

    [HumansFact]
    public void Group_VerbOutsideTheThree_Throws()
    {
        var act = () => PermissionGridViewModel.Group([Cell("Shifts.Approve")]);

        act.Should().Throw<ArgumentException>().WithParameterName("key");
    }
}
