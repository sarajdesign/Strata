namespace Studio.Adapters;

public sealed class FramerAdapter : BaseAdapter
{
    public override string TargetName => "framer";
    public override string DisplayName => "Framer (Site Builder)";
    public override IReadOnlyList<string> Aliases => ["framer-site", "framer-motion"];
    public override IReadOnlyList<string> SupportedFeatures =>
        ["components", "overrides", "motion", "variants", "responsive"];

    public override bool SupportsMotion => true;
    public override bool SupportsResponsive => true;

    public override string GetSystemPromptExtension() =>
        """
        ## Framer Conventions
        - Framer is a visual site builder — no raw code generation
        - Generate override files (*.ts) for component logic
        - Overrides use the Framer API: `import type { ComponentType } from 'framer'`
        - Export a function that receives props and returns enhanced props
        - For animations, use Framer Motion variants (`initial`, `animate`, `exit`) as override exports
        - Responsive behavior is handled in the Framer UI, not code
        - Assets referenced in overrides must be absolute URLs or data URIs
        - Override files go in a dedicated overrides/ directory
        """;

    public override IReadOnlyList<(string FilePath, string Content)> GetScaffoldFiles(string projectName) =>
    [
        ($"overrides/example.ts", @"import type { ComponentType } from 'framer'

export function withAnimation(Component: ComponentType): ComponentType {
  return (props) => {
    return <Component {...props} />
  }
}
"),
    ];
}
