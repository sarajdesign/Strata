namespace Studio.Adapters;

public abstract class BaseAdapter : IDesignAdapter
{
    public abstract string TargetName { get; }
    public abstract string DisplayName { get; }
    public abstract IReadOnlyList<string> Aliases { get; }
    public abstract IReadOnlyList<string> SupportedFeatures { get; }

    public virtual bool SupportsComponent => true;
    public virtual bool SupportsPage => false;
    public virtual bool SupportsLayout => true;
    public virtual bool SupportsMotion => false;
    public virtual bool SupportsResponsive => false;

    public abstract string GetSystemPromptExtension();

    public abstract IReadOnlyList<(string FilePath, string Content)> GetScaffoldFiles(string projectName);

    protected static string ProjectName(string baseDir) =>
        Path.GetFileName(baseDir).Replace(" ", "-").ToLowerInvariant();
}
