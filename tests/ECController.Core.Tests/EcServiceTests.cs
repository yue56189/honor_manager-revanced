using System.Diagnostics;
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
    public void Apply_with_verify_writes_each_address_then_verifies()
    {
        var access = new FakeEcAccess();
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)), verify: true);

        Assert.True(result.Success);
        Assert.Equal(0x00, access.Written[0x78]);
        Assert.Equal(0xA0, access.Written[0x79]);
        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, item => Assert.True(item.Matches));
        Assert.Contains("校验通过", result.Message);
    }

    [Fact]
    public void Apply_with_verify_returns_failure_when_readback_is_unstable()
    {
        int readCount = 0;
        var access = new FakeEcAccess
        {
            Reader = (_, _) => Interlocked.Increment(ref readCount) % 2 == 0 ? (byte)0x00 : (byte)0x01
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00)), verify: true);

        Assert.False(result.Success);
        Assert.Contains("不稳定", result.Message);
    }

    [Fact]
    public void Apply_with_verify_keeps_going_when_one_item_write_fails()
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

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)), verify: true);

        Assert.False(result.Success);
        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public void Apply_with_verify_flags_mismatch_when_readback_differs_from_target()
    {
        var access = new FakeEcAccess { Reader = (_, _) => 0x55 };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00)), verify: true);

        Assert.False(result.Success);
        Assert.Equal((byte)0x55, result.Items[0].Actual);
        Assert.Contains("1 个地址校验不一致", result.Message);
    }

    [Fact]
    public void Apply_with_verify_skips_readback_for_failed_writes()
    {
        int readCount = 0;
        var access = new FakeEcAccess
        {
            OnWrite = (address, _, _) =>
            {
                if (address == 0x78)
                    throw new InvalidOperationException("write failed");
            },
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return 0xA0;
            }
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)), verify: true);

        Assert.False(result.Success);
        Assert.True(result.Items[0].Failed);
        Assert.True(result.Items[1].Matches);
        // 写失败的地址跳过回读：只有写入成功的 0x79 做了两次稳定读。
        Assert.Equal(2, readCount);
    }

    [Fact]
    public void Apply_with_verify_stops_reading_once_two_consecutive_reads_match()
    {
        int readCount = 0;
        var access = new FakeEcAccess
        {
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return 0xA0;
            }
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x79, 0xA0)), verify: true);

        Assert.True(result.Success);
        Assert.Equal(2, readCount);
    }

    [Fact]
    public void Apply_without_verify_never_reads_back()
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
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)), verify: false);

        Assert.True(result.Success);
        Assert.Equal(0, readCount);
    }

    [Fact]
    public void Apply_without_verify_returns_unverified_message_and_no_actual_values()
    {
        var access = new FakeEcAccess();
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)), verify: false);

        Assert.True(result.Success);
        Assert.Contains("未校验", result.Message);
        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, item => Assert.Null(item.Actual));
        Assert.Equal((byte)0xA0, access.Written[0x79]);
    }

    [Fact]
    public void Apply_without_verify_ignores_unstable_readback()
    {
        var access = new FakeEcAccess
        {
            Reader = (_, _) => throw new InvalidOperationException("未勾选校验时不应发生回读")
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00)), verify: false);

        Assert.True(result.Success);
        Assert.Contains("未校验", result.Message);
    }

    [Fact]
    public void Apply_without_verify_reports_write_failures()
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

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)), verify: false);

        Assert.False(result.Success);
        Assert.Equal(2, result.Items.Count);
        Assert.Contains("write failed", result.Items[0].Error);
        Assert.Contains("未校验", result.Message);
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

    // ======================= QA 补充用例 =======================

    [Fact]
    public void Apply_without_verify_does_not_wait_for_write_settle_delay()
    {
        // verify:true 会在写完后等待 200ms 让写入生效；verify:false 不应存在等效空等。
        var access = new FakeEcAccess();
        EcService service = new(access, 0);

        Stopwatch stopwatch = Stopwatch.StartNew();
        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0)), verify: false);
        stopwatch.Stop();

        Assert.True(result.Success);
        Assert.True(
            stopwatch.ElapsedMilliseconds < 150,
            $"verify:false 路径耗时 {stopwatch.ElapsedMilliseconds}ms，疑似仍保留了写入稳定等待。");
    }

    [Fact]
    public void Apply_with_null_mode_returns_failure_without_throwing()
    {
        EcService service = new(new FakeEcAccess(), 0);

        ApplyResult withoutVerify = service.Apply(null!, verify: false);
        ApplyResult withVerify = service.Apply(null!, verify: true);

        Assert.False(withoutVerify.Success);
        Assert.False(withVerify.Success);
        Assert.Empty(withoutVerify.Items);
        Assert.Empty(withVerify.Items);
        Assert.NotEmpty(withoutVerify.Message);
    }

    [Fact]
    public void Apply_with_empty_mode_never_touches_the_ec()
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
        EcService service = new(access, 0);
        EcMode empty = new() { Name = "空模式" };

        Stopwatch stopwatch = Stopwatch.StartNew();
        ApplyResult unverified = service.Apply(empty, verify: false);
        ApplyResult verified = service.Apply(empty, verify: true);
        stopwatch.Stop();

        Assert.Empty(unverified.Items);
        Assert.Empty(verified.Items);
        Assert.Empty(access.Written);
        Assert.Equal(0, readCount);
        // 空模式提前返回：不再白等写入稳定延迟。
        Assert.True(
            stopwatch.ElapsedMilliseconds < 150,
            $"空模式耗时 {stopwatch.ElapsedMilliseconds}ms，verify:true 分支不应再睡 200ms。");
        Assert.True(unverified.Success);
        Assert.True(verified.Success);
        Assert.Contains("未包含任何地址", unverified.Message);
        Assert.Contains("未包含任何地址", verified.Message);
    }

    [Fact]
    public void Apply_with_verify_does_not_accept_a_single_read_that_matches_target()
    {
        // 奇数次读 0x01（等于目标值）、偶数次读 0x00，读数始终跳变。
        // 若实现「读到等于目标值就算通过」，这里会被误判为一致。
        int readCount = 0;
        var access = new FakeEcAccess
        {
            Reader = (_, _) => Interlocked.Increment(ref readCount) % 2 == 0 ? (byte)0x00 : (byte)0x01
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x01)), verify: true);

        Assert.False(result.Success);
        Assert.False(result.Items[0].HasActual);
        Assert.Contains("不稳定", result.Items[0].Error);
        Assert.True(readCount >= 2);
    }

    [Fact]
    public void Apply_with_verify_re_stabilizes_after_a_transient_jump()
    {
        // 先读到 0x55，随后稳定在 0x00：应重试并认可 0x00，而不是直接判失败。
        Queue<byte> reads = new(new byte[] { 0x55, 0x00, 0x00 });
        int readCount = 0;
        var access = new FakeEcAccess
        {
            Reader = (_, _) =>
            {
                Interlocked.Increment(ref readCount);
                return reads.Count > 0 ? reads.Dequeue() : (byte)0x00;
            }
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00)), verify: true);

        Assert.True(result.Success);
        Assert.Equal((byte)0x00, result.Items[0].Actual);
        Assert.Equal(3, readCount);
    }

    [Fact]
    public void Apply_with_verify_reports_both_mismatch_and_failure_counts()
    {
        // 0x78 写入失败、0x79 稳定但读回不一致、0x7A 稳定且一致。
        var access = new FakeEcAccess
        {
            OnWrite = (address, _, _) =>
            {
                if (address == 0x78)
                    throw new InvalidOperationException("write failed");
            },
            Reader = (address, _) => address switch
            {
                0x79 => (byte)0x11,
                _ => (byte)0xA0
            }
        };
        EcService service = new(access, 0);

        ApplyResult result = service.Apply(Mode((0x78, 0x00), (0x79, 0xA0), (0x7A, 0xA0)), verify: true);

        Assert.False(result.Success);
        Assert.Equal(3, result.Items.Count);
        Assert.True(result.Items[0].Failed);
        Assert.False(result.Items[1].Matches);
        Assert.True(result.Items[2].Matches);
        Assert.Contains("1 个地址校验不一致", result.Message);
        Assert.Contains("1 个地址读写失败", result.Message);
    }

    [Fact]
    public void ReadCurrent_with_null_mode_returns_empty()
    {
        EcService service = new(new FakeEcAccess(), 0);

        IReadOnlyList<EcItemResult> results = service.ReadCurrent(null!);

        Assert.Empty(results);
    }

    [Fact]
    public void ReadCurrent_never_writes_to_the_ec()
    {
        var access = new FakeEcAccess();
        EcService service = new(access, 0);

        IReadOnlyList<EcItemResult> results = service.ReadCurrent(Mode((0x78, 0x00), (0x79, 0xA0)));

        Assert.Empty(access.Written);
        Assert.Equal(2, results.Count);
        Assert.All(results, item => Assert.False(item.Failed));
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
