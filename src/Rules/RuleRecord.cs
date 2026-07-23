namespace Studio.Rules;

public sealed record RuleRecord(
    string FilePath,
    string Name,
    string Description,
    List<string> Targets,
    int Priority,
    List<string> Inherits,
    List<string> Overrides,
    List<string> Tags,
    string Content)
{
    public string FileName => Path.GetFileNameWithoutExtension(FilePath);
}
