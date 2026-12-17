using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using ECController.App.ViewModels;
using ECController.Core.Models;

namespace ECController.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel main, BootSettingsViewModel boot, SettingsViewModel settings)
    {
        InitializeComponent();

        // 主窗口与「模式」页共用 MainViewModel；开机应用页与设置页各自使用独立的视图模型。
        DataContext = main;
        BootPage.DataContext = boot;
        SettingsPage.DataContext = settings;

        PopulateThemeCombo();
        ApplyMica();
    }

    /// <summary>
    /// 主题下拉框的选项由代码创建（项值类型为 <see cref="ThemePreference"/>，通过 Tag 携带）。
    /// </summary>
    private void PopulateThemeCombo()
    {
        ComboBox themeCombo = SettingsPage.ThemeCombo;
        themeCombo.SelectedValuePath = "Tag";

        themeCombo.Items.Add(new ComboBoxItem
        {
            Content = "跟随系统",
            Tag = ThemePreference.System
        });
        themeCombo.Items.Add(new ComboBoxItem
        {
            Content = "浅色",
            Tag = ThemePreference.Light
        });
        themeCombo.Items.Add(new ComboBoxItem
        {
            Content = "深色",
            Tag = ThemePreference.Dark
        });
    }

    private void ApplyMica()
    {
        if (Environment.OSVersion.Version.Build < 22000)
            return;

        try
        {
            IntPtr handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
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
            // Mica 失败不影响正常使用。
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        ref int value,
        int size);
}
