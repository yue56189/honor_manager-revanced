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
    }

    [Fact]
    public void Save_applies_startup_registration_according_to_auto_start()
    {
        string path = Path.Combine(_dir, "settings.json");
        var startup = new FakeStartupManager();
        var vm = new BootSettingsViewModel(new AppSettings { AutoStart = true }, startup, path);

        vm.Save();
        Assert.True(startup.LastAppliedEnable);

        vm.AutoStart = false;
        vm.Save();
        Assert.False(startup.LastAppliedEnable);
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
        public bool? LastAppliedEnable { get; private set; }

        public bool IsEnabled() => true;

        public bool Apply(bool enable)
        {
            LastAppliedEnable = enable;
            return true;
        }

        public string GetCommand() => "\"C:\\app.exe\" --apply-only";
    }
}
