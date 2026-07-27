using System.Text;

namespace Studio;

public static class WorkspaceTree
{
    private static readonly HashSet<string> IgnoreDirs =
    [
        "node_modules", ".git", "bin", "obj", ".nuget", "packages",
        ".next", "dist", "build", ".cache", ".vscode", ".idea"
    ];

    private static readonly HashSet<string> IgnoreExtensions =
    [
        ".exe", ".dll", ".pdb", ".so", ".dylib", ".nupkg",
        ".png", ".jpg", ".jpeg", ".gif", ".ico", ".svg",
        ".woff", ".woff2", ".ttf", ".eot", ".otf"
    ];

    public static string GetTree(int maxDepth = 4)
    {
        string root = ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory;
        if (!Directory.Exists(root))
            return "";

        var sb = new StringBuilder();
        sb.AppendLine("Project structure:");
        BuildTree(sb, root, "", 0, maxDepth);
        return sb.ToString();
    }

    private static void BuildTree(StringBuilder sb, string dir, string prefix, int depth, int maxDepth)
    {
        if (depth > maxDepth) return;

        string[] entries;
        try
        {
            entries = Directory.GetFileSystemEntries(dir);
        }
        catch
        {
            sb.AppendLine($"{prefix}[error reading directory]");
            return;
        }

        var dirs = new List<string>();
        var files = new List<string>();

        foreach (string entry in entries)
        {
            string name = Path.GetFileName(entry);
            if (IgnoreDirs.Contains(name)) continue;

            if (Directory.Exists(entry))
                dirs.Add(name);
            else if (!IgnoreExtensions.Contains(Path.GetExtension(name).ToLowerInvariant()))
                files.Add(name);
        }

        dirs.Sort(StringComparer.OrdinalIgnoreCase);
        files.Sort(StringComparer.OrdinalIgnoreCase);

        foreach (string d in dirs)
        {
            sb.AppendLine($"{prefix}  {d}/");
            BuildTree(sb, Path.Combine(dir, d), prefix + "  ", depth + 1, maxDepth);
        }

        foreach (string f in files)
            sb.AppendLine($"{prefix}  {f}");
    }
}
