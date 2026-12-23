using ECController.Core.Config;
using ECController.Core.Logging;
using ECController.Core.Models;
using ECController.Core.Services;

namespace ECController.App;

/// <summary>
/// 开机自启的静默应用路径（--apply-only）：按配置延迟后依次应用勾选的功能组/模式，
/// 不显示窗口；单项失败不影响其余项，结果写日志。
/// </summary>
public static class BootApplyRunner
{
    public static void Run(
        AppSettings settings,
        ParseResult parse,
        EcService ecService,
        IEcAccess ecAccess)
    {
        try
        {
            if (!settings.ApplyOnBoot)
            {
                Logger.Info("配置未启用登录自动应用，退出。");
                return;
            }

            if (settings.BootSelections.Count == 0)
            {
                Logger.Warn("已启用登录自动应用，但没有勾选任何功能组，退出。");
                return;
            }

            if (settings.BootDelaySeconds > 0)
                Thread.Sleep(settings.BootDelaySeconds * 1000);

            int applied = 0;

            foreach (BootSelection selection in settings.BootSelections)
            {
                EcMode? mode = parse.Groups
                    .FirstOrDefault(g => string.Equals(g.Name, selection.Group, StringComparison.Ordinal))?
                    .Modes.FirstOrDefault(m => string.Equals(m.Name, selection.Mode, StringComparison.Ordinal));

                if (mode is null)
                {
                    Logger.Error($"自动应用找不到模式：{selection.Group} / {selection.Mode}");
                    continue;
                }

                ApplyResult result = ecService.Apply(mode, settings.VerifyAfterApply);

                if (result.Success)
                {
                    applied++;
                    Logger.Info($"自动应用成功：{selection.Group} / {selection.Mode} —— {result.Message}");
                }
                else
                {
                    Logger.Error($"自动应用失败：{selection.Group} / {selection.Mode} —— {result.Message}");
                }
            }

            Logger.Info($"登录自动应用结束：成功 {applied}/{settings.BootSelections.Count}。");
        }
        catch (Exception ex)
        {
            Logger.Error("登录自动应用异常。", ex);
        }
        finally
        {
            ecAccess.Dispose();
        }
    }
}
