using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;
using System.Windows;

namespace ECController.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private SingleInstanceGuard? _instanceGuard;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        StartupArgs args = StartupArgs.Parse(e.Args);

        if (!IsAdministrator())
        {
            RestartAsAdministrator(e.Args);
            Shutdown();
            return;
        }

        _instanceGuard = new SingleInstanceGuard("Global\\ECController_SingleInstance");

        if (!_instanceGuard.IsFirstInstance)
        {
            Shutdown();
            return;
        }

        MainWindow window = new();
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceGuard?.Dispose();
        base.OnExit(e);
    }

    private static bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static void RestartAsAdministrator(string[] args)
    {
        string exePath = Environment.ProcessPath
            ?? Assembly.GetExecutingAssembly().Location;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = BuildArguments(args),
                UseShellExecute = true,
                Verb = "runas"
            });
        }
        catch
        {
            // 用户拒绝 UAC 时，当前进程由 OnStartup 正常关闭。
        }
    }

    private static string BuildArguments(string[] args)
    {
        return string.Join(
            " ",
            args.Select(arg => arg.Contains(' ') ? "\"" + arg + "\"" : arg));
    }
}
