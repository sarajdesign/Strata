namespace Studio.Adapters;

public sealed class WebflowAdapter : BaseAdapter
{
    public override string TargetName => "webflow";
    public override string DisplayName => "Webflow (Visual CMS)";
    public override IReadOnlyList<string> Aliases => ["wf", "webflow-cms"];
    public override IReadOnlyList<string> SupportedFeatures =>
        ["components", "cms", "interactions", "responsive"];

    public override bool SupportsResponsive => true;
    public override bool SupportsComponent => false;

    public override string GetSystemPromptExtension() =>
        """
        ## Webflow Conventions
        - Webflow is a visual CMS — no raw code generation
        - Generate custom code embeds (JavaScript/HTML) for interactions the Webflow UI cannot handle
        - Custom JS must be wrapped in a <script> tag for Webflow embed blocks
        - Use Webflow's native interactions when possible — only fall back to custom code
        - Responsive behavior is handled in the Webflow UI (breakpoints), not custom code
        - CMS collections should be documented as JSON schemas
        - For animations Webflow cannot do, document the intent and suggest custom code
        - All custom code must work inside Webflow's iframe sandbox
        """;

    public override IReadOnlyList<(string FilePath, string Content)> GetScaffoldFiles(string projectName)
    {
        string name = Path.GetFileName(projectName).Replace(" ", "-").ToLowerInvariant();
        return
        [
            ($"custom-code/animations.js", @$"// Custom animations for {name}
// Add this code in Webflow → Page Settings → Custom Code → </body> section

document.addEventListener('DOMContentLoaded', function () {{
  // Example: fade-in on scroll
  const observers = []
  // Add your custom code here
}})
"),
        ];
    }
}
