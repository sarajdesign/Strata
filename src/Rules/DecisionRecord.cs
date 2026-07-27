namespace Studio.Rules;

public sealed record DecisionRecord(
    string FilePath,
    string Id,
    string Question,
    string Answer,
    List<string> Options,
    string? Context,
    string? Project,
    string? Target,
    DateTime CreatedAt)
{
    public string FileName => Path.GetFileNameWithoutExtension(FilePath);
}
