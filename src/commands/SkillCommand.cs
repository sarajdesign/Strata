using Studio.Providers;
using Studio.Skills;

namespace Studio.Commands;

public sealed class SkillCommand : ICommand
{
    public string Name => "skill";

    public bool Execute(string[] args)
    {
        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
            return ListSkills();

        if (args[0].Equals("view", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return ViewSkill(string.Join(' ', args.Skip(1)));

        Console.WriteLine("Usage: skill [list|view <name>]");
        return true;
    }

    private static bool ListSkills()
    {
        var skills = SkillLoader.LoadAll();

        Console.WriteLine("Skills");
        Console.WriteLine("------");

        if (skills.Count == 0)
        {
            Console.WriteLine("No skills found.");
            Console.WriteLine($"Place .md skill files in {Path.Combine(".studio", "skills")}");
            return true;
        }

        int nameWidth = Math.Max(skills.Max(s => s.Name.Length), "Name".Length);
        int targetWidth = Math.Max(skills.Max(s => FormatList(s.Targets).Length), "Targets".Length);
        int tagWidth = Math.Max(skills.Max(s => FormatList(s.Tags).Length), "Tags".Length);

        string fmt = $" {{0,-{nameWidth}}}  {{1,-{targetWidth}}}  {{2,-{tagWidth}}}  {{3}}";
        Console.WriteLine(string.Format(fmt, "Name", "Targets", "Tags", "Description"));
        Console.WriteLine(string.Format(fmt, new string('-', nameWidth), new string('-', targetWidth), new string('-', tagWidth), new string('-', 40)));

        foreach (var skill in skills.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
        {
            string targets = FormatList(skill.Targets);
            string tags = FormatList(skill.Tags);
            string desc = skill.Description.Length > 37
                ? skill.Description[..37] + "..."
                : skill.Description;
            Console.WriteLine(string.Format(fmt, skill.Name, targets, tags, desc));
        }

        return true;
    }

    private static bool ViewSkill(string name)
    {
        var skills = SkillLoader.LoadAll();
        var skill = skills.FirstOrDefault(s =>
            s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (skill is null)
        {
            Console.WriteLine($"Skill '{name}' not found.");
            return true;
        }

        Console.WriteLine($"Name        : {skill.Name}");
        Console.WriteLine($"Description : {skill.Description}");
        Console.WriteLine($"Targets     : {FormatList(skill.Targets)}");
        Console.WriteLine($"Tags        : {FormatList(skill.Tags)}");
        Console.WriteLine($"Path        : {skill.FilePath}");
        Console.WriteLine();
        Console.WriteLine(skill.Content);

        return true;
    }

    private static string FormatList(List<string> items) =>
        items.Count > 0 ? string.Join(", ", items) : "(any)";
}
