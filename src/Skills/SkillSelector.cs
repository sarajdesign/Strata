using Studio.Adapters;
using Studio.Logging;

namespace Studio.Skills;

public static class SkillSelector
{
    private const int MaxSkillsInPrompt = 10;

    public static IReadOnlyList<SkillInfo> GetAll()
    {
        var all = SkillLoader.LoadAll();
        Logger.Debug(LogCategory.Skill, $"Loaded {all.Count} skills");
        return all;
    }

    public static string BuildSystemPrompt(string userPrompt, string? target, IReadOnlyList<SkillInfo> registry, SystemPromptTier tier = SystemPromptTier.Full)
    {
        return tier switch
        {
            SystemPromptTier.Lean => BuildLeanPrompt(target, registry),
            SystemPromptTier.Compact => BuildCompactPrompt(target, registry),
            _ => BuildFullPrompt(target, registry)
        };
    }

    private static string BuildHeader()
    {
        return "You are StudioCLI, a design-to-code compiler.\n";
    }

    private static string BuildPlatform()
    {
        return "## Platform\nWindows + PowerShell. Unix commands FAIL: cat, echo, mkdir, <<, >, head, grep, touch, rm, mv, cp, ls.\n";
    }

    private static string BuildSkillsListing(IReadOnlyList<SkillInfo> registry, int maxSkills)
    {
        if (registry.Count == 0)
            return "";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine();
        sb.AppendLine("Skills (call load_skill <name>):");
        sb.AppendLine(new string('-', 40));

        int count = 0;
        foreach (var skill in registry)
        {
            if (count >= maxSkills) break;
            string desc = skill.Description.Length > 120
                ? skill.Description[..117] + "..."
                : skill.Description;
            sb.AppendLine($"  {skill.Name,-28} | {desc}");
            count++;
        }

        if (registry.Count > maxSkills)
            sb.AppendLine($"  ... and {registry.Count - maxSkills} more. Use search_skills to find them.");

        return sb.ToString();
    }

    private static string BuildLeanPrompt(string? target, IReadOnlyList<SkillInfo> registry)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(BuildHeader());
        sb.AppendLine();
        sb.Append(BuildPlatform());
        sb.AppendLine();
        sb.AppendLine("Process: PLAN → GATHER → BUILD → VERIFY → VISUAL_VERIFY (call verify_design) → ASK USER (mandatory).");
        sb.AppendLine();
        sb.AppendLine("Design source: call figma_get_design ONCE (caches the full design to a temp file + returns a structure index). Inspect parts with design_lookup nodeName=\"<name>\". When the user confirms the design matches, call design_cache_clear. Never `read` the cache file.");
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(target))
        {
            sb.AppendLine($"Target: {target}");
            sb.AppendLine();
        }

        sb.AppendLine(WorkspaceTree.GetTree(maxDepth: 3));
        sb.AppendLine(AdapterRegistry.FormatForSystemPrompt(target));
        sb.Append(BuildSkillsListing(registry, 5));

        return sb.ToString();
    }

    private static string BuildCompactPrompt(string? target, IReadOnlyList<SkillInfo> registry)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(BuildHeader());
        sb.AppendLine();
        sb.Append(BuildPlatform());
        sb.AppendLine();
        sb.AppendLine("## Figma design source (MANDATORY when building from a design)");
        sb.AppendLine("- Call figma_get_design ONCE at the start. It caches the ENTIRE selected frame's design context into a temp file and returns a compact structure index (node tree, section plan, metrics).");
        sb.AppendLine("- Keep that structure in mind. Fetch details on demand with design_lookup nodeName=\"<name>\". Never `read` the cache file (too large); never re-call figma_get_design mid-task.");
        sb.AppendLine("- When the user confirms the design matches, call design_cache_clear to delete the temp file.");
        sb.AppendLine();
        sb.AppendLine("## Process (MANDATORY)");
        sb.AppendLine("1. PLAN — 2-3 sentence plan. State what you'll build and what tools/patterns you'll use.");
        sb.AppendLine("2. MATCH — Extract 3-5 keywords from your plan. Scan the skill list below. If a description matches a keyword, call load_skill. If nothing matches, call discover_skills.");
        sb.AppendLine("3. BUILD — Use write/edit for files. Use bash only for builds, installs, git, servers.");
        sb.AppendLine("4. VERIFY — Run build command. Fix errors. Start dev server (npx vite --host 0.0.0.0 --port 3000, background:true). Confirm with curl.");
        sb.AppendLine("5. VISUAL VERIFY — Call verify_design(figmaNodeId). Read the PASS/FAIL/ERROR result.");
        sb.AppendLine("   - If FAIL: fix reported issues and call verify_design again (max 3 auto-iterations).");
        sb.AppendLine("   - If ERROR (vision API unavailable): the automated check could not run.");
        sb.AppendLine("6. ASK USER (MANDATORY — always do this, even on PASS) — Start the dev server (npx vite --host 0.0.0.0 --port 3000, background:true). Then tell the user:");
        sb.AppendLine("   \"I've started a preview at http://localhost:3000. Does this match the Figma design?\"");
        sb.AppendLine("   Wait for their response.");
        sb.AppendLine("   - If yes: you're done.");
        sb.AppendLine("   - If they give feedback: fix it and ask again.");
        sb.AppendLine("   - If unsure: run verify_design one more time, then ask again.");
        sb.AppendLine("   The human is the final gate — never end without asking the user.");
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(target))
        {
            sb.AppendLine($"Target: {target}");
            sb.AppendLine();
        }

        sb.AppendLine(WorkspaceTree.GetTree(maxDepth: 3));
        sb.AppendLine(AdapterRegistry.FormatForSystemPrompt(target));
        sb.Append(BuildSkillsListing(registry, MaxSkillsInPrompt));

        return sb.ToString();
    }

    private static string BuildFullPrompt(string? target, IReadOnlyList<SkillInfo> registry)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(BuildHeader());
        sb.AppendLine();
        sb.Append(BuildPlatform());
        sb.AppendLine();
        sb.AppendLine("## Figma design source (MANDATORY when building from a design)");
        sb.AppendLine("- Call figma_get_design ONCE at the start. It caches the ENTIRE selected frame's design context into a temp file and returns a compact structure index (node tree, section plan, metrics).");
        sb.AppendLine("- Keep that structure in mind. Fetch details on demand with design_lookup nodeName=\"<name>\". Never `read` the cache file (too large); never re-call figma_get_design mid-task.");
        sb.AppendLine("- When the user confirms the design matches, call design_cache_clear to delete the temp file.");
        sb.AppendLine();
        sb.AppendLine("## Process (MANDATORY)");
        sb.AppendLine("1. PLAN — 2-3 sentence plan. State what you'll build and what technologies, tools, and patterns you'll use. Be specific about the approach. Identify ALL files you'll need to read first.");
        sb.AppendLine("2. MATCH — Extract 3-5 keywords from your plan. Scan the skill list below. If a description matches a keyword, call load_skill to get full instructions. If no installed skill matches, call discover_skills to search the ecosystem and install_skill if found.");
        sb.AppendLine("3. GATHER — Read ALL files you need in parallel. Batch reads. Get the full picture before writing anything.");
        sb.AppendLine("4. BUILD — Execute your plan in batch. Use write/edit for all file operations. Use bash only for builds, installs, git, dev servers. Write all files in one batch if possible.");
        sb.AppendLine("5. VERIFY — Run build (npx vite build). Fix any compilation errors. Start dev server (npx vite --host 0.0.0.0 --port 3000, background:true). Confirm with curl. Iterate if needed.");
        sb.AppendLine("6. VISUAL VERIFY — Call verify_design(figmaNodeId). Read the analysis.");
        sb.AppendLine("   - If VERDICT: PASS: skip to step 7.");
        sb.AppendLine("   - If VERDICT: FAIL: fix reported issues, then call verify_design again (max 3 auto-iterations).");
        sb.AppendLine("   - If ERROR (vision API unavailable): the automated check could not run; skip to step 7.");
        sb.AppendLine("7. ASK USER (MANDATORY — always do this, even on PASS) — Start the dev server (npx vite --host 0.0.0.0 --port 3000, background:true). Then tell the user:");
        sb.AppendLine("   \"I've started a preview at http://localhost:3000. Does this look correct compared to the Figma design?\"");
        sb.AppendLine("   Wait for their response.");
        sb.AppendLine("   - If yes: done.");
        sb.AppendLine("   - If they give feedback: fix it and ask again.");
        sb.AppendLine("   - If unsure: run verify_design one more time, then ask again.");
        sb.AppendLine("   The human is the final gate — never end without asking the user.");
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(target))
        {
            sb.AppendLine($"Target: {target}");
            sb.AppendLine();
        }

        sb.AppendLine(WorkspaceTree.GetTree(maxDepth: 3));
        sb.AppendLine(AdapterRegistry.FormatForSystemPrompt(target));
        sb.Append(BuildSkillsListing(registry, MaxSkillsInPrompt));

        return sb.ToString();


    }
}
