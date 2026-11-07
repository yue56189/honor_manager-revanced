using System.Diagnostics;

namespace ECController.Core.Startup;

public sealed class TaskSchedulerStartupManager : IStartupManager
{
    private const string TaskName = "ECController";

    private readonly string _exePath;
    private readonly string _arguments;

    public TaskSchedulerStartupManager(string exePath, string arguments)
    {
        _exePath = exePath;
        _arguments = arguments;
    }

    public string GetCommand()
    {
        return IsEnabled() ? StartupCommand.Build(_exePath, _arguments) : string.Empty;
    }

    public bool IsEnabled()
    {
        return RunSchTasks("Query", $"/TN \"{TaskName}\"", out _);
    }

    public bool Apply(bool enable)
    {
        if (enable)
        {
            string command = $"\"{_exePath}\" {_arguments}".TrimEnd();

            return RunSchTasks(
                "Create",
                $"/TN \"{TaskName}\" /TR \"{command}\" /SC ONLOGON /RL HIGHEST /F",
                out _);
        }

        // 删除失败但任务本就不存在时，也视为已关闭。
        bool ok = RunSchTasks("Delete", $"/TN \"{TaskName}\" /F", out _);
        return ok || !IsEnabled();
    }

    private static bool RunSchTasks(string action, string arguments, out string output)
    {
        try
        {
            using Process process = new()
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = $"/{action} {arguments}",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };

            process.Start();
            output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();

            return process.ExitCode == 0;
        }
        catch
        {
            output = string.Empty;
            return false;
        }
    }
}
