using System.Net;

namespace Humans.DemoData.Host;

/// <summary>
/// The proxy every HTTP client in the process goes through, vendor libraries included. It leads nowhere, so the demo
/// can't reach a real service whatever the app tries.
/// </summary>
internal sealed class NoNetwork : IWebProxy
{
    private static readonly Uri Nowhere = new("http://127.0.0.1:9");

    public ICredentials? Credentials { get; set; }

    public Uri GetProxy(Uri destination) => Nowhere;

    public bool IsBypassed(Uri host) => host.IsLoopback;
}
