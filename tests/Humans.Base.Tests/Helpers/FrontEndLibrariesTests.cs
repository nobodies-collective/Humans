using AwesomeAssertions;
using Humans.Base.Helpers;

namespace Humans.Base.Tests.Helpers;

public class FrontEndLibrariesTests
{
    [HumansFact]
    public void ImportMap_VersionFolder_MapsToItself()
    {
        var folder = FrontEndLibraries.Url("/lib/zxing-browser/");

        FrontEndLibraries.ImportMap.Imports.Should().Contain("/lib/zxing-browser/", folder).And.Contain(folder, folder);
    }
}
