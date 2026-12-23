using ECController.App.ViewModels;
using ECController.Core.Models;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>
/// 单页视图模型（<see cref="ModeGroupViewModel"/>）自身的守护：
/// 空态、默认选中、命令可用性、应用/读取流程。
/// </summary>
public class ModeGroupViewModelTests
{
    private const string Title = "性能控制";
    private const string EmptyHint = "未在 ec ADDRESS.txt 中找到性能功能组。可参考 Data\\ec ADDRESS.txt";

    [Fact]
    public void Null_group_shows_empty_state()
    {
        var vm = new ModeGroupViewModel(Title, EmptyHint, null, new EcService(new FakeEcAccess(), 0), new ApplyOptions());

        Assert.Equal(Title, vm.Title);
        Assert.Equal(EmptyHint, vm.EmptyHint);
        Assert.Null(vm.Group);
        Assert.False(vm.HasGroup);
        Assert.True(vm.IsEmpty);
        Assert.Equal(string.Empty, vm.GroupName);
        Assert.Empty(vm.Modes);
        Assert.Null(vm.SelectedMode);
        Assert.Equal("就绪", vm.StatusText);
        Assert.False(vm.ApplyCommand.CanExecute(null));
        Assert.False(vm.ReadCurrentCommand.CanExecute(null));
    }

    [Fact]
    public void Group_without_modes_has_a_group_but_nothing_to_apply()
    {
        EcGroup group = new() { Name = "电池管理" };
        var vm = Create(group, new FakeEcAccess());

        Assert.True(vm.HasGroup);
        Assert.False(vm.IsEmpty);
        Assert.Equal("电池管理", vm.GroupName);
        Assert.Empty(vm.Modes);
        Assert.Null(vm.SelectedMode);
        Assert.False(vm.ApplyCommand.CanExecute(null));
    }

    [Fact]
    public void Selected_mode_defaults_to_the_first_mode_and_commands_become_available()
    {
        EcMode first = Mode("智能模式", (0x78, 0x00));
        EcMode second = Mode("性能模式", (0x78, 0x03));
        var vm = Create(Group("性能模式", first, second), new FakeEcAccess());

        Assert.Equal(2, vm.Modes.Count);
        Assert.Same(first, vm.SelectedMode);
        Assert.True(vm.ApplyCommand.CanExecute(null));
        Assert.True(vm.ReadCurrentCommand.CanExecute(null));

        vm.SelectedMode = second;
        Assert.Same(second, vm.SelectedMode);
    }

    [Fact]
    public void Default_selection_prefers_Hunter5_over_the_first_mode()
    {
        EcMode first = Mode("智能模式", (0x78, 0x00));
        EcMode hunter5 = Mode("Hunter5", (0x78, 0xAA));
        var vm = Create(Group("性能模式", first, hunter5), new FakeEcAccess());

        Assert.Same(hunter5, vm.SelectedMode);
        Assert.Equal("Hunter5", vm.SelectedMode?.Name);
    }

    [Fact]
    public async Task Apply_without_a_selected_mode_reports_failure()
    {
        var vm = new ModeGroupViewModel(Title, EmptyHint, null, new EcService(new FakeEcAccess(), 0), new ApplyOptions());

        await vm.ApplyAsync();

        Assert.Contains("失败", vm.StatusText);
        Assert.Contains("未选择模式", vm.StatusText);
    }

    [Fact]
    public async Task Apply_does_not_read_back_when_verify_is_off()
    {
        int readCount = 0;
        var access = new FakeEcAccess
        {
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return 0x00;
            }
        };
        var vm = Create(Group("性能模式", Mode("智能模式", (0x78, 0x00))), access);

        await vm.ApplyAsync();

        Assert.Equal(0, readCount);
        Assert.Contains("成功", vm.StatusText);
        Assert.Contains("未校验", vm.StatusText);
        Assert.Single(vm.Results);
    }

    [Fact]
    public async Task Apply_reads_back_when_verify_is_on()
    {
        int readCount = 0;
        var access = new FakeEcAccess
        {
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return 0x00;
            }
        };
        var options = new ApplyOptions { VerifyAfterApply = true };
        var vm = Create(Group("性能模式", Mode("智能模式", (0x78, 0x00))), access, options);

        await vm.ApplyAsync();

        Assert.Equal(2, readCount);
        Assert.Contains("成功", vm.StatusText);
        Assert.Contains("校验通过", vm.StatusText);
        Assert.Single(vm.Results);
        Assert.True(vm.Results[0].Matches);
    }

    [Fact]
    public async Task Apply_reports_failure_when_writing_throws()
    {
        var access = new FakeEcAccess
        {
            OnWrite = (_, _, _) => throw new InvalidOperationException("write failed")
        };
        var vm = Create(Group("性能模式", Mode("智能模式", (0x78, 0x00))), access);

        await vm.ApplyAsync();

        Assert.StartsWith("失败：", vm.StatusText);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Read_fills_results_for_every_item_of_the_selected_mode()
    {
        var vm = Create(Group("性能模式", Mode("智能模式", (0x78, 0x00), (0x79, 0xA0))), new FakeEcAccess());

        await vm.ReadAsync();

        Assert.Equal(2, vm.Results.Count);
        Assert.Equal(0x78, vm.Results[0].Address);
        Assert.Equal(0x79, vm.Results[1].Address);
        Assert.Equal("读取完成。", vm.StatusText);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Read_replaces_previous_results()
    {
        var vm = Create(Group("性能模式", Mode("智能模式", (0x78, 0x00))), new FakeEcAccess());

        await vm.ReadAsync();
        await vm.ReadAsync();

        Assert.Single(vm.Results);
    }

    [Fact]
    public async Task IsBusy_blocks_the_commands_while_running()
    {
        var gate = new ManualResetEventSlim(false);
        var access = new FakeEcAccess
        {
            OnWrite = (_, _, _) => gate.Wait(TimeSpan.FromSeconds(5))
        };
        var vm = Create(Group("性能模式", Mode("智能模式", (0x78, 0x00))), access);

        Task apply = vm.ApplyAsync();

        // 写入被 gate 卡住：此时两个命令都不可用。
        Assert.True(vm.IsBusy);
        Assert.False(vm.ApplyCommand.CanExecute(null));
        Assert.False(vm.ReadCurrentCommand.CanExecute(null));

        gate.Set();
        await apply;

        Assert.False(vm.IsBusy);
        Assert.True(vm.ApplyCommand.CanExecute(null));
    }

    private static ModeGroupViewModel Create(EcGroup group, FakeEcAccess access, ApplyOptions? options = null)
    {
        return new ModeGroupViewModel(
            Title,
            EmptyHint,
            group,
            new EcService(access, 0),
            options ?? new ApplyOptions());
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
