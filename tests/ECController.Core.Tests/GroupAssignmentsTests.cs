using ECController.Core.Models;

namespace ECController.Core.Tests;

/// <summary>
/// 「性能控制」/「电量控制」两页的功能组归属规则守护。
/// </summary>
public class GroupAssignmentsTests
{
    [Fact]
    public void Both_groups_are_assigned_by_keyword()
    {
        EcGroup performance = Group("性能模式");
        EcGroup battery = Group("电池管理");

        (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { performance, battery });

        Assert.Same(performance, performancePage);
        Assert.Same(battery, batteryPage);
    }

    [Fact]
    public void Only_performance_group_leaves_the_battery_page_empty()
    {
        EcGroup performance = Group("性能模式");

        (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { performance });

        Assert.Same(performance, performancePage);
        Assert.Null(batteryPage);
    }

    [Fact]
    public void Only_battery_group_leaves_the_performance_page_empty()
    {
        EcGroup battery = Group("电池管理");

        (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { battery });

        Assert.Null(performancePage);
        Assert.Same(battery, batteryPage);
    }

    [Fact]
    public void Reversed_group_order_is_still_classified_by_name()
    {
        EcGroup battery = Group("电池管理");
        EcGroup performance = Group("性能模式");

        (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { battery, performance });

        Assert.Same(performance, performancePage);
        Assert.Same(battery, batteryPage);
    }

    [Fact]
    public void Groups_without_keywords_fall_back_to_configuration_order()
    {
        EcGroup first = Group("自定义一");
        EcGroup second = Group("自定义二");
        EcGroup third = Group("自定义三");

        (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { first, second, third });

        Assert.Same(first, performancePage);
        Assert.Same(second, batteryPage);
    }

    [Fact]
    public void Keyword_match_wins_over_the_fallback_and_the_other_page_takes_the_first_leftover()
    {
        EcGroup other = Group("其他");
        EcGroup performance = Group("性能模式");

        (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { other, performance });

        Assert.Same(performance, performancePage);
        Assert.Same(other, batteryPage);
    }

    [Fact]
    public void Battery_keywords_include_battery_power_and_charge()
    {
        foreach (string name in new[] { "电池管理", "电量控制", "充电设置" })
        {
            EcGroup battery = Group(name);

            (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { battery });

            Assert.Null(performancePage);
            Assert.Same(battery, batteryPage);
        }
    }

    [Fact]
    public void No_groups_yields_empty_pages()
    {
        (EcGroup? performance, EcGroup? battery) = GroupAssignments.Split(Array.Empty<EcGroup>());

        Assert.Null(performance);
        Assert.Null(battery);

        (performance, battery) = GroupAssignments.Split(null);

        Assert.Null(performance);
        Assert.Null(battery);
    }

    [Fact]
    public void Whitespace_or_empty_group_names_do_not_throw_and_fall_back_by_order()
    {
        EcGroup blank = Group("   ");
        EcGroup empty = Group(string.Empty);
        EcGroup performance = Group("性能模式");

        (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { blank, empty, performance });

        Assert.Same(performance, performancePage);
        Assert.Same(blank, batteryPage);
    }

    [Fact]
    public void A_group_matching_both_keywords_is_only_taken_by_the_performance_page()
    {
        EcGroup hybrid = Group("性能与电池");
        EcGroup battery = Group("电池管理");

        (EcGroup? performancePage, EcGroup? batteryPage) = GroupAssignments.Split(new[] { hybrid, battery });

        Assert.Same(hybrid, performancePage);
        Assert.Same(battery, batteryPage);
    }

    private static EcGroup Group(string name)
    {
        return new EcGroup { Name = name };
    }
}
