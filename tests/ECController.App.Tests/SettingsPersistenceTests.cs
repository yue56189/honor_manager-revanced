using System.IO;
using ECController.App.ViewModels;
using ECController.Core.Config;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>
/// 联调级用例：
/// 1) 「性能控制」/「电量控制」页勾选的「应用后读回校验」能通过共享的 <see cref="AppSettings"/>
///    被「设置」页的保存按钮真正落盘，并在重启后读回；
/// 2) 设置页的主题下拉一改就立即生效（回调 <see cref="ThemeManager.Apply"/>）并立即落盘。
/// </summary>
public sealed class SettingsPersistenceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ECController.App.Tests", Guid.NewGuid().ToString("N"));

    public SettingsPersistenceTests()
    {
        Directory.CreateDirectory(_dir);
    }

    [Fact]
    public void VerifyAfterApply_toggled_on_a_control_page_is_persisted_when_settings_are_saved()
    {
        string path = Path.Combine(_dir, "config.json");
        AppSettings settings = new();

        var main = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings);
        var settingsViewModel = new SettingsViewModel(settings, path);

        main.Options.VerifyAfterApply = true;
        settingsViewModel.Save();

        Assert.True(File.Exists(path));
        Assert.True(SettingsManager.Load(path).VerifyAfterApply);
    }

    [Fact]
    public void VerifyAfterApply_left_untouched_stays_false_after_save()
    {
        string path = Path.Combine(_dir, "config.json");
        AppSettings settings = new();

        _ = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings);
        var settingsViewModel = new SettingsViewModel(settings, path);

        settingsViewModel.Save();

        Assert.False(SettingsManager.Load(path).VerifyAfterApply);
    }

    [Fact]
    public void VerifyAfterApply_set_before_creating_view_model_is_visible_on_the_control_pages()
    {
        AppSettings settings = new() { VerifyAfterApply = true };

        var main = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings);

        Assert.True(main.Options.VerifyAfterApply);
        Assert.True(main.Performance.Options.VerifyAfterApply);
        Assert.True(main.Battery.Options.VerifyAfterApply);
    }

    [Fact]
    public void Repeated_toggles_land_on_the_last_value()
    {
        string path = Path.Combine(_dir, "config.json");
        AppSettings settings = new();
        var main = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings,
            path);

        main.Options.VerifyAfterApply = true;
        main.Options.VerifyAfterApply = false;
        main.Options.VerifyAfterApply = true;

        Assert.True(SettingsManager.Load(path).VerifyAfterApply);
        Assert.True(settings.VerifyAfterApply);
    }

    [Fact]
    public void VerifyAfterApply_with_whitespace_path_only_changes_memory()
    {
        AppSettings settings = new();
        var main = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings,
            "   ");

        main.Options.VerifyAfterApply = true;

        Assert.True(main.Options.VerifyAfterApply);
        Assert.True(settings.VerifyAfterApply);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void VerifyAfterApply_does_not_throw_when_settings_cannot_be_written()
    {
        // 指向不存在的目录：SettingsManager.Save 会失败并返回 false，但不应把异常抛到 UI 线程。
        string path = Path.Combine(_dir, "not-a-real-dir", "config.json");
        AppSettings settings = new();
        var main = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings,
            path);

        main.Options.VerifyAfterApply = true;

        Assert.True(main.Options.VerifyAfterApply);
        Assert.True(settings.VerifyAfterApply);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Theme_change_is_applied_and_persisted_immediately()
    {
        string path = Path.Combine(_dir, "config.json");
        AppSettings settings = new();
        List<ThemePreference> applied = new();
        var settingsViewModel = new SettingsViewModel(settings, path, applied.Add);

        settingsViewModel.Theme = ThemePreference.Dark;

        Assert.Equal(new[] { ThemePreference.Dark }, applied);
        Assert.Equal(ThemePreference.Dark, settings.Theme);
        Assert.True(File.Exists(path));
        Assert.Equal(ThemePreference.Dark, SettingsManager.Load(path).Theme);

        settingsViewModel.Theme = ThemePreference.Light;

        Assert.Equal(new[] { ThemePreference.Dark, ThemePreference.Light }, applied);
        Assert.Equal(ThemePreference.Light, SettingsManager.Load(path).Theme);
    }

    [Fact]
    public void Theme_change_raises_property_changed_and_ignores_the_same_value()
    {
        AppSettings settings = new();
        List<ThemePreference> applied = new();
        var settingsViewModel = new SettingsViewModel(settings, Path.Combine(_dir, "config.json"), applied.Add);
        List<string?> changed = new();
        settingsViewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        settingsViewModel.Theme = ThemePreference.System;

        Assert.Empty(changed);
        Assert.Empty(applied);

        settingsViewModel.Theme = ThemePreference.Dark;

        Assert.Contains(nameof(SettingsViewModel.Theme), changed);
        Assert.Single(applied);
    }

    [Fact]
    public void Theme_change_without_a_settings_path_only_changes_memory()
    {
        AppSettings settings = new();
        List<ThemePreference> applied = new();
        var settingsViewModel = new SettingsViewModel(settings, "   ", applied.Add);

        settingsViewModel.Theme = ThemePreference.Dark;

        Assert.Equal(new[] { ThemePreference.Dark }, applied);
        Assert.Equal(ThemePreference.Dark, settings.Theme);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Theme_change_survives_without_a_callback()
    {
        // onThemeChanged 为 null 时只改设置，不应抛异常（单测与独立使用场景）。
        AppSettings settings = new();
        var settingsViewModel = new SettingsViewModel(settings, Path.Combine(_dir, "config.json"));

        settingsViewModel.Theme = ThemePreference.Dark;

        Assert.Equal(ThemePreference.Dark, settings.Theme);
        Assert.Equal(ThemePreference.Dark, SettingsManager.Load(Path.Combine(_dir, "config.json")).Theme);
    }

    [Fact]
    public void Theme_options_offer_system_light_and_dark_in_that_order()
    {
        var settingsViewModel = new SettingsViewModel(new AppSettings(), Path.Combine(_dir, "config.json"));

        Assert.Equal(
            new[] { ThemePreference.System, ThemePreference.Light, ThemePreference.Dark },
            settingsViewModel.ThemeOptions.Select(option => option.Value).ToArray());
        Assert.Equal("跟随系统", settingsViewModel.ThemeOptions[0].Display);
        Assert.Equal("浅色", settingsViewModel.ThemeOptions[1].Display);
        Assert.Equal("深色", settingsViewModel.ThemeOptions[2].Display);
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

    private sealed class FakeEcAccess : IEcAccess
    {
        public bool IsReady => true;

        public void Initialize()
        {
        }

        public byte Read(byte address, int waitMs) => 0x00;

        public void Write(byte address, byte value, int waitMs)
        {
        }

        public void Dispose()
        {
        }
    }
}
