using System.Runtime.InteropServices;

namespace ECController.Core.Driver;

public static class KernelDriverService
{
    public const string ServiceName = "WinRing0_1_2_0";
    public const string DeviceName = "WinRing0_1_2_0";

    public static string NormalizeImagePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string result = path.Trim().Trim('"');

        if (result.StartsWith(@"\??\", StringComparison.Ordinal))
            result = result[4..];
        else if (result.StartsWith(@"\\?\", StringComparison.Ordinal))
            result = result[4..];

        return result.Replace('/', '\\');
    }

    public static void EnsureDriverLoaded(string driverPath)
    {
        if (!File.Exists(driverPath))
        {
            throw new DriverLoadException(
                $"找不到 WinRing0 驱动文件：{driverPath}");
        }

        IntPtr manager = WinRing0Native.OpenSCManager(
            null,
            null,
            WinRing0Native.ScManagerAllAccess);

        if (manager == IntPtr.Zero)
        {
            throw new DriverLoadException(
                $"OpenSCManager 失败：{EcAccessException.DescribeWin32Error(Marshal.GetLastWin32Error())}");
        }

        IntPtr service = IntPtr.Zero;

        try
        {
            service = WinRing0Native.CreateService(
                manager,
                ServiceName,
                ServiceName,
                WinRing0Native.ServiceAllAccess,
                WinRing0Native.ServiceKernelDriver,
                WinRing0Native.ServiceDemandStart,
                WinRing0Native.ServiceErrorNormal,
                driverPath,
                null,
                null,
                null,
                null,
                null);

            if (service == IntPtr.Zero)
            {
                int createCode = Marshal.GetLastWin32Error();

                if (createCode == 1073)
                {
                    service = WinRing0Native.OpenService(
                        manager,
                        ServiceName,
                        WinRing0Native.ServiceAllAccess);

                    if (service == IntPtr.Zero)
                    {
                        int openCode = Marshal.GetLastWin32Error();
                        throw new DriverLoadException(
                            $"驱动服务已存在但无法打开：{EcAccessException.DescribeWin32Error(openCode)}");
                    }
                }
                else
                {
                    throw new DriverLoadException(
                        $"CreateService 失败：{EcAccessException.DescribeWin32Error(createCode)}");
                }
            }

            bool pathUpdated = WinRing0Native.ChangeServiceConfig(
                service,
                WinRing0Native.ServiceNoChange,
                WinRing0Native.ServiceNoChange,
                WinRing0Native.ServiceNoChange,
                driverPath,
                null,
                IntPtr.Zero,
                null,
                null,
                null,
                null);

            if (!pathUpdated)
            {
                int configCode = Marshal.GetLastWin32Error();
                throw new DriverLoadException(
                    $"更新驱动服务路径失败：{EcAccessException.DescribeWin32Error(configCode)}");
            }

            if (!WinRing0Native.StartService(service, 0, null))
            {
                int startCode = Marshal.GetLastWin32Error();

                if (startCode != 1056)
                {
                    throw new DriverLoadException(
                        $"StartService 失败：{EcAccessException.DescribeWin32Error(startCode)}");
                }
            }
        }
        finally
        {
            if (service != IntPtr.Zero)
                WinRing0Native.CloseServiceHandle(service);

            WinRing0Native.CloseServiceHandle(manager);
        }
    }

    public static void DeleteDriverService()
    {
        IntPtr manager = WinRing0Native.OpenSCManager(
            null,
            null,
            WinRing0Native.ScManagerAllAccess);

        if (manager == IntPtr.Zero)
            return;

        IntPtr service = IntPtr.Zero;

        try
        {
            service = WinRing0Native.OpenService(
                manager,
                ServiceName,
                WinRing0Native.ServiceAllAccess);

            if (service == IntPtr.Zero)
                return;

            WinRing0Native.DeleteService(service);
        }
        finally
        {
            if (service != IntPtr.Zero)
                WinRing0Native.CloseServiceHandle(service);

            WinRing0Native.CloseServiceHandle(manager);
        }
    }
}
