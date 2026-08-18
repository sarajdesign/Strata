namespace Studio.Commands;

public sealed class HelpCommand : Studio.ICommand
{
    public string Name => "help";

    public bool Execute(string[] args)
    {
        Console.WriteLine();
        Console.WriteLine("Prefix all commands with / (e.g. /help) to distinguish from prompts.");
        Console.WriteLine();
        Console.WriteLine("Available Commands");
        Console.WriteLine("------------------");
        Console.WriteLine("/help     Show this help");
        Console.WriteLine("/init     Initialize and scaffold a project");
        Console.WriteLine("/select   Select a project");
        Console.WriteLine("/translate Translate Figma design");
        Console.WriteLine("/config   Configure project settings");
        Console.WriteLine("/preview  Preview generated code");
        Console.WriteLine("/view     View generated file");
        Console.WriteLine("/delete   Delete generated file");
        Console.WriteLine("/figma    Figma import commands");
        Console.WriteLine("/verify   Directly test the verify_design tool");
        Console.WriteLine("/provider Provider configuration");
        Console.WriteLine("/skill    Skill management");
        Console.WriteLine("/rule     Rule management");
        Console.WriteLine("/session  Conversation session management");
        Console.WriteLine("/prompt   Prompt template management");
        Console.WriteLine("/exit     Exit Studio");
        Console.WriteLine();
        Console.WriteLine("Pro tip: Anything that doesn't start with / is sent to the AI model as a prompt.");

        return true;
    }
}
