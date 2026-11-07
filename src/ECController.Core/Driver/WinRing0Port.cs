using System.Runtime.InteropServices;
using ECController.Core.Services;

namespace ECController.Core.Driver;

public sealed class WinRing0Port : IEcPort
{
    public const byte StatusPort = 0x66;
    public const byte DataPort = 0x62;

    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint OpenExisting = 3;
    private const uint IoctlReadPort = 2621464780;
    private const uint IoctlWritePort = 2621481176;

    private static readonly IntPtr InvalidHandle = new(-1);

    private readonly string _driverPath;
    private IntPtr _handle = IntPtr.Zero;

    public WinRing0Port(string driverPath)
    {
        _driverPath = driverPath ?? throw new ArgumentNullException(nameof(driverPath));
    }

    public bool IsOpen => _handle != IntPtr.Zero && _handle != InvalidHandle;

    public void Initialize()
    {
        if (IsOpen)
            return;

        KernelDriverService.EnsureDriverLoaded(_driverPath);

        _handle = WinRing0Native.CreateFile(
            @"\\.\" + KernelDriverService.DeviceName,
            GenericRead | GenericWrite,
            0,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero);

        if (_handle == InvalidHandle)
        {
            int code = Marshal.GetLastWin32Error();
            _handle = IntPtr.Zero;
            throw new EcAccessException("打开 WinRing0 设备失败。", code);
        }
    }

    public byte ReadPort(byte port, int waitMs)
    {
        EnsureOpen();

        byte[] input = GetBytes(new ReadIoPortInput { PortNumber = port });
        byte[] output = new byte[1];
        uint returned = 0;

        bool ok = WinRing0Native.DeviceIoControl(
            _handle,
            IoctlReadPort,
            input,
            (uint)input.Length,
            output,
            (uint)output.Length,
            ref returned,
            IntPtr.Zero);

        if (!ok)
        {
            throw new EcAccessException(
                $"读取端口 0x{port:X2} 失败。",
                Marshal.GetLastWin32Error());
        }

        return output[0];
    }

    public void WritePort(byte port, byte value, int waitMs)
    {
        EnsureOpen();

        byte[] input = GetBytes(new WriteIoPortInput
        {
            PortNumber = port,
            Value = value
        });
        uint returned = 0;

        bool ok = WinRing0Native.DeviceIoControl(
            _handle,
            IoctlWritePort,
            input,
            (uint)input.Length,
            null!,
            0,
            ref returned,
            IntPtr.Zero);

        if (!ok)
        {
            throw new EcAccessException(
                $"写入端口 0x{port:X2} = 0x{value:X2} 失败。",
                Marshal.GetLastWin32Error());
        }
    }

    public void Dispose()
    {
        if (IsOpen)
        {
            WinRing0Native.CloseHandle(_handle);
            _handle = IntPtr.Zero;
        }
    }

    private void EnsureOpen()
    {
        if (!IsOpen)
            throw new EcAccessException("WinRing0 设备尚未初始化。", 0);
    }

    private static byte[] GetBytes<T>(T value) where T : struct
    {
        int size = Marshal.SizeOf<T>();
        byte[] bytes = new byte[size];
        IntPtr ptr = Marshal.AllocHGlobal(size);

        try
        {
            Marshal.StructureToPtr(value, ptr, false);
            Marshal.Copy(ptr, bytes, 0, size);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }

        return bytes;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct ReadIoPortInput
    {
        public uint PortNumber;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WriteIoPortInput
    {
        public uint PortNumber;
        public byte Value;
    }
}
