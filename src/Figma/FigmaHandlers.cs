using System.Text.Json;

namespace Studio.Figma;

public sealed class StubHandler(string name, string description, Func<object> factory) : IFigmaToolHandler
{
    public string Name => name;
    public string Description => description;
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? _, string __) =>
        Task.FromResult(ToolResult.Ok(factory()));
}

public class GetDesignContextHandler : IFigmaToolHandler
{
    public string Name => "get_design_context";
    public string Description => "Get a deduplicated, token-efficient design tree for code generation.";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        string? nodeId = null;
        string detailStr = "full";
        int maxDepth = -1;
        bool dedupe = true;

        if (args.HasValue)
        {
            if (args.Value.TryGetProperty("nodeId", out var nodeIdEl))
                nodeId = nodeIdEl.GetString();
            if (args.Value.TryGetProperty("detail", out var detailEl))
                detailStr = detailEl.GetString() ?? "full";
            if (args.Value.TryGetProperty("maxDepth", out var depthEl))
                maxDepth = depthEl.GetInt32();
            if (args.Value.TryGetProperty("dedupeComponents", out var dedupeEl))
                dedupe = dedupeEl.GetBoolean();
        }

        var detail = detailStr.ToLowerInvariant() switch
        {
            "minimal" => DesignContextDetail.Minimal,
            "compact" => DesignContextDetail.Compact,
            _ => DesignContextDetail.Full
        };

        var result = DesignContextProcessor.BuildDesignContext(
            Array.Empty<SerializedNode>(), detail, maxDepth, dedupe);

        return Task.FromResult(ToolResult.Ok(result.Result));
    }
}
