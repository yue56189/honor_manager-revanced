using System.IO;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>
/// 「实际值」列显示守护：无读数（未校验 / 读写失败）时显示占位符「—」，
/// 而不是 StringFormat 对 null 渲染出的半截「0x」。
/// </summary>
public class ActualValueDisplayTests
{
    [Fact]
    public void ActualText_uses_placeholder_when_value_is_missing()
    {
        Assert.Equal("—", new EcItemResult { Address = 0x78, Target = 0x01 }.ActualText);
        Assert.Equal("0xA0", new EcItemResult { Address = 0x79, Target = 0xA0, Actual = 0xA0 }.ActualText);
        Assert.Equal("0x00", new EcItemResult { Address = 0x7A, Target = 0x00, Actual = 0x00 }.ActualText);
        Assert.Equal("—", new EcItemResult { Address = 0x7B, Target = 0x01, Error = "写入失败" }.ActualText);
    }

    [Fact]
    public void Mode_group_view_binds_actual_column_to_placeholder_aware_property()
    {
        string xaml = File.ReadAllText(FindModeGroupView());

        Assert.Contains("Binding=\"{Binding ActualText}\"", xaml);
        Assert.DoesNotContain("Binding=\"{Binding Actual,", xaml);
    }

    private static string FindModeGroupView()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);

        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "ECController.App", "Views", "ModeGroupView.xaml");

            if (File.Exists(candidate))
                return candidate;

            dir = dir.Parent;
        }

        throw new FileNotFoundException("找不到 ModeGroupView.xaml");
    }
}
