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

    /// <summary>In the system's own folder for this, because a program that is killed (always, on Windows) can't clean up.</summary>
    public static DemoFiles Throwaway() => new(Path.Combine(Path.GetTempPath(), $"Humans.DemoData-{Guid.NewGuid():N}"));

    /// <summary>The files of the kept demo called <paramref name="name"/>.</summary>
    public static DemoFiles For(string name, bool fresh)
    {
        var root = RootOf(name);
        if (fresh && Directory.Exists(root))
            Directory.Delete(root, recursive: true);
        return new DemoFiles(root);
    }

    /// <summary>
    /// Null while another program has this demo open: two Postgres servers on one volume would ruin it. The system lets go
    /// when the program ends, however it ends.
    /// </summary>
    public static IDisposable? TryOpen(string name)
    {
        var root = RootOf(name);
        Directory.CreateDirectory(Path.GetDirectoryName(root)!);
        try
        {
            return new FileStream(root + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Replaces <paramref name="file"/> in one go: whoever reads it, or a demo stopped halfway, never finds half of it.</summary>
    public static async Task WriteAsync(string file, string text)
    {
        var unfinished = file + ".part";
        await File.WriteAllTextAsync(unfinished, text);
        File.Move(unfinished, file, overwrite: true);
    }

    private static string RootOf(string name) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "Humans.DemoData", name);

    public void Delete() => Directory.Delete(ContentRootPath, recursive: true);
}
