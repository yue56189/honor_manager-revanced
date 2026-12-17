using System.IO;
using ECController.App.ViewModels;
using ECController.Core.Config;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>
/// 联调级用例：验证「模式」页勾选的「应用后读回校验」能通过共享的 <see cref="AppSettings"/>
/// 被「设置」/「开机应用」页的保存按钮真正落盘，并在重启后读回。
/// </summary>
public sealed class SettingsPersistenceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ECController.App.Tests", Guid.NewGuid().ToString("N"));

    public SettingsPersistenceTests()
    {
        Directory.CreateDirectory(_dir);
    }

    [Fact]
    public void VerifyAfterApply_toggled_on_mode_page_is_persisted_when_settings_are_saved()
    {
        string path = Path.Combine(_dir, "config.json");
        AppSettings settings = new();

        var main = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings);
        var settingsViewModel = new SettingsViewModel(settings, path);

        main.VerifyAfterApply = true;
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
    public void VerifyAfterApply_set_before_creating_view_model_is_visible_on_the_mode_page()
    {
        AppSettings settings = new() { VerifyAfterApply = true };

        var main = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings);

        Assert.True(main.VerifyAfterApply);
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

        main.VerifyAfterApply = true;
        main.VerifyAfterApply = false;
        main.VerifyAfterApply = true;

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

        main.VerifyAfterApply = true;

        Assert.True(main.VerifyAfterApply);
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

        main.VerifyAfterApply = true;

        Assert.True(main.VerifyAfterApply);
        Assert.True(settings.VerifyAfterApply);
        Assert.False(File.Exists(path));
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
