using ECController.Core.Startup;

namespace ECController.Core.Tests;

/// <summary>
/// 开机自启主路径（计划任务）失败时要回退注册表，且启用结果必须如实反映回退是否成功。
/// </summary>
public sealed class StartupManagerTests
{
    [Fact]
    public void Enable_falls_back_to_registry_when_primary_fails_and_reports_success()
    {
        FakeStartupManager primary = new() { Result = false };
        FakeStartupManager fallback = new() { Result = true };
        StartupManager manager = new(primary, fallback);

        Assert.True(manager.Apply(true));
        Assert.True(primary.LastEnable);
        Assert.True(fallback.LastEnable);
    }

    [Fact]
    public void Enable_reports_failure_when_both_paths_fail()
    {
        StartupManager manager = new(
            new FakeStartupManager { Result = false },
            new FakeStartupManager { Result = false });

        Assert.False(manager.Apply(true));
    }

    [Fact]
    public void Disable_clears_both_paths_even_when_primary_fails()
    {
        FakeStartupManager primary = new() { Result = false };
        FakeStartupManager fallback = new() { Result = true };
        StartupManager manager = new(primary, fallback);

        Assert.True(manager.Apply(false));
        Assert.False(primary.LastEnable);
        Assert.False(fallback.LastEnable);
    }

    private sealed class FakeStartupManager : IStartupManager
    {
        public bool Result { get; set; }
        public bool? LastEnable { get; private set; }

        public bool IsEnabled() => Result;

        public bool Apply(bool enable)
        {
            LastEnable = enable;
            return Result;
        }

        public string GetCommand() => string.Empty;
    }
}
