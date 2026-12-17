using System.IO;
using ECController.App.ViewModels;
using ECController.Core.Config;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.Tests;

public class MainViewModelTests
{
    [Fact]
    public void VerifyAfterApply_defaults_to_false()
    {
        var vm = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            new AppSettings());

        Assert.False(vm.VerifyAfterApply);
        Assert.False(new AppSettings().VerifyAfterApply);
    }

    [Fact]
    public async Task ApplySelectedMode_sets_status_on_success()
    {
        EcMode mode = Mode((0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var access = new FakeEcAccess();
        var vm = new MainViewModel(
            new EcService(access, 0),
            new NullRemoteTransport(),
            new ParseResult { Groups = { group } });

        vm.SelectedGroup = group;
        vm.SelectedMode = mode;

        await vm.ApplySelectedModeAsync();

        Assert.Contains("成功", vm.StatusText);
        Assert.Contains("未校验", vm.StatusText);
    }

    [Fact]
    public async Task ApplySelectedMode_sets_status_on_failure()
    {
        EcMode mode = Mode((0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var access = new FakeEcAccess
        {
            OnWrite = (_, _, _) => throw new InvalidOperationException("write failed")
        };
        var vm = new MainViewModel(
            new EcService(access, 0),
            new NullRemoteTransport(),
            new ParseResult { Groups = { group } });

        vm.SelectedGroup = group;
        vm.SelectedMode = mode;

        await vm.ApplySelectedModeAsync();

        Assert.Contains("失败", vm.StatusText);
    }

    [Fact]
    public async Task ApplySelectedMode_does_not_read_back_when_verify_is_off()
    {
        int readCount = 0;
        EcMode mode = Mode((0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var access = new FakeEcAccess
        {
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return 0x00;
            }
        };
        var vm = new MainViewModel(
            new EcService(access, 0),
            new NullRemoteTransport(),
            new ParseResult { Groups = { group } },
            new AppSettings());

        vm.SelectedGroup = group;
        vm.SelectedMode = mode;
        Assert.False(vm.VerifyAfterApply);

        await vm.ApplySelectedModeAsync();

        Assert.Equal(0, readCount);
        Assert.Contains("成功", vm.StatusText);
        Assert.Contains("未校验", vm.StatusText);
    }

    [Fact]
    public async Task ApplySelectedMode_reads_back_when_verify_is_on()
    {
        int readCount = 0;
        EcMode mode = Mode((0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var access = new FakeEcAccess
        {
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return 0x00;
            }
        };
        var vm = new MainViewModel(
            new EcService(access, 0),
            new NullRemoteTransport(),
            new ParseResult { Groups = { group } },
            new AppSettings { VerifyAfterApply = true });

        vm.SelectedGroup = group;
        vm.SelectedMode = mode;
        Assert.True(vm.VerifyAfterApply);

        await vm.ApplySelectedModeAsync();

        Assert.Equal(2, readCount);
        Assert.Contains("成功", vm.StatusText);
        Assert.Contains("校验通过", vm.StatusText);
    }

    [Fact]
    public void VerifyAfterApply_raises_property_changed_and_updates_shared_settings()
    {
        var settings = new AppSettings();
        var vm = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings);

        List<string?> changed = new();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.VerifyAfterApply = true;

        Assert.Contains(nameof(MainViewModel.VerifyAfterApply), changed);
        Assert.True(vm.VerifyAfterApply);
        Assert.True(settings.VerifyAfterApply);

        changed.Clear();
        vm.VerifyAfterApply = true;
        Assert.Empty(changed);
    }

    [Fact]
    public void VerifyAfterApply_is_persisted_immediately_when_settings_path_is_provided()
    {
        // 勾选框在「模式」页，用户不必再去设置页点保存：勾选即落盘。
        string dir = Path.Combine(Path.GetTempPath(), "ECController.App.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "config.json");

        try
        {
            var vm = new MainViewModel(
                new EcService(new FakeEcAccess(), 0),
                new NullRemoteTransport(),
                new ParseResult(),
                new AppSettings(),
                path);

            vm.VerifyAfterApply = true;

            Assert.True(File.Exists(path));
            Assert.True(SettingsManager.Load(path).VerifyAfterApply);

            // 取消勾选同样立即落盘。
            vm.VerifyAfterApply = false;

            Assert.False(SettingsManager.Load(path).VerifyAfterApply);
        }
        finally
        {
            try
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            }
            catch
            {
                // best effort
            }
        }
    }

    [Fact]
    public void VerifyAfterApply_without_settings_path_only_changes_memory()
    {
        var settings = new AppSettings();
        var vm = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult(),
            settings);

        vm.VerifyAfterApply = true;

        Assert.True(vm.VerifyAfterApply);
        Assert.True(settings.VerifyAfterApply);
    }

    [Fact]
    public async Task ReadCurrent_populates_results()
    {
        EcMode mode = Mode((0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var vm = new MainViewModel(
            new EcService(new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            new ParseResult { Groups = { group } });

        vm.SelectedGroup = group;
        vm.SelectedMode = mode;

        await vm.ReadCurrentAsync();

        Assert.NotEmpty(vm.CurrentResults);
    }

    private static EcMode Mode(params (byte Address, byte Value)[] items)
    {
        EcMode mode = new() { Name = "Hunter1" };

        foreach ((byte address, byte value) in items)
            mode.Items.Add(new EcItem { Address = address, Value = value });

        return mode;
    }

    private static EcGroup Group(string name, EcMode mode)
    {
        EcGroup group = new() { Name = name };
        group.Modes.Add(mode);
        return group;
    }

    private sealed class FakeEcAccess : IEcAccess
    {
        public Dictionary<byte, byte> Written { get; } = new();

        public Func<byte, int, byte>? Reader { get; init; }

        public Action<byte, byte, int>? OnWrite { get; init; }

        public bool IsReady => true;

        public void Initialize()
        {
        }

        public byte Read(byte address, int waitMs)
        {
            return Reader is null ? Written.GetValueOrDefault(address) : Reader(address, waitMs);
        }

        public void Write(byte address, byte value, int waitMs)
        {
            OnWrite?.Invoke(address, value, waitMs);
            Written[address] = value;
        }

        public void Dispose()
        {
        }
    }
}
