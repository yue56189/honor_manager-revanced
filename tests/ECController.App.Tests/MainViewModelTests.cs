using System.IO;
using ECController.App.ViewModels;
using ECController.Core.Config;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>
/// 窗口级视图模型：两页的功能组归属、共享的「应用后读回校验」开关、以及页内的应用/读取流程。
/// </summary>
public class MainViewModelTests
{
    [Fact]
    public void VerifyAfterApply_defaults_to_false_and_is_shared_by_both_pages()
    {
        var vm = Create(new ParseResult());

        Assert.False(vm.Options.VerifyAfterApply);
        Assert.False(vm.Performance.Options.VerifyAfterApply);
        Assert.False(vm.Battery.Options.VerifyAfterApply);
        Assert.False(new AppSettings().VerifyAfterApply);
        Assert.Same(vm.Options, vm.Performance.Options);
        Assert.Same(vm.Options, vm.Battery.Options);
    }

    [Fact]
    public void Performance_and_battery_pages_get_their_own_groups()
    {
        EcGroup performance = Group("性能模式", Mode("智能模式", (0x78, 0x00)));
        EcGroup battery = Group("电池管理", Mode("100%", (0xE4, 0x5F)));
        ParseResult parse = new();
        parse.Groups.Add(performance);
        parse.Groups.Add(battery);

        var vm = Create(parse);

        Assert.Equal("性能控制", vm.Performance.Title);
        Assert.Equal("电量控制", vm.Battery.Title);
        Assert.Equal("性能模式", vm.Performance.GroupName);
        Assert.Equal("电池管理", vm.Battery.GroupName);
        Assert.Same(performance, vm.Performance.Group);
        Assert.Same(battery, vm.Battery.Group);
        Assert.True(vm.Performance.HasGroup);
        Assert.True(vm.Battery.HasGroup);
    }

    [Fact]
    public void Empty_parse_result_puts_both_pages_in_empty_state()
    {
        var vm = Create(new ParseResult());

        Assert.False(vm.Performance.HasGroup);
        Assert.False(vm.Battery.HasGroup);
        Assert.True(vm.Performance.IsEmpty);
        Assert.True(vm.Battery.IsEmpty);
        Assert.False(string.IsNullOrWhiteSpace(vm.Performance.EmptyHint));
        Assert.False(string.IsNullOrWhiteSpace(vm.Battery.EmptyHint));
        Assert.Empty(vm.Performance.Modes);
        Assert.Null(vm.Performance.SelectedMode);
        Assert.False(vm.Performance.ApplyCommand.CanExecute(null));
        Assert.False(vm.Performance.ReadCurrentCommand.CanExecute(null));
    }

    [Fact]
    public async Task Apply_sets_status_on_success()
    {
        EcMode mode = Mode("Hunter1", (0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var vm = Create(Parse(group));

        Assert.Equal(mode, vm.Performance.SelectedMode);

        await vm.Performance.ApplyAsync();

        Assert.Contains("成功", vm.Performance.StatusText);
        Assert.Contains("未校验", vm.Performance.StatusText);
    }

    [Fact]
    public async Task Apply_sets_status_on_failure()
    {
        EcMode mode = Mode("Hunter1", (0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var access = new FakeEcAccess
        {
            OnWrite = (_, _, _) => throw new InvalidOperationException("write failed")
        };
        var vm = Create(Parse(group), access);

        await vm.Performance.ApplyAsync();

        Assert.Contains("失败", vm.Performance.StatusText);
    }

    [Fact]
    public async Task Apply_does_not_read_back_when_verify_is_off()
    {
        int readCount = 0;
        EcMode mode = Mode("Hunter1", (0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var access = new FakeEcAccess
        {
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return 0x00;
            }
        };
        var vm = Create(Parse(group), access, new AppSettings());

        Assert.False(vm.Options.VerifyAfterApply);

        await vm.Performance.ApplyAsync();

        Assert.Equal(0, readCount);
        Assert.Contains("成功", vm.Performance.StatusText);
        Assert.Contains("未校验", vm.Performance.StatusText);
    }

    [Fact]
    public async Task Apply_reads_back_when_verify_is_on()
    {
        int readCount = 0;
        EcMode mode = Mode("Hunter1", (0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var access = new FakeEcAccess
        {
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return 0x00;
            }
        };
        var vm = Create(Parse(group), access, new AppSettings { VerifyAfterApply = true });

        Assert.True(vm.Options.VerifyAfterApply);

        await vm.Performance.ApplyAsync();

        Assert.Equal(2, readCount);
        Assert.Contains("成功", vm.Performance.StatusText);
        Assert.Contains("校验通过", vm.Performance.StatusText);
    }

    [Fact]
    public async Task Apply_shows_the_applied_items_in_the_results_grid()
    {
        EcMode mode = Mode("Hunter1", (0x78, 0x00), (0x79, 0xA0));
        EcGroup group = Group("性能模式", mode);
        var vm = Create(Parse(group), new FakeEcAccess
        {
            Reader = (_, _) => 0x00
        });

        Assert.Empty(vm.Performance.Results);

        await vm.Performance.ApplyAsync();

        Assert.Equal(2, vm.Performance.Results.Count);
        Assert.Equal(0x78, vm.Performance.Results[0].Address);
        Assert.Equal(0x79, vm.Performance.Results[1].Address);
    }

    [Fact]
    public void VerifyAfterApply_raises_property_changed_and_updates_shared_settings()
    {
        var settings = new AppSettings();
        var vm = Create(new ParseResult(), settings: settings);

        List<string?> changed = new();
        vm.Options.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.Options.VerifyAfterApply = true;

        Assert.Contains(nameof(ApplyOptions.VerifyAfterApply), changed);
        Assert.True(vm.Options.VerifyAfterApply);
        Assert.True(vm.Performance.Options.VerifyAfterApply);
        Assert.True(vm.Battery.Options.VerifyAfterApply);
        Assert.True(settings.VerifyAfterApply);

        changed.Clear();
        vm.Options.VerifyAfterApply = true;
        Assert.Empty(changed);
    }

    [Fact]
    public void VerifyAfterApply_is_persisted_immediately_when_settings_path_is_provided()
    {
        // 勾选框在「性能控制」/「电量控制」页，用户不必再去设置页点保存：勾选即落盘。
        string dir = Path.Combine(Path.GetTempPath(), "ECController.App.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "config.json");

        try
        {
            var vm = Create(new ParseResult(), settings: new AppSettings(), settingsPath: path);

            vm.Options.VerifyAfterApply = true;

            Assert.True(File.Exists(path));
            Assert.True(SettingsManager.Load(path).VerifyAfterApply);

            // 取消勾选同样立即落盘。
            vm.Options.VerifyAfterApply = false;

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
        var vm = Create(new ParseResult(), settings: settings);

        vm.Options.VerifyAfterApply = true;

        Assert.True(vm.Options.VerifyAfterApply);
        Assert.True(settings.VerifyAfterApply);
    }

    [Fact]
    public async Task Read_populates_results()
    {
        EcMode mode = Mode("Hunter1", (0x78, 0x00));
        EcGroup group = Group("性能模式", mode);
        var vm = Create(Parse(group));

        Assert.Equal(mode, vm.Performance.SelectedMode);

        await vm.Performance.ReadAsync();

        Assert.NotEmpty(vm.Performance.Results);
        Assert.Contains("完成", vm.Performance.StatusText);
    }

    [Fact]
    public async Task Battery_page_operates_on_its_own_group()
    {
        EcMode performanceMode = Mode("智能模式", (0x78, 0x03));
        EcMode batteryMode = Mode("100%", (0xE4, 0x5F));
        ParseResult parse = Parse(Group("性能模式", performanceMode), Group("电池管理", batteryMode));
        var vm = Create(parse);

        await vm.Battery.ApplyAsync();

        Assert.Contains("成功", vm.Battery.StatusText);
        Assert.Contains("100%", vm.Battery.StatusText);

        // 两页状态互不串台。
        Assert.Equal("就绪", vm.Performance.StatusText);
        Assert.Empty(vm.Performance.Results);
    }

    private static MainViewModel Create(
        ParseResult parse,
        IEcAccess? access = null,
        AppSettings? settings = null,
        string? settingsPath = null)
    {
        return new MainViewModel(
            new EcService(access ?? new FakeEcAccess(), 0),
            new NullRemoteTransport(),
            parse,
            settings,
            settingsPath);
    }

    private static ParseResult Parse(params EcGroup[] groups)
    {
        ParseResult parse = new();

        foreach (EcGroup group in groups)
            parse.Groups.Add(group);

        return parse;
    }

    private static EcMode Mode(string name, params (byte Address, byte Value)[] items)
    {
        EcMode mode = new() { Name = name };

        foreach ((byte address, byte value) in items)
            mode.Items.Add(new EcItem { Address = address, Value = value });

        return mode;
    }

    private static EcGroup Group(string name, params EcMode[] modes)
    {
        EcGroup group = new() { Name = name };

        foreach (EcMode mode in modes)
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
