using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Humans.DemoData.Host;
using Humans.DemoData.Legal;
using Humans.DemoData.Pages;
using Humans.DemoData.Telling;

namespace Humans.DemoData;

internal static class Cli
{
    private const int DefaultPort = 5080;

    public static async Task<int> Main(string[] args)
    {
        if (!Options.TryParse(args, out var options))
        {
            await Console.Error.WriteLineAsync(Options.Help);
            return 1;
        }

        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Cancelled, so the database and files are cleaned up before the process ends.
        void Stop(PosixSignalContext signal)
        {
            signal.Cancel = true;
            stop.TrySetResult();
        }

        using var interrupted = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
        using var terminated = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);

        CutOff();
        // The host factory looks for its manifest in the current folder.
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        // Postgres 18 can't open what 16 kept, so the name carries the version and an older demo stays as it was.
        var kept = options.Throwaway ? null : string.Join('-', new[] { "pg18", Checkout.Id, options.Start.Name, options.Name }.OfType<string>());
        using var open = kept is null ? null : DemoFiles.TryOpen(kept);
        if (open is null && kept is not null)
        {
            await Console.Error.WriteLineAsync($"\"{options.Start.Name}\" of this checkout is already open. Close it first, or add --throwaway.");
            return 1;
        }

        if (options.Pages is { } list)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(list)!);
            // One from an earlier start would name a demo that is gone.
            File.Delete(list);
        }

        await Console.Out.WriteLineAsync($"Starting \"{options.Start.Name}\": {options.Start.Shows}.");
        await using var database = await DemoDatabase.StartAsync(kept is null ? null : $"humans-demo-{kept}");

        var fill = options.Fresh || !await database.IsFilledAsync();
        var files = kept is null ? DemoFiles.Throwaway() : DemoFiles.For(kept, fresh: fill);
        // Never filled again unasked: people may have added things of their own.
        if (options.Pages is not null && !fill && await Cast.FindAsync(files) is null)
        {
            await Console.Error.WriteLineAsync("This demo was made before demos kept a list of who is who. Add --fresh to make it again.");
            return 1;
        }

        try
        {
            if (fill)
            {
                await database.StartFillingAsync();
                var told = Story.TellAsync(database.FillingConnectionString, files, options.Start);
                if (await Task.WhenAny(told, stop.Task) != told)
                    return 1;
                await told;
                await database.FinishFillingAsync();
            }

            await using var app = new DemoApp(database.ConnectionString, files, LegalTexts.Published());
            var url = app.Listen(options.Port ?? FreePort());
            if (options.Pages is { } pages)
                await PageList.WriteAsync(pages, app, url, (await Cast.FindAsync(files))!, options);
            await Console.Out.WriteLineAsync($"Open {url}\nSign in as anyone: {url}/dev/login/users\nPress Ctrl+C to stop.");
            await stop.Task;
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync(ex.ToString());
            return 1;
        }
        finally
        {
            if (kept is null)
                files.Delete();
        }

        return 0;
    }

    /// <summary>
    /// Cuts the demo off from the real world. The app reads its keys from the environment, so whatever this machine
    /// holds is dropped, except what .NET and Docker need; and every call to another host fails.
    /// </summary>
    private static void CutOff()
    {
        HttpClient.DefaultProxy = new NoNetwork();
        string[] kept = ["PATH", "HOME", "USER", "USERPROFILE", "LOCALAPPDATA", "APPDATA", "PROGRAMDATA", "SYSTEMROOT", "TMP", "TEMP", "TMPDIR", "LANG", "TZ"];
        string[] keptPrefixes = ["DOCKER_", "TESTCONTAINERS_", "DOTNET_", "XDG_"];
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>())
        {
            if (!kept.Contains(name, StringComparer.OrdinalIgnoreCase)
                && !keptPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                Environment.SetEnvironmentVariable(name, null);
        }
    }

    private static int FreePort()
    {
        foreach (var port in new[] { DefaultPort, 0 })
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            try
            {
                listener.Start();
                return ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            catch (SocketException)
            {
                // Taken, most likely by another demo; the next choice is any free one.
            }
        }

        throw new InvalidOperationException("No free port.");
    }
}
