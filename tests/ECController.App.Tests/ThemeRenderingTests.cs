using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ECController.App.Theme;
using ECController.App.ViewModels;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;
using ECController.Core.Startup;

namespace ECController.App.Tests;

/// <summary>
/// 换肤的渲染级验证：同一个 <see cref="System.Windows.Application"/> 实例里切换主题，
/// <see cref="MainWindow"/> 的窗口背景、卡片背景、正文颜色必须真的变成深色（再切回浅色）；
/// 以及设置页的主题下拉必须真正双向绑定到 <see cref="SettingsViewModel.Theme"/>。
/// 与 <see cref="StatusColumnTests"/> 共用 <see cref="WpfTestHost"/>（一个 AppDomain 只有一个 Application）。
/// </summary>
[Collection(WpfAppCollection.Name)]
public sealed class ThemeRenderingTests
{
    private static readonly Color LightWindow = Color.FromRgb(0xED, 0xF3, 0xF8);
    private static readonly Color LightCard = Color.FromRgb(0xFF, 0xFF, 0xFF);
    private static readonly Color LightText = Color.FromRgb(0x0B, 0x25, 0x45);

    private static readonly Color DarkWindow = Color.FromRgb(0x0B, 0x1A, 0x2A);
    private static readonly Color DarkCard = Color.FromRgb(0x13, 0x27, 0x3B);
    private static readonly Color DarkText = Color.FromRgb(0xE8, 0xF1, 0xFA);

    // 左侧导航项（未选中）继承 NavItemStyle 的 Foreground = TextSecondaryBrush。
    private static readonly Color LightNavText = Color.FromRgb(0x5B, 0x73, 0x90);
    private static readonly Color DarkNavText = Color.FromRgb(0x9F, 0xB6, 0xCD);

    private readonly WpfTestHost _host;

    public ThemeRenderingTests(WpfTestHost host)
    {
        _host = host;
    }

    [Fact]
    public void Switching_theme_repaints_window_card_and_title_brushes()
    {
        _host.Run(() =>
        {
            ThemeManager.Apply(ThemePreference.Light);

            MainViewModel main = new(
                new EcService(new FakeEcAccess(), 0),
                new NullRemoteTransport(),
                ParseWithBothGroups(),
                new AppSettings());
            BootSettingsViewModel boot = new(new AppSettings(), new StubStartupManager(), string.Empty);
            SettingsViewModel settings = new(new AppSettings(), string.Empty);

            MainWindow window = new(main, boot, settings)
            {
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                Top = -20000
            };

            try
            {
                window.Show();
                window.UpdateLayout();
                Pump();

                Border card = FindVisibleCard(window);
                TextBlock title = FindSectionTitle(window, "性能控制");
                TextBlock navItem = FindVisibleText(window, "开机应用");

                Assert.False(ThemeManager.IsDark);
                Assert.Equal(LightWindow, ColorOf(window.Background));
                Assert.Equal(LightCard, ColorOf(card.Background));
                Assert.Equal(LightText, ColorOf(title.Foreground));
                Assert.Equal(LightNavText, ColorOf(navItem.Foreground));

                // 深色：窗口背景 / 卡片背景 / 正文颜色都要真的变。
                ThemeManager.Apply(ThemePreference.Dark);
                window.UpdateLayout();
                Pump();

                Assert.True(ThemeManager.IsDark);
                Assert.Equal(DarkWindow, ColorOf(window.Background));
                Assert.Equal(DarkCard, ColorOf(card.Background));
                Assert.Equal(DarkText, ColorOf(title.Foreground));
                // 导航项来自样式（Style Setter）/ 控件模板触发器的 DynamicResource，也必须跟着变。
                Assert.Equal(DarkNavText, ColorOf(navItem.Foreground));

                // 再切回浅色：同样立即生效。
                ThemeManager.Apply(ThemePreference.Light);
                window.UpdateLayout();
                Pump();

                Assert.False(ThemeManager.IsDark);
                Assert.Equal(LightWindow, ColorOf(window.Background));
                Assert.Equal(LightCard, ColorOf(card.Background));
                Assert.Equal(LightText, ColorOf(title.Foreground));
                Assert.Equal(LightNavText, ColorOf(navItem.Foreground));
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(ThemePreference.Light);
            }
        });
    }

    [Fact]
    public void Settings_theme_combo_is_two_way_bound_to_the_view_model()
    {
        _host.Run(() =>
        {
            SettingsViewModel settings = new(new AppSettings(), string.Empty);
            ECController.App.Views.SettingsView view = new() { DataContext = settings };

            Window window = new()
            {
                Content = view,
                Width = 700,
                Height = 500,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                Top = -20000
            };

            try
            {
                window.Show();
                window.UpdateLayout();
                Pump();

                ComboBox combo = (ComboBox)view.FindName("ThemeCombo");

                Assert.NotNull(combo);
                Assert.Equal(3, combo.Items.Count);
                Assert.Equal(ThemePreference.System, combo.SelectedValue);
                Assert.Equal(0, combo.SelectedIndex);

                // 视图模型 → 下拉框
                settings.Theme = ThemePreference.Dark;
                Pump();

                Assert.Equal(ThemePreference.Dark, combo.SelectedValue);
                Assert.Equal(2, combo.SelectedIndex);

                // 下拉框 → 视图模型（设置页的主题一选就改 _settings.Theme）
                combo.SelectedIndex = 1;
                Pump();

                Assert.Equal(ThemePreference.Light, settings.Theme);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static ParseResult ParseWithBothGroups()
    {
        EcMode performanceMode = new() { Name = "智能模式" };
        performanceMode.Items.Add(new EcItem { Address = 0x78, Value = 0x00 });

        EcGroup performance = new() { Name = "性能模式" };
        performance.Modes.Add(performanceMode);

        EcMode batteryMode = new() { Name = "100%" };
        batteryMode.Items.Add(new EcItem { Address = 0xE4, Value = 0x5F });

        EcGroup battery = new() { Name = "电池管理" };
        battery.Modes.Add(batteryMode);

        ParseResult parse = new();
        parse.Groups.Add(performance);
        parse.Groups.Add(battery);
        return parse;
    }

    private static Border FindVisibleCard(DependencyObject root)
    {
        Border? card = FindFirst<Border>(root, border => border.IsVisible && IsCardBorder(border));
        return card ?? throw new Xunit.Sdk.XunitException("没找到可见的卡片（CardStyle）Border。");
    }

    private static TextBlock FindSectionTitle(DependencyObject root, string text)
    {
        // 左侧导航项的文字也是「性能控制」，这里用 SectionTitleStyle 把页面标题挑出来。
        object? titleStyle = Application.Current?.TryFindResource("SectionTitleStyle");

        TextBlock? block = FindFirst<TextBlock>(
            root,
            candidate => candidate.IsVisible
                && candidate.Text == text
                && candidate.Style is not null
                && ReferenceEquals(candidate.Style, titleStyle));

        return block ?? throw new Xunit.Sdk.XunitException($"没找到可见的页面标题「{text}」。");
    }

    private static TextBlock FindVisibleText(DependencyObject root, string text)
    {
        TextBlock? block = FindFirst<TextBlock>(root, candidate => candidate.IsVisible && candidate.Text == text);
        return block ?? throw new Xunit.Sdk.XunitException($"没找到可见文本「{text}」。");
    }

    private static bool IsCardBorder(Border border)
    {
        object? cardStyle = Application.Current?.TryFindResource("CardStyle");
        return border.Style is not null && ReferenceEquals(border.Style, cardStyle);
    }

    private static T? FindFirst<T>(DependencyObject root, Func<T, bool> predicate)
        where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);

        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T typed && predicate(typed))
                return typed;

            T? nested = FindFirst(child, predicate);

            if (nested is not null)
                return nested;
        }

        return null;
    }

    private static Color ColorOf(object? brush)
    {
        return brush is SolidColorBrush solid ? solid.Color : Color.FromRgb(0, 0, 0);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeEcAccess : IEcAccess
    {
        public bool IsReady => true;

        public void Initialize()
        {
        }

        public byte Read(byte address, int waitMs) => 0x00;

        public void Write(byte address, byte value, int waitMs)
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class StubStartupManager : IStartupManager
    {
        public bool IsEnabled() => false;

        public bool Apply(bool enable) => true;

        public string GetCommand() => string.Empty;
    }
}
