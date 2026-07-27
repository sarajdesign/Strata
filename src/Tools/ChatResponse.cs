namespace Studio.Tools;

public sealed record ChatResponse(
    string? Content,
    List<ToolCall>? ToolCalls,
    int? PromptTokens = null,
    int? CompletionTokens = null);

public sealed record TokenUsage(int Prompt, int Completion)
{
    public int Total => Prompt + Completion;
}
