using System.Runtime.InteropServices;

namespace ECController.Core.Driver;

internal static class WinRing0Native
{
    internal const string AdvApi32 = "advapi32.dll";
    internal const string Kernel32 = "kernel32.dll";

    internal const uint ScManagerAllAccess = 0xF003F;
    internal const uint ServiceAllAccess = 0xF01FF;
    internal const uint ServiceKernelDriver = 1;
    internal const uint ServiceDemandStart = 3;
    internal const uint ServiceErrorNormal = 1;
    internal const uint ServiceNoChange = 0xFFFFFFFF;

    [DllImport(Kernel32, SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern IntPtr CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport(Kernel32, SetLastError = true)]
    internal static extern bool DeviceIoControl(
        IntPtr device,
        uint ioControlCode,
        byte[] inBuffer,
        uint inBufferSize,
        [Out] byte[] outBuffer,
        uint outBufferSize,
        ref uint bytesReturned,
        IntPtr overlapped);

    [DllImport(Kernel32, SetLastError = true)]
    internal static extern bool CloseHandle(IntPtr handle);

    [DllImport(AdvApi32, SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern IntPtr OpenSCManager(
        string? machineName,
        string? databaseName,
        uint desiredAccess);

    [DllImport(AdvApi32, SetLastError = true)]
    internal static extern bool CloseServiceHandle(IntPtr handle);

    [DllImport(AdvApi32, SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern IntPtr CreateService(
        IntPtr manager,
        string serviceName,
        string displayName,
        uint desiredAccess,
        uint serviceType,
        uint startType,
        uint errorControl,
        string binaryPathName,
        string? loadOrderGroup,
        string? tagId,
        string? dependencies,
        string? serviceStartName,
        string? password);

    [DllImport(AdvApi32, SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern IntPtr OpenService(
        IntPtr manager,
        string serviceName,
        uint desiredAccess);

    [DllImport(AdvApi32, SetLastError = true)]
    internal static extern bool StartService(
        IntPtr service,
        uint numServiceArgs,
        string?[]? serviceArgVectors);

    [DllImport(AdvApi32, SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern bool ChangeServiceConfig(
        IntPtr service,
        uint serviceType,
        uint startType,
        uint errorControl,
        string binaryPathName,
        string? loadOrderGroup,
        IntPtr tagId,
        string? dependencies,
        string? serviceStartName,
        string? password,
        string? displayName);

    [DllImport(AdvApi32, SetLastError = true)]
    internal static extern bool DeleteService(IntPtr service);
}
