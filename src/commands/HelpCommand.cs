namespace Studio.Commands;

public sealed class HelpCommand : Studio.ICommand
{
    public string Name => "help";

    public bool Execute(string[] args)
    {
        Console.WriteLine();
        Console.WriteLine("Available Commands");
        Console.WriteLine("------------------");

        Console.WriteLine("help     Show this help");
        Console.WriteLine("init     Initialize a project");
        Console.WriteLine("select   Select a project");
        Console.WriteLine("translate Translate Figma design");
        Console.WriteLine("config   Configure project settings");
        Console.WriteLine("preview  Preview generated code");
        Console.WriteLine("view     View generated file");
        Console.WriteLine("delete   Delete generated file");
        Console.WriteLine("figma    Figma import commands");
        Console.WriteLine("provider Provider configuration");
        Console.WriteLine("skill    Skill management");
        Console.WriteLine("rule     Rule management");
        Console.WriteLine("session  Conversation session management");
        Console.WriteLine("prompt   Prompt template management");
        Console.WriteLine("scaffold Scaffold new projects");
        Console.WriteLine("exit     Exit Studio");

        return true;
    }
}
