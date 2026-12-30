using System.ComponentModel;
using Humans.Backdoor.Controllers;
using Humans.Backdoor.Services;
using JetBrains.Annotations;
using ModelContextProtocol.Server;

namespace Humans.Backdoor.Mcp;

/// <summary>
/// How a file reaches a tool: MCP carries only text, so the agent sends the file over HTTP to a link from here and
/// then names the upload in the tool call. Read-only: a link changes nothing until a file is sent to it.
/// </summary>
[McpServerToolType]
[BackdoorScope(BackdoorScope.Member)]
internal sealed class UploadTool(StagedUploadService uploads, IHttpContextAccessor http)
{
    private const int MaxLinks = 20;

    [McpServerTool(Name = "upload_links", ReadOnly = true, Idempotent = false, OpenWorld = false)]
    [Description("For tools that take an upload id: commands that each send one file from your machine. Run within 15 minutes, with the file's path for PATH; use the upload within the hour.")]
    public IReadOnlyList<UploadLink> Links(
        [Description("Files to send, 1 to 20. Default 1.")] int count = 1)
    {
        var request = http.HttpContext?.Request ?? throw new InvalidOperationException("An MCP call without a request.");
        var address = $"{Section.BaseUrl(request)}/{BackdoorUploadController.RoutePrefix}/";
        return [.. Enumerable.Range(0, Math.Clamp(count, 1, MaxLinks)).Select(_ =>
        {
            var (id, token) = uploads.CreateLink();
            return new UploadLink(id, $"curl -sS -F file=@PATH {address}{token}");
        })];
    }
}

[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record UploadLink(Guid Upload, string Send);
