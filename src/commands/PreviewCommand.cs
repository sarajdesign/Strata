namespace Studio.Commands;

public sealed class PreviewCommand : Studio.ICommand
{
    public string Name => "preview";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Preview is not implemented yet.");
        return true;
    }
}