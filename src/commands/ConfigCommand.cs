namespace Studio.Commands;

public sealed class ConfigCommand : Studio.ICommand
{
    public string Name => "config";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Config is not implemented yet.");
        return true;
    }
}