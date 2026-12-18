using System.IO;
using System.Text.RegularExpressions;

namespace ECController.App.Tests;

/// <summary>
/// XAML 一致性守护：
/// 1) 除 <c>Theme/Colors.xaml</c> / <c>Theme/Colors.Dark.xaml</c> 的 &lt;Color&gt; 定义外不得出现字面十六进制颜色；
/// 2) 所有 <c>{StaticResource Key}</c> / <c>{DynamicResource Key}</c> 必须能解析到
///    Colors.xaml / Colors.Dark.xaml / Styles.xaml / 同文件内定义的资源；
/// 3) 浅色与深色两本颜色字典的 key 集合必须完全一致（否则切主题会缺画刷）；
/// 4) 画刷引用必须用 <c>{DynamicResource ...}</c>（StaticResource 只在加载时解析一次，切主题不会变）。
/// </summary>
public class ThemeResourceTests
{
    private static readonly string[] ColorDictionaryFileNames = { "Colors.xaml", "Colors.Dark.xaml" };

    private static readonly Regex CommentRegex = new(@"<!--.*?-->", RegexOptions.Singleline);
    private static readonly Regex HexColorRegex = new(@"#[0-9A-Fa-f]{3,8}\b", RegexOptions.Compiled);
    private static readonly Regex KeyDefinitionRegex = new(@"x:Key=""([^""]+)""", RegexOptions.Compiled);
    private static readonly Regex ResourceReferenceRegex = new(@"\{(?:StaticResource|DynamicResource)\s+([A-Za-z0-9_.:-]+)\s*\}", RegexOptions.Compiled);
    private static readonly Regex StaticBrushReferenceRegex = new(@"\{StaticResource\s+[A-Za-z0-9_.:-]*Brush\s*\}", RegexOptions.Compiled);

    [Fact]
    public void Xaml_files_have_no_literal_hex_colors_outside_the_colors_dictionaries()
    {
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        List<string> offenders = new();

        foreach (string file in EnumerateXamlFiles(appDir))
        {
            string text = StripComments(File.ReadAllText(file));
            string name = Path.GetFileName(file);
            bool isColorDictionary = ColorDictionaryFileNames.Contains(name, StringComparer.Ordinal);

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (isColorDictionary && lines[i].Contains("<Color ", StringComparison.Ordinal))
                    continue;

                if (HexColorRegex.IsMatch(lines[i]))
                    offenders.Add($"{name}:{i + 1}: {lines[i].Trim()}");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "发现字面十六进制颜色（应改用 Theme/Colors*.xaml 中的画刷）：\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void Every_static_and_dynamic_resource_key_resolves()
    {
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        HashSet<string> globalKeys = new(StringComparer.Ordinal);

        foreach (string name in new[] { "Colors.xaml", "Colors.Dark.xaml", "Styles.xaml" })
        {
            string path = Path.Combine(appDir, "Theme", name);

            foreach (Match match in KeyDefinitionRegex.Matches(StripComments(File.ReadAllText(path))))
                globalKeys.Add(match.Groups[1].Value);
        }

        List<string> unresolved = new();

        foreach (string file in EnumerateXamlFiles(appDir))
        {
            string text = StripComments(File.ReadAllText(file));
            HashSet<string> localKeys = new(
                KeyDefinitionRegex.Matches(text).Select(m => m.Groups[1].Value),
                StringComparer.Ordinal);

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                foreach (Match match in ResourceReferenceRegex.Matches(lines[i]))
                {
                    string key = match.Groups[1].Value;

                    if (!globalKeys.Contains(key) && !localKeys.Contains(key))
                        unresolved.Add($"{Path.GetFileName(file)}:{i + 1}: {key}");
                }
            }
        }

        Assert.True(
            unresolved.Count == 0,
            "发现无法解析的 StaticResource / DynamicResource：\n" + string.Join("\n", unresolved));
    }

    [Fact]
    public void Light_and_dark_color_dictionaries_define_exactly_the_same_keys()
    {
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        string themeDir = Path.Combine(appDir, "Theme");
        string[] lightKeys = ReadKeys(Path.Combine(themeDir, "Colors.xaml"));
        string[] darkKeys = ReadKeys(Path.Combine(themeDir, "Colors.Dark.xaml"));

        Assert.Equal(lightKeys, darkKeys);
        Assert.Equal(32, lightKeys.Length); // 16 个 Color + 16 个 Brush
    }

    [Fact]
    public void Every_color_has_a_matching_brush_with_the_same_prefix()
    {
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        string themeDir = Path.Combine(appDir, "Theme");

        foreach (string name in ColorDictionaryFileNames)
        {
            string text = StripComments(File.ReadAllText(Path.Combine(themeDir, name)));

            string[] colorKeys = Regex.Matches(text, @"<Color\s+x:Key=""([^""]+)""")
                .Select(m => m.Groups[1].Value)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToArray();

            string[] brushKeys = Regex.Matches(text, @"<SolidColorBrush\s+x:Key=""([^""]+)""")
                .Select(m => m.Groups[1].Value)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(16, colorKeys.Length);
            Assert.Equal(16, brushKeys.Length);

            string[] expectedBrushKeys = colorKeys
                .Select(k => k.EndsWith("Color", StringComparison.Ordinal)
                    ? k[..^"Color".Length] + "Brush"
                    : k + "Brush")
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(expectedBrushKeys, brushKeys);
        }
    }

    [Fact]
    public void App_xaml_merges_the_light_color_dictionary_before_the_styles_dictionary()
    {
        // WpfTestHost 按同样的顺序合并两本字典（见 WpfTestHost.MergedSources）；App.xaml 变了要同步改宿主。
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        string text = StripComments(File.ReadAllText(Path.Combine(appDir, "App.xaml")));

        int colors = text.IndexOf("Theme/Colors.xaml", StringComparison.Ordinal);
        int styles = text.IndexOf("Theme/Styles.xaml", StringComparison.Ordinal);

        Assert.True(colors >= 0, "App.xaml 必须合并 Theme/Colors.xaml");
        Assert.True(styles >= 0, "App.xaml 必须合并 Theme/Styles.xaml");
        Assert.True(colors < styles, "颜色字典必须合并到 Styles.xaml 之前");
        Assert.DoesNotContain("Colors.Dark.xaml", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Brush_references_use_dynamic_resource_so_theme_switch_takes_effect()
    {
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        List<string> offenders = new();

        foreach (string file in EnumerateXamlFiles(appDir))
        {
            string text = StripComments(File.ReadAllText(file));

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (StaticBrushReferenceRegex.IsMatch(lines[i]))
                    offenders.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "画刷必须用 {DynamicResource ...} 引用，否则切换主题不会变色：\n" + string.Join("\n", offenders));
    }

    private static string[] ReadKeys(string path)
    {
        return KeyDefinitionRegex.Matches(StripComments(File.ReadAllText(path)))
            .Select(m => m.Groups[1].Value)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToArray();
    }

    private static string StripComments(string xaml) => CommentRegex.Replace(xaml, string.Empty);

    private static IEnumerable<string> EnumerateXamlFiles(string appDir)
    {
        return Directory.EnumerateFiles(appDir, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    private static string? FindAppProjectDir()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);

        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "ECController.App");

            if (Directory.Exists(candidate))
                return candidate;

            dir = dir.Parent;
        }

        return null;
    }
}
