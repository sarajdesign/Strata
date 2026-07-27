namespace Studio.Adapters;

public interface IDesignAdapter
{
    string TargetName { get; }
    string DisplayName { get; }
    IReadOnlyList<string> Aliases { get; }
    IReadOnlyList<string> SupportedFeatures { get; }
    bool SupportsComponent { get; }
    bool SupportsPage { get; }
    bool SupportsLayout { get; }
    bool SupportsMotion { get; }
    bool SupportsResponsive { get; }

    string GetSystemPromptExtension();
    IReadOnlyList<(string FilePath, string Content)> GetScaffoldFiles(string projectName);
}
