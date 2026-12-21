using AwesomeAssertions;
using Humans.Base.Models;

namespace Humans.Base.Tests.Models;

public class PermissionGridViewModelTests
{
    private static PermissionGridCell Cell(string key, bool held = false) => new(key, key, key, held);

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
    public void Group_VerbOutsideTheThree_Throws()
    {
        var act = () => PermissionGridViewModel.Group([Cell("Shifts.Approve")]);

        act.Should().Throw<ArgumentException>().WithParameterName("key");
    }

    [HumansFact]
    public void ViewIncluded_ManageHeld_True()
    {
        var rows = PermissionGridViewModel.Group([Cell("Budget.View"), Cell("Budget.Manage", held: true)]);

        rows[0].ViewIncluded.Should().BeTrue();
    }

    [HumansFact]
    public void NounLabel_PascalCaseNoun_ReadsAsWords()
    {
        var rows = PermissionGridViewModel.Group([Cell("EarlyEntry.Manage")]);

        rows[0].NounLabel.Should().Be("Early entry");
    }
}
