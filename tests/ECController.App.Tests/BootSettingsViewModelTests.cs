using ECController.App.ViewModels;
using ECController.Core.Models;
using ECController.Core.Startup;
using System.IO;

namespace ECController.App.Tests;

public sealed class BootSettingsViewModelTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ECController.App.Tests", Guid.NewGuid().ToString("N"));

    public BootSettingsViewModelTests()
    {
        Directory.CreateDirectory(_dir);
    }

    [Fact]
    public void Save_persists_selections()
    {
        string path = Path.Combine(_dir, "settings.json");
        var settings = new AppSettings
        {
            AutoStart = true,
            ApplyOnBoot = true,
            BootDelaySeconds = 12,
            BootSelections = { new BootSelection { Group = "性能模式", Mode = "Hunter1" } }
        };
        var vm = new BootSettingsViewModel(settings, new FakeStartupManager(), path);

        vm.Save();

        AppSettings loaded = Core.Config.SettingsManager.Load(path);
        Assert.True(loaded.AutoStart);
        Assert.True(loaded.ApplyOnBoot);
        Assert.Equal(12, loaded.BootDelaySeconds);
        Assert.Single(loaded.BootSelections);
        Assert.False(vm.HasError);
        Assert.Contains("配置已保存", vm.StatusText);
        Assert.Contains("开机自启已启用", vm.StatusText);
        Assert.Contains("登录后自动应用：已启用（1 个功能组）", vm.StatusText);
    }

    [Fact]
    public void Save_collects_checked_groups_and_modes_into_boot_selections()
    {
        string path = Path.Combine(_dir, "settings.json");
        EcGroup performance = new() { Name = "性能模式" };
        performance.Modes.Add(new EcMode { Name = "智能模式" });
        performance.Modes.Add(new EcMode { Name = "Hunter5" });
        EcGroup battery = new() { Name = "电池管理" };
        battery.Modes.Add(new EcMode { Name = "90%" });

        var vm = new BootSettingsViewModel(
            new AppSettings { ApplyOnBoot = true },
            new FakeStartupManager(),
            path,
            new[] { performance, battery });

        Assert.Equal(2, vm.GroupOptions.Count);
        Assert.Equal("Hunter5", vm.GroupOptions[0].SelectedMode);

        vm.GroupOptions[0].IsEnabled = true;
        vm.Save();

        AppSettings loaded = Core.Config.SettingsManager.Load(path);
        Assert.Single(loaded.BootSelections);
        Assert.Equal("性能模式", loaded.BootSelections[0].Group);
        Assert.Equal("Hunter5", loaded.BootSelections[0].Mode);
        Assert.Contains("（1 个功能组）", vm.StatusText);

        vm.GroupOptions[0].IsEnabled = false;
        vm.Save();
        Assert.Empty(Core.Config.SettingsManager.Load(path).BootSelections);
    }

    [Fact]
    public void Save_reports_failure_when_startup_registration_fails()
    {
        string path = Path.Combine(_dir, "settings.json");
        var vm = new BootSettingsViewModel(
            new AppSettings { AutoStart = true },
            new FakeStartupManager { Result = false },
            path);

        vm.Save();

        Assert.True(vm.HasError);
        Assert.Contains("配置已保存", vm.StatusText);
        Assert.Contains("开机自启设置失败", vm.StatusText);
    }

    [Fact]
    public void Save_applies_startup_registration_according_to_auto_start()
    {
        string path = Path.Combine(_dir, "settings.json");
        var startup = new FakeStartupManager();
        var vm = new BootSettingsViewModel(new AppSettings { AutoStart = true }, startup, path);

        vm.Save();
        Assert.True(startup.LastAppliedEnable);
        Assert.Contains("开机自启已启用", vm.StatusText);

        vm.AutoStart = false;
        vm.Save();
        Assert.False(startup.LastAppliedEnable);
        Assert.Contains("开机自启已关闭", vm.StatusText);
    }

    [Fact]
    public void Save_does_not_add_selections_when_apply_on_boot_is_off()
    {
        string path = Path.Combine(_dir, "settings.json");
        var settings = new AppSettings { ApplyOnBoot = false };
        var vm = new BootSettingsViewModel(settings, new FakeStartupManager(), path);

        vm.Save();

        AppSettings loaded = Core.Config.SettingsManager.Load(path);
        Assert.False(loaded.ApplyOnBoot);
        Assert.Empty(loaded.BootSelections);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, true);
        }
        catch
        {
            // best effort
        }
    }

    private sealed class FakeStartupManager : IStartupManager
    {
        public bool Result { get; set; } = true;
        public bool? LastAppliedEnable { get; private set; }

        public bool IsEnabled() => Result;

        public bool Apply(bool enable)
        {
            LastAppliedEnable = enable;
            return Result;
        }

        public string GetCommand() => "\"C:\\app.exe\" --apply-only";
    }
}
