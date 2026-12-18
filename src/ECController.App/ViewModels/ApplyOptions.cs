using ECController.Core.Config;
using ECController.Core.Models;

namespace ECController.App.ViewModels;

/// <summary>
/// 「应用后读回校验」这个全局开关的共享载体：
/// 「性能控制」与「电量控制」两页的视图模型引用同一个实例，因此
/// 任意一页勾选/取消，另一页的复选框与按钮文案立即同步（PropertyChanged 同源）。
/// 勾选即落盘（提供了配置文件路径时），与设置页的「保存设置」互不依赖。
/// </summary>
public sealed class ApplyOptions : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly string? _settingsPath;

    /// <summary>
    /// 创建共享开关。
    /// </summary>
    /// <param name="settings">应用设置；为 null 时用一份新的默认设置。</param>
    /// <param name="settingsPath">
    /// 配置文件路径。非 null 且非空白时，开关变化会立即落盘；为 null 时只改内存（便于单测）。
    /// </param>
    public ApplyOptions(AppSettings? settings = null, string? settingsPath = null)
    {
        _settings = settings ?? new AppSettings();
        _settingsPath = string.IsNullOrWhiteSpace(settingsPath) ? null : settingsPath;
    }

    /// <summary>
    /// 应用模式后是否回读校验；读写 <see cref="AppSettings.VerifyAfterApply"/>，默认 false。
    /// 改变时立即通知（两页同源）并在有配置文件路径时立即落盘。
    /// </summary>
    public bool VerifyAfterApply
    {
        get => _settings.VerifyAfterApply;
        set
        {
            if (_settings.VerifyAfterApply == value)
                return;

            _settings.VerifyAfterApply = value;
            OnPropertyChanged();
            Persist();
        }
    }

    /// <summary>
    /// 勾选即落盘：用户不必再切到设置页点保存。
    /// 写盘失败不影响本次会话内的内存状态，故忽略保存结果。
    /// </summary>
    private void Persist()
    {
        if (_settingsPath is null)
            return;

        _ = SettingsManager.Save(_settingsPath, _settings);
    }
}
