namespace ECController.Core.Driver;

public sealed class EcAccessException : Exception
{
    public int Win32ErrorCode { get; }

    public EcAccessException(string message, int win32ErrorCode)
        : base(BuildMessage(message, win32ErrorCode))
    {
        Win32ErrorCode = win32ErrorCode;
    }

    public static string DescribeWin32Error(int code)
    {
        return code switch
        {
            2 => "系统找不到指定的文件——通常是 WinRing0 驱动未安装或未启动。",
            3 => "系统找不到指定的路径。",
            5 => "拒绝访问——需要以管理员身份运行本程序。",
            32 => "文件正被另一个进程占用。",
            87 => "参数错误。",
            1058 => "服务已被禁用，无法启动。",
            1060 => "指定的服务未安装。",
            1063 => "服务进程无法启动。",
            1275 => "驱动被系统策略阻止加载（可能被安全软件拦截）。",
            577 or 1279 => "驱动签名验证失败，系统拒绝了该驱动。",
            _ => "未识别的错误，请查看日志。"
        };
    }

    private static string BuildMessage(string message, int code)
    {
        return code == 0
            ? message
            : $"{message} 错误码 {code}（0x{code:X8}）：{DescribeWin32Error(code)}";
    }
}
