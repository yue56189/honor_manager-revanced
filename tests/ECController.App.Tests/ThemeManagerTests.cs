using ECController.App.Theme;
using ECController.Core.Models;

namespace ECController.App.Tests;

/// <summary>
/// 主题解析的纯逻辑守护（不触碰 <see cref="System.Windows.Application"/>，可并行跑）。
/// 颜色字典的 key 一致性与画刷引用方式见 <see cref="ThemeResourceTests"/>；
/// 真实渲染下的换肤效果见 <see cref="ThemeRenderingTests"/>。
/// </summary>
public class ThemeManagerTests
{
    [Theory]
    [InlineData(ThemePreference.Light, true, false)]
    [InlineData(ThemePreference.Light, false, false)]
    [InlineData(ThemePreference.Dark, true, true)]
    [InlineData(ThemePreference.Dark, false, true)]
    [InlineData(ThemePreference.System, true, false)]
    [InlineData(ThemePreference.System, false, true)]
    public void ResolveIsDark_maps_preference_and_system_state(
        ThemePreference preference,
        bool systemUsesLight,
        bool expectedIsDark)
    {
        Assert.Equal(expectedIsDark, ThemeManager.ResolveIsDark(preference, systemUsesLight));
    }

    [Fact]
    public void ResolveIsDark_treats_unknown_preference_as_system()
    {
        Assert.False(ThemeManager.ResolveIsDark((ThemePreference)99, systemUsesLight: true));
        Assert.True(ThemeManager.ResolveIsDark((ThemePreference)99, systemUsesLight: false));
    }

    [Fact]
    public void ReadSystemUsesLight_returns_a_bool_without_throwing()
    {
        // 真实机器上取决于系统设置：这里只断言「读得到、不抛」。
        _ = ThemeManager.ReadSystemUsesLight();
    }

    [Fact]
    public void Theme_changed_event_can_be_subscribed_and_removed()
    {
        EventHandler handler = (_, _) => { };

        ThemeManager.ThemeChanged += handler;
        ThemeManager.ThemeChanged -= handler;
    }
}
