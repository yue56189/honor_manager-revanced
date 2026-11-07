namespace ECController.Core.Startup;

public sealed class StartupManager : IStartupManager
{
    private readonly IStartupManager _primary;
    private readonly IStartupManager _fallback;

    public StartupManager(string exePath, string arguments)
    {
        _primary = new TaskSchedulerStartupManager(exePath, arguments);
        _fallback = new RegistryStartupManager(exePath, arguments);
    }

    public bool IsEnabled() => _primary.IsEnabled() || _fallback.IsEnabled();

    public bool Apply(bool enable)
    {
        bool primaryOk = _primary.Apply(enable);

        if (enable)
        {
            if (!primaryOk)
                _fallback.Apply(true);
        }
        else
        {
            // 无论计划任务删除是否成功，都要清除注册表回退项，避免残留。
            _fallback.Apply(false);
        }

        return primaryOk || (!enable && _fallback.Apply(false));
    }

    public string GetCommand()
    {
        return _primary.IsEnabled()
            ? _primary.GetCommand()
            : _fallback.GetCommand();
    }
}
