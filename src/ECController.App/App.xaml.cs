using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Windows;
using ECController.App.Theme;
using ECController.App.ViewModels;
using ECController.Core.Config;
using ECController.Core.Driver;
using ECController.Core.Logging;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;
using ECController.Core.Startup;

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

        string settingsPath = Path.Combine(AppContext.BaseDirectory, "config.json");
        string addressPath = Path.Combine(AppContext.BaseDirectory, "Data", "ec ADDRESS.txt");

        AppSettings settings = SettingsManager.Load(settingsPath);

        // 主题：订阅一次系统主题变化（跟随系统时热更新），并在建窗口之前先把颜色字典换成目标主题。
        ThemeManager.Initialize();
        ThemeManager.Apply(settings.Theme);

        ParseResult parse = AddressParser.ParseFile(addressPath);

        IEcAccess ecAccess = TryCreateEcAccess();
        EcService ecService = new(ecAccess, settings.WaitTimeMs);

        if (args.ApplyOnly)
        {
            BootApplyRunner.Run(settings, parse, ecService, ecAccess);
            Shutdown();
            return;
        }

        string exePath = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, AppDomain.CurrentDomain.FriendlyName);
        IStartupManager startupManager = new StartupManager(exePath, "--apply-only");

        MainViewModel main = new(
            ecService,
            new NullRemoteTransport(),
            parse,
            settings,
            settingsPath);
        BootSettingsViewModel boot = new(settings, startupManager, settingsPath, parse.Groups);

        // 主题下拉一选中就调用 ThemeManager.Apply 立即生效（并自行落盘）。
        SettingsViewModel settingsViewModel = new(settings, settingsPath, ThemeManager.Apply);

        MainWindow window = new(main, boot, settingsViewModel);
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
            ?? Path.Combine(AppContext.BaseDirectory, AppDomain.CurrentDomain.FriendlyName);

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

    private static IEcAccess TryCreateEcAccess()
    {
        try
        {
            EmbeddedDriverManager manager = new(
                EmbeddedDriverManager.ResourceName,
                EmbeddedDriverManager.ExpectedSha256);
            string driverPath = manager.Prepare(
                new AssemblyDriverResource(),
                new FileSystem());

            IEcPort port = new WinRing0Port(driverPath);
            port.Initialize();
            return new AcpiEcAccess(port);
        }
        catch (Exception ex)
        {
            Logger.Error("EC 驱动初始化失败，界面将以断开状态启动。", ex);
            return new DisconnectedEcAccess();
        }
    }
}
