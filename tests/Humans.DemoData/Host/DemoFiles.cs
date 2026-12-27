using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Humans.DemoData.Host;

/// <summary>The folder the demo's uploads go to, given to the app's own file storage as its content root.</summary>
internal sealed class DemoFiles : IHostEnvironment
{
    private DemoFiles(string root)
    {
        ContentRootPath = root;
        Directory.CreateDirectory(Path.Combine(root, "wwwroot"));
        ContentRootFileProvider = new PhysicalFileProvider(root);
        WebRoot = new PhysicalFileProvider(Path.Combine(root, "wwwroot"));
    }

    public string ContentRootPath { get; set; }

    public IFileProvider ContentRootFileProvider { get; set; }

    public string ApplicationName { get; set; } = "Humans.DemoData";

    public string EnvironmentName { get; set; } = "Testing";

    public IFileProvider WebRoot { get; }

    /// <summary>The files of the demo database called <paramref name="name"/>.</summary>
    public static DemoFiles For(string name, bool fresh)
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
            "Humans.DemoData", name);
        if (fresh && Directory.Exists(root))
            Directory.Delete(root, recursive: true);
        return new DemoFiles(root);
    }

    public void Delete() => Directory.Delete(ContentRootPath, recursive: true);
}
