using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using Humans.Backdoor.Mcp;
using Humans.Web.Extensions;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Humans.Web.Tests.Architecture;

/// <summary>
/// What <c>tools/list</c> and the initialize instructions return sits in every connected agent's context for the whole
/// conversation, and each <c>describe_tool</c> answer sits there once the agent asks, so their sizes are budgets, not
/// accidents. Raising a budget is a decision for Peter. Tokens are estimated at four characters each.
/// </summary>
public sealed class McpToolBudgetTests
{
    private const int GatewayBudget = 400;
    private const int DescribeBudget = 200;

    [HumansFact]
    public void ToolList_Gateway_StaysUnderBudget()
    {
        var listed = JsonSerializer.Serialize(Tools([typeof(McpGateway)]).Select(t => t.ProtocolTool).ToList(), McpJsonUtilities.DefaultOptions);

        ((listed.Length + McpGateway.Instructions.Length) / 4).Should().BeLessThanOrEqualTo(GatewayBudget);
    }

    [HumansFact]
    public void DescribeTool_AnyTool_StaysUnderBudget() =>
        Tools(ToolTypes()).Select(t => (t.ProtocolTool.Name, Tokens: McpGateway.Describe(t).Length / 4))
            .Where(t => t.Tokens > DescribeBudget)
            .Should().BeEmpty();

    private static IEnumerable<Type> ToolTypes() =>
        SectionDiscoveryExtensions.SectionAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null && t != typeof(McpGateway));

    private static List<McpServerTool> Tools(IEnumerable<Type> types)
    {
        using var provider = new ServiceCollection().AddMcpServer().WithTools(types).Services.BuildServiceProvider();
        List<McpServerTool> tools = [.. provider.GetServices<McpServerTool>()];
        tools.Should().NotBeEmpty("a budget over no tools is always met");
        return tools;
    }
}
