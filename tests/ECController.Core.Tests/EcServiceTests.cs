using ECController.Core.Models;
using ECController.Core.Services;

namespace ECController.Core.Tests;

public class EcServiceTests
{
    private static EcMode Mode(params (byte Address, byte Value)[] items)
    {
        EcMode mode = new() { Name = "Test" };

        foreach ((byte address, byte value) in items)
            mode.Items.Add(new EcItem { Address = address, Value = value });

        return mode;
    }

    [Fact]
    public void Apply_writes_each_address_then_verifies()
    {
        var access = new FakeEcAccess();
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)));

        Assert.True(result.Success);
        Assert.Equal(0x00, access.Written[0x78]);
        Assert.Equal(0xA0, access.Written[0x79]);
        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public void Apply_returns_failure_when_readback_is_unstable()
    {
        int readCount = 0;
        var access = new FakeEcAccess
        {
            Reader = (_, _) => Interlocked.Increment(ref readCount) % 2 == 0 ? (byte)0x00 : (byte)0x01
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00)));

        Assert.False(result.Success);
        Assert.Contains("不稳定", result.Message);
    }

    [Fact]
    public void Apply_keeps_going_when_one_item_write_fails()
    {
        var access = new FakeEcAccess
        {
            OnWrite = (address, _, _) =>
            {
                if (address == 0x78)
                    throw new InvalidOperationException("write failed");
            }
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)));

        Assert.False(result.Success);
        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public void AcpiEcAccess_uses_standard_write_and_read_command_sequence()
    {
        var port = new RecordingPort();
        var access = new AcpiEcAccess(port);

        access.Write(0x78, 0xAA, 0);
        access.Read(0x78, 0);

        Assert.Contains(port.Writes, item => item.Port == 0x66 && item.Value == 0x81);
        Assert.Contains(port.Writes, item => item.Port == 0x62 && item.Value == 0x78);
        Assert.Contains(port.Writes, item => item.Port == 0x62 && item.Value == 0xAA);
        Assert.Contains(port.Writes, item => item.Port == 0x66 && item.Value == 0x80);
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

    private sealed class RecordingPort : IEcPort
    {
        public List<(byte Port, byte Value)> Writes { get; } = new();

        public bool IsOpen => true;

        public void Initialize()
        {
        }

        public byte ReadPort(byte port, int waitMs)
        {
            return port == 0x62 ? (byte)0xAA : (byte)0x00;
        }

        public void WritePort(byte port, byte value, int waitMs)
        {
            Writes.Add((port, value));
        }

        public void Dispose()
        {
        }
    }
}
