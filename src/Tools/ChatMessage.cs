namespace Studio.Tools;

public sealed record ChatMessage(
    string Role,
    string? Content,
    List<ToolCall>? ToolCalls = null,
    string? ToolCallId = null);
