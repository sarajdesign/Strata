namespace Studio.Tools;

public sealed record ChatMessage(
    string Role,
    string? Content = null,
    List<ToolCall>? ToolCalls = null,
    string? ToolCallId = null,
    List<ContentBlock>? ContentBlocks = null);
