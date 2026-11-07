using ECController.Core.Driver;

namespace ECController.Core.Tests;

public class WinRing0PortTests
{
    [Fact]
    public void NormalizeImagePath_normalizes_nt_paths()
    {
        Assert.Equal("C:\\x.sys", KernelDriverService.NormalizeImagePath(@"\??\C:\x.sys"));
        Assert.Equal("C:\\x.sys", KernelDriverService.NormalizeImagePath(@"\\?\C:\x.sys"));
    }

    [Fact]
    public void DescribeWin32Error_maps_common_codes()
    {
        Assert.Contains("找不到", EcAccessException.DescribeWin32Error(2));
        Assert.Contains("管理员", EcAccessException.DescribeWin32Error(5));
    }

    [Fact]
    public void WinRing0Port_exposes_expected_port_constants()
    {
        Assert.Equal(0x66, WinRing0Port.StatusPort);
        Assert.Equal(0x62, WinRing0Port.DataPort);
    }
}
