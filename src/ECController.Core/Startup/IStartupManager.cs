namespace ECController.Core.Startup;

public interface IStartupManager
{
    bool IsEnabled();

    bool Apply(bool enable);

    string GetCommand();
}
