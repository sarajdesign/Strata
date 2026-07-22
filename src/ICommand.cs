namespace Studio;

public interface ICommand
{
    string Name { get; }

    bool Execute(string[] args);
}