using System.IO;
using ECController.App;
using ECController.Core.Models;
using ECController.Core.Services;

namespace ECController.App.Tests;

/// <summary>开机自启静默应用（--apply-only）的守护：按勾选的功能组/模式写 EC，单项失败不影响其余项。</summary>
public sealed class BootApplyRunnerTests
{
    [Fact]
    public void Applies_selected_groups_in_order()
    {
        ParseResult parse = LoadAddressTable();
        RecordingEcAccess access = new();
        AppSettings settings = new()
        {
            ApplyOnBoot = true,
            BootDelaySeconds = 0,
            BootSelections =
            {
                new BootSelection { Group = "性能模式", Mode = "Hunter5" },
                new BootSelection { Group = "电池管理", Mode = "90%" }
            }
        };

        BootApplyRunner.Run(settings, parse, new EcService(access, 0), access);

        Assert.Equal(
            new (byte, byte)[] { (0x78, 0xAA), (0x79, 0xA0), (0xE4, 0x46), (0xE5, 0x5A) },
            access.Writes.ToArray());
        Assert.True(access.Disposed);
    }

    [Fact]
    public void Skips_missing_mode_and_still_applies_valid_selections()
    {
        ParseResult parse = LoadAddressTable();
        RecordingEcAccess access = new();
        AppSettings settings = new()
        {
            ApplyOnBoot = true,
            BootDelaySeconds = 0,
            BootSelections =
            {
                new BootSelection { Group = "不存在的组", Mode = "X" },
                new BootSelection { Group = "性能模式", Mode = "Hunter5" }
            }
        };

        BootApplyRunner.Run(settings, parse, new EcService(access, 0), access);

        Assert.Equal(new (byte, byte)[] { (0x78, 0xAA), (0x79, 0xA0) }, access.Writes.ToArray());
    }

    [Fact]
    public void Does_not_write_when_apply_on_boot_is_off()
    {
        ParseResult parse = LoadAddressTable();
        RecordingEcAccess access = new();
        AppSettings settings = new()
        {
            ApplyOnBoot = false,
            BootDelaySeconds = 0,
            BootSelections = { new BootSelection { Group = "性能模式", Mode = "Hunter5" } }
        };

        BootApplyRunner.Run(settings, parse, new EcService(access, 0), access);

        Assert.Empty(access.Writes);
    }

    private static ParseResult LoadAddressTable()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "Data", "ec ADDRESS.txt");
            if (File.Exists(candidate))
                return Core.Config.AddressParser.ParseFile(candidate);

            dir = dir.Parent;
        }
        throw new FileNotFoundException("找不到 Data/ec ADDRESS.txt");
    }

    private sealed class RecordingEcAccess : IEcAccess
    {
        private readonly Dictionary<byte, byte> _values = new();

        public List<(byte Address, byte Value)> Writes { get; } = new();
        public bool Disposed { get; private set; }
        public bool IsReady => true;

        public void Initialize() { }

        public byte Read(byte address, int waitMs) =>
            _values.TryGetValue(address, out byte value) ? value : (byte)0;

        public void Write(byte address, byte value, int waitMs)
        {
            Writes.Add((address, value));
            _values[address] = value;
        }

        public void Dispose() => Disposed = true;
    }
}
