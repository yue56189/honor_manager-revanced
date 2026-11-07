using Microsoft.Win32;

namespace ECController.Core.Startup;

public sealed class RegistryStartupManager : IStartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ECController";

    private readonly string _exePath;
    private readonly string _arguments;

    public RegistryStartupManager(string exePath, string arguments)
    {
        _exePath = exePath;
        _arguments = arguments;
    }

    public string GetCommand()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
        return key?.GetValue(ValueName) as string ?? string.Empty;
    }

    public bool IsEnabled() => !string.IsNullOrEmpty(GetCommand());

    public bool Apply(bool enable)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath);

            if (enable)
                key.SetValue(ValueName, StartupCommand.Build(_exePath, _arguments), RegistryValueKind.String);
            else if (key.GetValue(ValueName) is not null)
                key.DeleteValue(ValueName, false);

            return true;
        }
        catch
        {
            return false;
        }
    }
}
