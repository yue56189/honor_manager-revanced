using System.IO;
using System.Text.RegularExpressions;

namespace ECController.App.Tests;

/// <summary>
/// XAML 一致性守护：
/// 1) 除 <c>Theme/Colors.xaml</c> 的 &lt;Color&gt; 定义外不得出现字面十六进制颜色（肯尼迪配色单一来源）；
/// 2) 所有 <c>{StaticResource Key}</c> 必须能解析到 Colors.xaml / Styles.xaml / 同文件内定义的资源。
/// </summary>
public class ThemeResourceTests
{
    private static readonly Regex CommentRegex = new(@"<!--.*?-->", RegexOptions.Singleline);
    private static readonly Regex HexColorRegex = new(@"#[0-9A-Fa-f]{3,8}\b", RegexOptions.Compiled);
    private static readonly Regex KeyDefinitionRegex = new(@"x:Key=""([^""]+)""", RegexOptions.Compiled);
    private static readonly Regex StaticResourceRegex = new(@"\{StaticResource\s+([A-Za-z0-9_.:-]+)\s*\}", RegexOptions.Compiled);

    [Fact]
    public void Xaml_files_have_no_literal_hex_colors_outside_the_colors_dictionary()
    {
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        List<string> offenders = new();

        foreach (string file in EnumerateXamlFiles(appDir))
        {
            string text = StripComments(File.ReadAllText(file));
            string name = Path.GetFileName(file);

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (name == "Colors.xaml" && lines[i].Contains("<Color ", StringComparison.Ordinal))
                    continue;

                if (HexColorRegex.IsMatch(lines[i]))
                    offenders.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "发现字面十六进制颜色（应改用 Theme/Colors.xaml 中的画刷）：\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void Every_static_resource_key_resolves()
    {
        string? appDir = FindAppProjectDir();
        if (appDir is null)
            return;

        HashSet<string> globalKeys = new(StringComparer.Ordinal);

        foreach (string name in new[] { "Colors.xaml", "Styles.xaml" })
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
                foreach (Match match in StaticResourceRegex.Matches(lines[i]))
                {
                    string key = match.Groups[1].Value;

                    if (!globalKeys.Contains(key) && !localKeys.Contains(key))
                        unresolved.Add($"{Path.GetFileName(file)}:{i + 1}: {key}");
                }
            }
        }

        Assert.True(
            unresolved.Count == 0,
            "发现无法解析的 StaticResource：\n" + string.Join("\n", unresolved));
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
