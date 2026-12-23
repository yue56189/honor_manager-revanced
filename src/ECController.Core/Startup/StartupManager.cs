namespace ECController.Core.Startup;

public sealed class StartupManager : IStartupManager
{
    private readonly IStartupManager _primary;
    private readonly IStartupManager _fallback;

    public StartupManager(string exePath, string arguments)
        : this(new TaskSchedulerStartupManager(exePath, arguments), new RegistryStartupManager(exePath, arguments))
    {
    }

    public StartupManager(IStartupManager primary, IStartupManager fallback)
    {
        _primary = primary ?? throw new ArgumentNullException(nameof(primary));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    }

    public bool IsEnabled() => _primary.IsEnabled() || _fallback.IsEnabled();

    public bool Apply(bool enable)
    {
        if (enable)
        {
            // 计划任务失败时才回退注册表；任一成功即视为启用成功。
            return _primary.Apply(true) || _fallback.Apply(true);
        }

        // 无论计划任务删除是否成功，都要清除注册表回退项，避免残留。
        bool primaryRemoved = _primary.Apply(false);
        bool fallbackRemoved = _fallback.Apply(false);
        return primaryRemoved || fallbackRemoved;
    }

    public string GetCommand()
    {
        return _primary.IsEnabled()
            ? _primary.GetCommand()
            : _fallback.GetCommand();
    }
}
