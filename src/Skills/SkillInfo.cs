namespace Studio.Skills;

public sealed record SkillInfo(
    string FilePath,
    string Name,
    string Description,
    List<string> Targets,
    List<string> Tags,
    string Content)
{
    public string FileName => Path.GetFileNameWithoutExtension(FilePath);
}
