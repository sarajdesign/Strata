namespace Studio.Tools;

public sealed record ChatResponse(
    string? Content,
    List<ToolCall>? ToolCalls);
