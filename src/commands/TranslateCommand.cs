namespace Studio.Commands;

public sealed class TranslateCommand : Studio.ICommand
{
    public string Name => "translate";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Translation engine is not implemented yet.");
        return true;
    }
}