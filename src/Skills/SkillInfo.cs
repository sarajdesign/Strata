namespace Studio.Skills;

public enum SkillSourceType
{
    Flat,
    Directory
}

public sealed record SkillInfo(
    string FilePath,
    string Name,
    string Description,
    List<string> Targets,
    List<string> Tags,
    string Content,
    SkillSourceType SourceType = SkillSourceType.Flat,
    string? WhenToUse = null,
    string? AllowedTools = null,
    string? Dependencies = null,
    Dictionary<string, string> ExtraMetadata = null!)
{
    public string FileName =>
        SourceType == SkillSourceType.Directory
            ? Path.GetFileName(FilePath)
            : Path.GetFileNameWithoutExtension(FilePath);

    public string DirectoryName =>
        SourceType == SkillSourceType.Directory
            ? Path.GetDirectoryName(FilePath) ?? ""
            : "";

    public Dictionary<string, string> ExtraMetadata { get; init; } = ExtraMetadata ?? new();
}
