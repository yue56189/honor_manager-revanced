using System.IO;
using System.Text.RegularExpressions;

namespace ECController.App.Tests;

/// <summary>
/// 页面结构守护：「性能控制」「电量控制」拆成两页后的导航顺序与绑定不能被无意改回去。
/// </summary>
public class NavigationLayoutTests
{
    [Fact]
    public void Main_window_has_five_nav_items_in_the_expected_order_with_performance_selected_by_default()
    {
        string xaml = ReadAppFile("MainWindow.xaml");

        string[] expectedContents = { "性能控制", "电量控制", "开机应用", "设置", "远程" };
        int previous = -1;

        foreach (string content in expectedContents)
        {
            int index = xaml.IndexOf($"Content=\"{content}\"", StringComparison.Ordinal);
            Assert.True(index > previous, $"导航项「{content}」缺失或顺序不对。");
            previous = index;
        }

        // 默认选中「性能控制」。
        Assert.Matches(
            new Regex("x:Name=\"PerformanceNav\"[\\s\\S]*?IsChecked=\"True\"", RegexOptions.None),
            xaml);
        Assert.DoesNotContain("x:Name=\"ModeNav\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("<views:ModeView", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Main_window_hosts_two_mode_group_pages_bound_to_performance_and_battery()
    {
        string xaml = ReadAppFile("MainWindow.xaml");

        Assert.Equal(2, Regex.Matches(xaml, "<views:ModeGroupView").Count);
        Assert.Contains("DataContext=\"{Binding Performance}\"", xaml);
        Assert.Contains("DataContext=\"{Binding Battery}\"", xaml);
        Assert.Contains("ElementName=PerformanceNav", xaml);
        Assert.Contains("ElementName=BatteryNav", xaml);
    }

    [Fact]
    public void Mode_group_view_binds_title_empty_state_and_the_shared_options()
    {
        string xaml = ReadAppFile(Path.Combine("Views", "ModeGroupView.xaml"));

        foreach (string binding in new[]
        {
            "{Binding Title}",
            "{Binding EmptyHint}",
            "{Binding GroupName}",
            "{Binding Modes}",
            "{Binding SelectedMode}",
            "{Binding Options.VerifyAfterApply, Mode=TwoWay}",
            "{Binding Options.VerifyAfterApply}",
            "{Binding ApplyCommand}",
            "{Binding ReadCurrentCommand}",
            "{Binding StatusText}",
            "{Binding Results}",
            "{Binding ActualText}"
        })
        {
            Assert.Contains(binding, xaml, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Settings_view_theme_combo_is_bound_to_the_view_model()
    {
        string xaml = ReadAppFile(Path.Combine("Views", "SettingsView.xaml"));

        Assert.Contains("ItemsSource=\"{Binding ThemeOptions}\"", xaml);
        Assert.Contains("SelectedValuePath=\"Value\"", xaml);
        Assert.Contains("SelectedValue=\"{Binding Theme, Mode=TwoWay}\"", xaml);
    }

    private static string ReadAppFile(string relativePath)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);

        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "ECController.App", relativePath);

            if (File.Exists(candidate))
                return File.ReadAllText(candidate);

            dir = dir.Parent;
        }

        throw new FileNotFoundException("找不到 XAML 文件：" + relativePath);
    }
}
