using System.Text;
using System.Text.Json;

namespace Studio.Tools;

public static class ToolRegistry
{
    private static readonly List<ToolDefinition> _tools = [];

    static ToolRegistry()
    {
        _tools = DefineTools();
    }

    public static IReadOnlyList<ToolDefinition> GetAll() => _tools;

    public static string FormatForSystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine("Available tools:");

        foreach (var tool in _tools)
        {
            sb.AppendLine($"  {tool.Name} — {tool.Description}");
        }

        sb.AppendLine();
        sb.AppendLine("Call tools via JSON. Never put file content in text responses — always use write/edit.");
        return sb.ToString();
    }

    private static List<ToolDefinition> DefineTools()
    {
        var tools = new List<ToolDefinition>();

        tools.Add(new ToolDefinition(
            Name: "write",
            Description: "Create/overwrite a file. Creates parent dirs.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["filePath"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Absolute or project-relative path"
                })).RootElement.Clone(),
                ["content"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Full file content to write"
                })).RootElement.Clone()
            },
            Required: ["filePath", "content"]
        ));

        tools.Add(new ToolDefinition(
            Name: "edit",
            Description: "Edit a file by replacing exact text. Use instead of rewriting entire files.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["filePath"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Path to the file"
                })).RootElement.Clone(),
                ["oldString"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Exact text to find (whitespace must match)"
                })).RootElement.Clone(),
                ["newString"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Replacement text"
                })).RootElement.Clone()
            },
            Required: ["filePath", "oldString", "newString"]
        ));

        tools.Add(new ToolDefinition(
            Name: "read",
            Description: "Read a file or list a directory. Caches results.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["filePath"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Path to file or directory"
                })).RootElement.Clone()
            },
            Required: ["filePath"]
        ));

        tools.Add(new ToolDefinition(
            Name: "bash",
            Description: "Run a PowerShell command. For builds, installs, git, dev servers only.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["command"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "PowerShell command to run"
                })).RootElement.Clone(),
                ["background"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "boolean",
                    description = "true for dev servers/watchers (returns immediately)"
                })).RootElement.Clone()
            },
            Required: ["command"]
        ));

        tools.Add(new ToolDefinition(
            Name: "discover_skills",
            Description: "Search the skills ecosystem for a matching skill.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["query"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Search query (e.g. 'react animations')"
                })).RootElement.Clone()
            },
            Required: ["query"]
        ));

        tools.Add(new ToolDefinition(
            Name: "search_skills",
            Description: "Search installed skills by keyword. Use when the skills listing doesn't show what you need.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["query"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Search keywords (e.g. 'animation', 'form', 'testing')"
                })).RootElement.Clone()
            },
            Required: ["query"]
        ));

        tools.Add(new ToolDefinition(
            Name: "figma_status",
            Description: "Check Figma relay and plugin connection. Auto-starts relay.",
            Parameters: new Dictionary<string, JsonElement>(),
            Required: []
        ));

        tools.Add(new ToolDefinition(
            Name: "figma_get_selection",
            Description: "Get current Figma selection (node IDs, names, types, bounds).",
            Parameters: new Dictionary<string, JsonElement>(),
            Required: []
        ));

        tools.Add(new ToolDefinition(
            Name: "figma_get_design_context",
            Description: "Get RAW structured design data directly (NOT cached). Prefer figma_get_design which caches the full context into a temp file for cheap design_lookup. Optional: nodeId, detail (minimal/compact/full), maxDepth.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["nodeId"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Specific node subtree (optional, uses selection if omitted)"
                })).RootElement.Clone(),
                ["detail"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "'minimal', 'compact', or 'full'. Default: 'compact'",
                    @enum = new[] { "minimal", "compact", "full" }
                })).RootElement.Clone(),
                ["maxDepth"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "integer",
                    description = "Max traversal depth. -1 = unlimited."
                })).RootElement.Clone()
            },
            Required: []
        ));

        tools.Add(new ToolDefinition(
            Name: "figma_get_design",
            Description: "CONSOLIDATED: check relay, get selection, fetch design context, and CACHE the full design to a temp file (.studio/design-cache.json). Returns a compact structure index + cache path. Do this ONCE per task, then use design_lookup to inspect specific parts instead of re-fetching.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["detail"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "'minimal', 'compact', or 'full'. Default: 'full' (richest; recommended since lookups are cached)",
                    @enum = new[] { "minimal", "compact", "full" }
                })).RootElement.Clone(),
                ["maxDepth"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "integer",
                    description = "Max traversal depth. -1 = unlimited."
                })).RootElement.Clone()
            },
            Required: []
        ));

        tools.Add(new ToolDefinition(
            Name: "figma_get_design_image",
            Description: "Render a Figma node as a base64 image for external use (e.g. user assets). NOTE: you are a TEXT-only model and cannot see images, so do NOT call this to inspect the design yourself - use figma_get_design / figma_get_design_context for design data. verify_design handles rendering internally. Returns base64 data URL. Requires nodeId from get_selection or get_design_context.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["nodeId"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Node ID to render (required)"
                })).RootElement.Clone(),
                ["format"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "'png', 'jpg', or 'svg'. Default: 'png'",
                    @enum = new[] { "png", "jpg", "svg" }
                })).RootElement.Clone(),
                ["scale"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "number",
                    description = "Resolution scale 0.5-4. Default: 1. Use 2 for retina but note larger = larger file and may exceed API limits."
                })).RootElement.Clone()
            },
            Required: ["nodeId"]
        ));

        tools.Add(new ToolDefinition(
            Name: "design_lookup",
            Description: "Fetch a specific part of the cached Figma design (created by figma_get_design). Use this INSTEAD of the read tool for the cache file. Fetch any node by exact name, or globalVars (deduped styles), sectionPlan, metrics.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["nodeName"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Exact node name to fetch (e.g. 'Header', 'Primary Button'), or 'globalVars' / 'sectionPlan' / 'metrics'"
                })).RootElement.Clone(),
                ["maxChars"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "integer",
                    description = "Max chars to return. Default: 6000. Raise for big subtrees."
                })).RootElement.Clone()
            },
            Required: ["nodeName"]
        ));

        tools.Add(new ToolDefinition(
            Name: "design_cache_clear",
            Description: "Delete the cached Figma design temp file. Call this AFTER the user confirms the design is accurate.",
            Parameters: new Dictionary<string, JsonElement>(),
            Required: []
        ));

        tools.Add(new ToolDefinition(
            Name: "install_skill",
            Description: "Install a skill package from the ecosystem. Call after discover_skills.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["package"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Package identifier (e.g. 'vercel-labs/skills@find-skills')"
                })).RootElement.Clone()
            },
            Required: ["package"]
        ));

        tools.Add(new ToolDefinition(
            Name: "load_skill",
            Description: "Load full instructions for an installed skill by name.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["name"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Skill name from the registry"
                })).RootElement.Clone()
            },
            Required: ["name"]
        ));

        tools.Add(new ToolDefinition(
            Name: "adapter_info",
            Description: "Get detailed conventions and structure for a target platform.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["target"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Target platform name ('code', 'webflow', 'framer')"
                })).RootElement.Clone()
            },
            Required: ["target"]
        ));

        tools.Add(new ToolDefinition(
            Name: "adapter_scaffold",
            Description: "Generate scaffold files for a target platform.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["target"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Target platform name"
                })).RootElement.Clone(),
                ["projectName"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Project directory name"
                })).RootElement.Clone(),
                ["outputDir"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Output directory (defaults to current project)"
                })).RootElement.Clone()
            },
            Required: ["target", "projectName"]
        ));

        tools.Add(new ToolDefinition(
            Name: "verify_design",
            Description: "Compare rendered output against Figma design via vision model. Builds project, takes screenshot, sends both images to vision model. Returns VERDICT: PASS or VERDICT: FAIL with issues. Auto-iterate max 3 times, then ask user to check the dev server.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["figmaNodeId"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "The Figma node ID to verify against (from get_selection or get_design_context)"
                })).RootElement.Clone(),
                ["componentPath"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Path to the generated component file(s) to verify (optional, auto-detects if omitted)"
                })).RootElement.Clone(),
                ["viewportWidth"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "integer",
                    description = "Viewport width for screenshot. Default: 1440"
                })).RootElement.Clone(),
                ["viewportHeight"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "integer",
                    description = "Viewport height for screenshot. Default: 900"
                })).RootElement.Clone()
            },
            Required: ["figmaNodeId"]
        ));

        tools.Add(new ToolDefinition(
            Name: "search_decisions",
            Description: "Search recorded decisions by keyword/target. Use when the summary doesn't contain a match.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["query"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Search keywords (e.g. 'animation webflow')"
                })).RootElement.Clone(),
                ["target"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Optional filter by target platform ('code', 'webflow', 'framer')"
                })).RootElement.Clone()
            },
            Required: ["query"]
        ));

        tools.Add(new ToolDefinition(
            Name: "request_decision",
            Description: "Ask the user to resolve ambiguity. Provide a unique key to reuse past decisions.",
            Parameters: new Dictionary<string, JsonElement>
            {
                ["question"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "The question to ask the user"
                })).RootElement.Clone(),
                ["options"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "array",
                    items = new { type = "string" },
                    description = "Available choices. At least 2."
                })).RootElement.Clone(),
                ["key"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Unique identifier for reuse (kebab-case). Derived from question if omitted."
                })).RootElement.Clone(),
                ["context"] = JsonDocument.Parse(JsonSerializer.Serialize(new
                {
                    type = "string",
                    description = "Additional context about the ambiguity"
                })).RootElement.Clone()
            },
            Required: ["question", "options"]
        ));

        return tools;
    }
}
