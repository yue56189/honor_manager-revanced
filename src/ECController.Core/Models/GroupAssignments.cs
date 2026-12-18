namespace ECController.Core.Models;

/// <summary>
/// 把 <c>ec ADDRESS.txt</c> 解析出来的功能组归到「性能控制」与「电量控制」两页。
/// </summary>
/// <remarks>
/// 归类规则（纯函数，不读写任何文件，便于单测）：
/// <list type="number">
/// <item>性能页 ← 名称包含「性能」的功能组；找不到时退回 <c>Groups[0]</c>。</item>
/// <item>电量页 ← 名称包含「电池」「电量」「充电」之一的功能组；找不到时退回「未被性能页占用的第一个组」。</item>
/// <item>没有可用的组（无组 / 只有一个组且已归另一页）时，对应页为 <c>null</c>（界面显示空态文案）。</item>
/// </list>
/// 组名为 null / 空 / 空白时视为「不含任何关键字」，但该组仍可作为兜底候选，不会抛异常。
/// </remarks>
public static class GroupAssignments
{
    private static readonly string[] PerformanceKeywords = { "性能" };

    private static readonly string[] BatteryKeywords = { "电池", "电量", "充电" };

    /// <summary>
    /// 把功能组拆成两页：性能控制页与电量控制页各自持有的功能组。
    /// </summary>
    /// <param name="groups">解析出的功能组（顺序即配置文件里的顺序）。为 null 或空时两页都为 null。</param>
    /// <returns>两页各自的功能组；没有可归的组时对应项为 null。</returns>
    public static (EcGroup? Performance, EcGroup? Battery) Split(IReadOnlyList<EcGroup>? groups)
    {
        if (groups is null || groups.Count == 0)
            return (null, null);

        // 1) 先按关键字认领：同一组不会被两页同时认领。
        EcGroup? performance = FirstMatching(groups, PerformanceKeywords, excluded: null);
        EcGroup? battery = FirstMatching(groups, BatteryKeywords, excluded: performance);

        // 2) 没命中关键字的组按「先配置先得」兜底：先归性能页，再把剩下的第一个归电量页。
        performance ??= FirstNotTaken(groups, battery);
        battery ??= FirstNotTaken(groups, performance);

        return (performance, battery);
    }

    /// <summary>按关键字找第一个命中且未被另一页占用的组。名称为空/空白视为不命中。</summary>
    private static EcGroup? FirstMatching(IReadOnlyList<EcGroup> groups, string[] keywords, EcGroup? excluded)
    {
        foreach (EcGroup group in groups)
        {
            if (ReferenceEquals(group, excluded))
                continue;

            if (ContainsKeyword(group, keywords))
                return group;
        }

        return null;
    }

    /// <summary>找第一个没被另一页占用的组（兜底用）。</summary>
    private static EcGroup? FirstNotTaken(IReadOnlyList<EcGroup> groups, EcGroup? taken)
    {
        foreach (EcGroup group in groups)
        {
            if (!ReferenceEquals(group, taken))
                return group;
        }

        return null;
    }

    private static bool ContainsKeyword(EcGroup group, string[] keywords)
    {
        string? name = group.Name;

        if (string.IsNullOrEmpty(name))
            return false;

        foreach (string keyword in keywords)
        {
            if (name.Contains(keyword, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
