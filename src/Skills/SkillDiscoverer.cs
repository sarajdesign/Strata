using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Studio.Skills;

public sealed record DiscoveredSkill(
    string Package,
    string Name,
    string Description,
    int Installs);

public static class SkillDiscoverer
{
    private static string AgentsSkillsDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agents", "skills");

    public static List<DiscoveredSkill> Search(string query)
    {
        var results = new List<DiscoveredSkill>();

        try
        {
            string output = RunNpx($"skills find \"{query.Replace("\"", "\\\"")}\"");
            if (string.IsNullOrWhiteSpace(output))
                return results;

            string plain = StripAnsi(output);

            Regex packageRegex = new(@"^(\S+?@[\w.-]+)\s+([\d.]+[KM]?)\s+installs",
                RegexOptions.IgnoreCase | RegexOptions.Multiline);

            var matches = packageRegex.Matches(plain);
            foreach (Match m in matches)
            {
                string package = m.Groups[1].Value;
                string installStr = m.Groups[2].Value;
                int installs = ParseInstalls(installStr);
                string name = package.Contains('@') ? package.Split('@')[^1] : package;

                results.Add(new DiscoveredSkill(package, name, "", installs));
            }

            return results;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"  [SkillDiscoverer.Search] Failed: {ex.Message}");
            return results;
        }
    }

    public static bool InstallAndImport(DiscoveredSkill skill)
    {
        try
        {
            RunNpx($"skills add \"{skill.Package}\" -g -y");

            string sourceDir = Path.Combine(AgentsSkillsDir, skill.Name);
            if (!Directory.Exists(sourceDir))
            {
                if (!Directory.Exists(AgentsSkillsDir))
                    return false;

                var dirs = Directory.GetDirectories(AgentsSkillsDir);
                var match = dirs.FirstOrDefault(d =>
                    Path.GetFileName(d).Equals(skill.Name, StringComparison.OrdinalIgnoreCase))
                    ?? dirs.FirstOrDefault(d =>
                        Path.GetFileName(d).Contains(skill.Name, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                    return false;
                sourceDir = match;
            }

            string targetDir = SkillLoader.SkillsDirectory;
            Directory.CreateDirectory(targetDir);

            string targetPath = Path.Combine(targetDir, Path.GetFileName(sourceDir));
            if (Directory.Exists(targetPath))
                Directory.Delete(targetPath, true);

            CopyDirectory(sourceDir, targetPath);

            string skillFile = Path.Combine(targetPath, "SKILL.md");
            if (!File.Exists(skillFile))
            {
                var mdFiles = Directory.GetFiles(targetPath, "*.md");
                if (mdFiles.Length > 0)
                    skillFile = mdFiles[0];
            }
            SkillReconciler.Reconcile(skillFile);

            SkillLoader.Invalidate();
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"  [SkillDiscoverer.InstallAndImport] Failed to install {skill.Package}: {ex.Message}");
            return false;
        }
    }

    public static List<DiscoveredSkill> SearchAndPrompt(string prompt)
    {
        var promptWords = prompt.ToLowerInvariant()
            .Split([' ', ',', '.', '!', '?', ':', ';', '\n', '\r', '\t', '(', ')', '[', ']', '{', '}'],
                   StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => w.Length > 2)
            .Distinct()
            .ToList();

        string query = string.Join(" ", promptWords.Take(5));
        if (string.IsNullOrWhiteSpace(query))
            return [];

        return Search(query);
    }

    private static string RunNpx(string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c npx {arguments}",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8
        };

        using var process = new Process { StartInfo = psi };
        process.Start();

        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(60000);

        return output;
    }

    private static string StripAnsi(string input)
    {
        return Regex.Replace(input, @"\x1B\[[0-9;]*[a-zA-Z]", "");
    }

    private static int ParseInstalls(string value)
    {
        value = value.Trim().ToUpperInvariant();
        if (value.EndsWith('K'))
            return (int)(double.Parse(value[..^1], System.Globalization.CultureInfo.InvariantCulture) * 1000);
        if (value.EndsWith('M'))
            return (int)(double.Parse(value[..^1], System.Globalization.CultureInfo.InvariantCulture) * 1000000);
        if (int.TryParse(value, out int n))
            return n;
        return 0;
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);

        foreach (string file in Directory.GetFiles(source))
        {
            string dest = Path.Combine(target, Path.GetFileName(file));
            File.Copy(file, dest, true);
        }

        foreach (string dir in Directory.GetDirectories(source))
        {
            string dest = Path.Combine(target, Path.GetFileName(dir));
            CopyDirectory(dir, dest);
        }
    }
}
