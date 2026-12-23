using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ECController.App.ViewModels;
using ECController.App.Views;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>
/// 下拉框显示文本的渲染级回归：DisplayMemberPath 必须真的生效，
/// 选中框与下拉项都要显示模式名 / 主题中文名，而不是 CLR 类型名。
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
                window.UpdateLayout();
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
    public void Mode_combo_displays_mode_names_not_type_name()
    {
        _host.Run(() =>
        {
            ParseResult parse = new();
            EcGroup group = new() { Name = "性能模式" };
            foreach (string name in new[] { "智能模式", "Hunter1", "Hunter2" })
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
                window.UpdateLayout();
                Pump();
                ComboBox? combo = FindFirst<ComboBox>(view, _ => true);
                Assert.True(combo is not null, $"HasGroup={main.Performance.HasGroup}, GroupName={main.Performance.GroupName}, Modes={main.Performance.Modes.Count}, IsEmpty={main.Performance.IsEmpty}, VisualChildren={DescribeChildren(view)}");

                Assert.Equal("智能模式", ReadSelectionBoxText(combo));
                Assert.Equal(new[] { "智能模式", "Hunter1", "Hunter2" }, ReadDropDownTexts(combo));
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
            Width = 700,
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
