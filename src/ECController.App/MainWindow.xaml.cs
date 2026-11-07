using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ECController.App.ViewModels;
using ECController.Core.Models;

namespace ECController.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel main, BootSettingsViewModel boot, SettingsViewModel settings)
    {
        InitializeComponent();

        DataContext = main;
        BootTab.DataContext = boot;
        SettingsTab.DataContext = settings;

        PopulateThemeCombo();
        ApplyMica();
    }

    private void PopulateThemeCombo()
    {
        ThemeCombo.Items.Add(new ComboBoxItem
        {
            Content = "跟随系统",
            Tag = ThemePreference.System
        });
        ThemeCombo.Items.Add(new ComboBoxItem
        {
            Content = "浅色",
            Tag = ThemePreference.Light
        });
        ThemeCombo.Items.Add(new ComboBoxItem
        {
            Content = "深色",
            Tag = ThemePreference.Dark
        });

        ThemeCombo.SelectedValuePath = "Tag";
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
