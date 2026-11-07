using ECController.App.ViewModels;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.Tests;

public class MainViewModelTests
{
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

        public Action<byte, byte, int>? OnWrite { get; init; }

        public bool IsReady => true;

        public void Initialize()
        {
        }

        public byte Read(byte address, int waitMs)
        {
            return Written.GetValueOrDefault(address);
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
