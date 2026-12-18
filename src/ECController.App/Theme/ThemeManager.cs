using System.Collections.ObjectModel;
using System.Windows;
using ECController.Core.Models;
using Microsoft.Win32;

namespace ECController.App.Theme;

/// <summary>
/// 深浅色主题的落地实现：把 <see cref="Application.Resources"/> 里的颜色字典整本换成
/// <c>Theme/Colors.xaml</c>（浅色）或 <c>Theme/Colors.Dark.xaml</c>（深色），
/// 并在偏好为 <see cref="ThemePreference.System"/> 时跟随系统深浅色热更新。
/// </summary>
/// <remarks>
/// 纯逻辑部分（<see cref="ResolveIsDark"/>）与读系统开关（<see cref="ReadSystemUsesLight"/>）
/// 都不依赖 <see cref="Application.Current"/>，可在没有 WPF 应用的单元测试里直接断言。
/// </remarks>
public static class ThemeManager
{
    private const string AssemblyPrefix = "/ECController.App;component/";
    private const string LightSource = "Theme/Colors.xaml";
    private const string DarkSource = "Theme/Colors.Dark.xaml";

    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValueName = "AppsUseLightTheme";

    private static bool _initialized;
    private static ThemePreference _preference = ThemePreference.System;

    /// <summary>当前是否深色。默认浅色（与 App.xaml 里默认加载的 Colors.xaml 一致）。</summary>
    public static bool IsDark { get; private set; }

    /// <summary>最近一次应用的偏好（<see cref="ThemePreference.System"/> 表示跟随系统）。</summary>
    public static ThemePreference Preference => _preference;

    /// <summary>
    /// 主题是否真的发生翻转（<see cref="IsDark"/> 变化）时触发；在 UI 线程上。
    /// 窗口用它重新设置标题栏（Mica / 深色标题栏）。
    /// </summary>
    public static event EventHandler? ThemeChanged;

    /// <summary>
    /// 纯逻辑：由偏好与系统当前是否浅色算出实际是否深色。
    /// Light → 浅色；Dark → 深色；System → 取系统相反值。
    /// </summary>
    /// <param name="preference">用户选择的主题偏好。</param>
    /// <param name="systemUsesLight">系统当前是否使用浅色（<see cref="ReadSystemUsesLight"/> 的结果）。</param>
    public static bool ResolveIsDark(ThemePreference preference, bool systemUsesLight)
    {
        return preference switch
        {
            ThemePreference.Light => false,
            ThemePreference.Dark => true,
            _ => !systemUsesLight
        };
    }

    /// <summary>
    /// 读取系统「应用使用浅色主题」开关：
    /// <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme</c>，
    /// REG_DWORD，1 = 浅色、0 = 深色；键或值缺失（以及任何读取失败）按浅色处理。
    /// </summary>
    public static bool ReadSystemUsesLight()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);

            if (key is null)
                return true;

            object? raw = key.GetValue(AppsUseLightThemeValueName);

            if (raw is int value)
                return value != 0;

            return true;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// 启动时调用一次：订阅系统主题变化事件。重复调用只会订阅一次；
    /// 没有系统消息循环的环境下订阅失败也不影响手动切换主题。
    /// </summary>
    public static void Initialize()
    {
        if (_initialized)
            return;

        _initialized = true;

        try
        {
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }
        catch
        {
            // 订阅失败（例如非交互式会话）时忽略：手动切换仍然可用。
        }
    }

    /// <summary>
    /// 应用主题偏好：算出是否深色 → 替换颜色字典 → 更新 <see cref="IsDark"/> → 必要时触发 <see cref="ThemeChanged"/>。
    /// 没有 <see cref="Application.Current"/> 或找不到颜色字典时静默返回，不会抛异常。
    /// </summary>
    /// <param name="preference">用户选择的主题偏好。</param>
    public static void Apply(ThemePreference preference)
    {
        _preference = preference;

        // 只有「跟随系统」时才去读注册表；显式浅/深色不看系统。
        bool systemUsesLight = preference == ThemePreference.System
            ? ReadSystemUsesLight()
            : true;

        bool isDark = ResolveIsDark(preference, systemUsesLight);
        bool changed = isDark != IsDark;

        IsDark = isDark;

        // 字典替换失败（无 Application / 找不到字典）时依然保留 IsDark 状态，只是颜色不会变。
        _ = TrySwapColorDictionary(isDark);

        if (changed)
            ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// 仅在当前偏好为「跟随系统」时重新读取系统主题并应用；手动选了浅色/深色则什么都不做。
    /// </summary>
    public static void RefreshFromSystem()
    {
        if (_preference != ThemePreference.System)
            return;

        Apply(ThemePreference.System);
    }

    private static void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (!IsThemeRelevant(e.Category))
            return;

        try
        {
            Application? app = Application.Current;

            if (app is null)
            {
                RefreshFromSystem();
                return;
            }

            // SystemEvents 在自己的线程上触发：需要切回 UI 线程再做资源字典替换。
            if (app.Dispatcher.CheckAccess())
                RefreshFromSystem();
            else
                app.Dispatcher.BeginInvoke(new Action(RefreshFromSystem));
        }
        catch
        {
            // 应用正在退出（Dispatcher 已关闭）等情况忽略即可。
        }
    }

    private static bool IsThemeRelevant(UserPreferenceCategory category)
    {
        return category is UserPreferenceCategory.General
            or UserPreferenceCategory.Color
            or UserPreferenceCategory.VisualStyle
            or UserPreferenceCategory.Desktop
            or UserPreferenceCategory.Window;
    }

    /// <summary>
    /// 把 <see cref="Application.Current"/> 的合并字典里的颜色字典换成目标主题那一本（原位替换，保持顺序）。
    /// 找不到颜色字典、或已经不是目标主题但换不上去时返回 false。
    /// </summary>
    private static bool TrySwapColorDictionary(bool isDark)
    {
        Application? app = Application.Current;

        if (app is null)
            return false;

        try
        {
            ResourceDictionary? resources = app.Resources;

            if (resources is null)
                return false;

            Collection<ResourceDictionary> merged = resources.MergedDictionaries;

            for (int i = 0; i < merged.Count; i++)
            {
                if (!IsColorDictionary(merged[i]))
                    continue;

                // 已经是目标主题那一本：不需要换，避免每次 Apply 都重建字典导致整窗重绘。
                if (IsDarkSource(merged[i].Source) == isDark)
                    return true;

                ResourceDictionary? replacement = LoadColorDictionary(isDark);

                if (replacement is null)
                    return false;

                // 原位替换：颜色字典必须留在 Styles.xaml 之前（顺序不变）。
                merged[i] = replacement;
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>判断某个合并字典是不是颜色字典（按 Source 结尾文件名匹配，兼容相对 / pack 两种写法）。</summary>
    private static bool IsColorDictionary(ResourceDictionary dictionary)
    {
        string? source = dictionary.Source?.OriginalString;

        if (string.IsNullOrEmpty(source))
            return false;

        return source.EndsWith("Colors.Dark.xaml", StringComparison.OrdinalIgnoreCase)
            || source.EndsWith("Colors.xaml", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDarkSource(Uri? source)
    {
        string? text = source?.OriginalString;

        return !string.IsNullOrEmpty(text)
            && text.EndsWith("Colors.Dark.xaml", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 加载目标主题的颜色字典：优先用带程序集名的 package 形式（相对 base URI 无关，单测里也能用），
    /// 失败再退回相对路径。
    /// </summary>
    private static ResourceDictionary? LoadColorDictionary(bool isDark)
    {
        string relative = isDark ? DarkSource : LightSource;

        foreach (string candidate in new[] { AssemblyPrefix + relative, relative })
        {
            try
            {
                ResourceDictionary dictionary = new() { Source = new Uri(candidate, UriKind.Relative) };

                if (dictionary.Keys.Count > 0)
                    return dictionary;
            }
            catch
            {
                // 换一种 URI 形式再试。
            }
        }

        return null;
    }
}
