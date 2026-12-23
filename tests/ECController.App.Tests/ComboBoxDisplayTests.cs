using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using ECController.App.ViewModels;
using ECController.App.Views;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>
/// 渲染级回归：
/// 1) 主题下拉的 DisplayMemberPath 必须生效（不显示 CLR 类型名）；
/// 2) 模式选择取消下拉，改为一排矩形按钮，Hunter5 用专属配色且默认选中。
/// </summary>
[Collection(WpfAppCollection.Name)]
public sealed class ComboBoxDisplayTests
{
    private readonly WpfTestHost _host;

    public ComboBoxDisplayTests(WpfTestHost host)
    {
        _host = host;
    }

    [Fact]
    public void Theme_combo_displays_display_member_not_type_name()
    {
        _host.Run(() =>
        {
            SettingsViewModel settings = new(new AppSettings(), string.Empty);
            SettingsView view = new() { DataContext = settings };
            Window window = Show(view);

            try
            {
                Pump();
                ComboBox combo = (ComboBox)view.FindName("ThemeCombo");
                Assert.NotNull(combo);

                Assert.Equal("跟随系统", ReadSelectionBoxText(combo));
                Assert.Equal(new[] { "跟随系统", "浅色", "深色" }, ReadDropDownTexts(combo));

                settings.Theme = ThemePreference.Dark;
                Pump();
                Assert.Equal("深色", ReadSelectionBoxText(combo));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Mode_selector_is_a_row_of_rectangles_with_Hunter5_special_color_selected_by_default()
    {
        _host.Run(() =>
        {
            ParseResult parse = new();
            EcGroup group = new() { Name = "性能模式" };
            foreach (string name in new[] { "智能模式", "Hunter1", "Hunter2", "Hunter3", "Hunter4", "Hunter5" })
            {
                EcMode mode = new() { Name = name };
                mode.Items.Add(new EcItem { Address = 0x78, Value = 0x00 });
                group.Modes.Add(mode);
            }
            parse.Groups.Add(group);

            MainViewModel main = new(
                new EcService(new StubEcAccess(), 0),
                new NullRemoteTransport(),
                parse,
                new AppSettings());

            ModeGroupView view = new() { DataContext = main.Performance };
            Window window = Show(view);

            try
            {
                Pump();
                ListBox? list = view.FindName("ModeList") as ListBox;
                Assert.NotNull(list);
                UniformGrid? panel = FindFirst<UniformGrid>(list, _ => true);
                Assert.NotNull(panel);
                Assert.Equal(1, panel.Rows);

                string[] expectedNames = { "智能模式", "Hunter1", "Hunter2", "Hunter3", "Hunter4", "Hunter5" };
                Assert.Equal(expectedNames, ReadModeButtonTexts(list));

                Assert.Equal("Hunter5", main.Performance.SelectedMode?.Name);
                Assert.Equal(5, list.SelectedIndex);

                Color? normalColor = ReadModeButtonBackground(list, 0);
                Color? hunterColor = ReadModeButtonBackground(list, 5);
                Assert.NotNull(normalColor);
                Assert.NotNull(hunterColor);
                Assert.NotEqual(normalColor, hunterColor);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Window Show(UIElement content)
    {
        Window window = new()
        {
            Content = content,
            Width = 900,
            Height = 500,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000,
            Top = -20000
        };
        window.Show();
        window.ApplyTemplate();
        (content as FrameworkElement)?.ApplyTemplate();
        window.UpdateLayout();
        return window;
    }

    private static void Pump()
    {
        for (int i = 0; i < 5; i++)
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Render);
    }

    private static string ReadSelectionBoxText(ComboBox combo)
    {
        combo.ApplyTemplate();
        if (combo.Template.FindName("ContentSite", combo) is not ContentPresenter site)
            return "<no ContentSite>";

        site.UpdateLayout();
        TextBlock? block = FindFirst<TextBlock>(site, tb => !string.IsNullOrEmpty(tb.Text));
        return block?.Text ?? $"<no TextBlock; c={site.Content?.GetType().Name},tpl={site.ContentTemplate is not null},sel={site.ContentTemplateSelector is not null},ch={DescribeChildren(site)}>";
    }

    private static string[] ReadDropDownTexts(ComboBox combo)
    {
        combo.IsDropDownOpen = true;
        Pump();
        combo.UpdateLayout();

        List<string> texts = new();
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.ItemContainerGenerator.ContainerFromIndex(i) is not ComboBoxItem item)
            {
                texts.Add("<no container>");
                continue;
            }

            item.ApplyTemplate();
            item.UpdateLayout();
            TextBlock? block = FindFirst<TextBlock>(item, tb => !string.IsNullOrEmpty(tb.Text));
            texts.Add(block?.Text ?? "<no TextBlock>");
        }

        combo.IsDropDownOpen = false;
        Pump();
        return texts.ToArray();
    }

    private static string[] ReadModeButtonTexts(ListBox list)
    {
        List<string> texts = new();
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (list.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem item)
            {
                texts.Add("<no container>");
                continue;
            }

            item.ApplyTemplate();
            item.UpdateLayout();
            TextBlock? block = FindFirst<TextBlock>(item, tb => !string.IsNullOrEmpty(tb.Text));
            texts.Add(block?.Text ?? "<no TextBlock>");
        }
        return texts.ToArray();
    }

    private static Color? ReadModeButtonBackground(ListBox list, int index)
    {
        if (list.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem item)
            return null;

        item.ApplyTemplate();
        item.UpdateLayout();
        if (item.Template.FindName("ModeBorder", item) is Border border
            && border.Background is SolidColorBrush brush)
            return brush.Color;

        return null;
    }

    private static string DescribeChildren(DependencyObject root)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        List<string> names = new();
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            names.Add(child.GetType().Name + (child is FrameworkElement fe && !string.IsNullOrEmpty(fe.Name) ? "#" + fe.Name : ""));
        }
        return string.Join(",", names);
    }

    private static T? FindFirst<T>(DependencyObject root, Func<T, bool> predicate)
        where T : DependencyObject
    {
        if (root is T match && predicate(match))
            return match;

        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            T? found = FindFirst<T>(VisualTreeHelper.GetChild(root, i), predicate);
            if (found is not null)
                return found;
        }

        return null;
    }

    private sealed class StubEcAccess : IEcAccess
    {
        public bool IsReady => true;
        public void Initialize() { }
        public byte Read(byte address, int waitMs) => 0;
        public void Write(byte address, byte value, int waitMs) { }
        public void Dispose() { }
    }
}
