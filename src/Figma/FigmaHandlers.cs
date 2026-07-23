using System.Text.Json;

namespace Studio.Figma;

public class PingHandler : IFigmaToolHandler
{
    public string Name => "ping";
    public string Description => "Check server health, election status, and connected sessions.";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        var result = new PingResult
        {
            ServerVersion = "0.1.0",
            Status = "ok",
            Sessions = Array.Empty<SessionInfo>()
        };
        return Task.FromResult(ToolResult.Ok(result));
    }
}

public class GetSelectionHandler : IFigmaToolHandler
{
    public string Name => "get_selection";
    public string Description => "Get the current selection in the Figma file.";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        return Task.FromResult(ToolResult.Ok(new GetSelectionResult
        {
            PageId = string.Empty,
            PageName = string.Empty,
            Nodes = Array.Empty<SerializedNode>()
        }));
    }
}

public class GetDocumentHandler : IFigmaToolHandler
{
    public string Name => "get_document";
    public string Description => "Get the full document tree of the current page.";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        return Task.FromResult(ToolResult.Ok(new GetDocumentResult
        {
            PageId = string.Empty,
            PageName = string.Empty,
            Children = Array.Empty<SerializedNode>()
        }));
    }
}

public class GetNodeHandler : IFigmaToolHandler
{
    public string Name => "get_node";
    public string Description => "Get a single node and its subtree by ID.";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        return Task.FromResult(ToolResult.Ok(new GetNodeResult()));
    }
}

public class GetMetadataHandler : IFigmaToolHandler
{
    public string Name => "get_metadata";
    public string Description => "Get file metadata including pages.";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        return Task.FromResult(ToolResult.Ok(new GetMetadataResult
        {
            FileName = string.Empty,
            CurrentPage = string.Empty,
            Pages = Array.Empty<PageInfo>()
        }));
    }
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

public class GetStylesHandler : IFigmaToolHandler
{
    public string Name => "get_styles";
    public string Description => "Get all local shared styles (paint, text, effect).";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        return Task.FromResult(ToolResult.Ok(new GetStylesResult()));
    }
}

public class GetVariableDefsHandler : IFigmaToolHandler
{
    public string Name => "get_variable_defs";
    public string Description => "Get all local variables and collections.";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        return Task.FromResult(ToolResult.Ok(new GetVariableDefsResult()));
    }
}

public class GetLocalComponentsHandler : IFigmaToolHandler
{
    public string Name => "get_local_components";
    public string Description => "Get local components and component sets.";
    public bool Destructive => false;

    public Task<ToolResult> Execute(JsonElement? args, string sessionId)
    {
        return Task.FromResult(ToolResult.Ok(new GetLocalComponentsResult()));
    }
}
