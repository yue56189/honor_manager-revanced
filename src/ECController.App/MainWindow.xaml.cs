using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using ECController.App.Theme;
using ECController.App.ViewModels;

namespace ECController.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel main, BootSettingsViewModel boot, SettingsViewModel settings)
    {
        InitializeComponent();

        // 窗口级 DataContext 提供「性能控制」/「电量控制」两页的视图模型（各页自行绑定 Performance / Battery）；
        // 「开机应用」页与「设置」页各自使用独立的视图模型。
        DataContext = main;
        BootPage.DataContext = boot;
        SettingsPage.DataContext = settings;

        ApplyMica();

        // 句柄就绪后再设一次（构造时窗口句柄可能还没创建）。
        SourceInitialized += OnSourceInitialized;

        // 主题翻转（含跟随系统的热更新）后重新设置标题栏的深色外观与 Mica 背景。
        ThemeManager.ThemeChanged += OnThemeChanged;
        Closed += OnWindowClosed;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        ApplyMica();
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.CheckAccess())
            ApplyMica();
        else
            Dispatcher.BeginInvoke(new Action(ApplyMica));
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        // 静态事件不能长期持有窗口实例。
        ThemeManager.ThemeChanged -= OnThemeChanged;
        SourceInitialized -= OnSourceInitialized;
        Closed -= OnWindowClosed;
    }

    /// <summary>
    /// 标题栏跟随主题：先设 <c>DWMWA_USE_IMMERSIVE_DARK_MODE</c>（属性 20，Win10 1903+），
    /// 再在 Win11（build 22000+）上设 Mica 背景（属性 38，失败时退回 1029）。
    /// </summary>
    private void ApplyMica()
    {
        try
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;

            if (handle == IntPtr.Zero)
                return;

            int useDarkMode = ThemeManager.IsDark ? 1 : 0;
            _ = DwmSetWindowAttribute(handle, 20, ref useDarkMode, sizeof(int));

            if (Environment.OSVersion.Version.Build < 22000)
                return;

            int backdropType = 2; // DWMSBT_MAINWINDOW
            int status = DwmSetWindowAttribute(
                handle,
                38, // DWMWA_SYSTEMBACKDROP_TYPE
                ref backdropType,
                sizeof(int));

            if (status != 0)
                _ = DwmSetWindowAttribute(handle, 1029, ref backdropType, sizeof(int));
        }
        catch
        {
            // Mica / 深色标题栏失败不影响正常使用。
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        ref int value,
        int size);
}
