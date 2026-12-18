using System.Windows.Input;
using ECController.Core.Config;
using ECController.Core.Models;

namespace ECController.App.ViewModels;

/// <summary>主题下拉项：枚举值 + 显示文本。</summary>
public sealed class ThemeOption
{
    /// <summary>创建下拉项。</summary>
    /// <param name="value">对应的主题偏好。</param>
    /// <param name="display">下拉框里显示的中文文本。</param>
    public ThemeOption(ThemePreference value, string display)
    {
        Value = value;
        Display = display;
    }

    /// <summary>主题偏好值（下拉框的 SelectedValuePath）。</summary>
    public ThemePreference Value { get; }

    /// <summary>显示文本（下拉框的 DisplayMemberPath）。</summary>
    public string Display { get; }
}

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly string _settingsPath;
    private readonly Action<ThemePreference>? _onThemeChanged;

    /// <summary>
    /// 创建设置页视图模型。
    /// </summary>
    /// <param name="settings">应用设置（与其它视图模型共享同一实例）。</param>
    /// <param name="settingsPath">配置文件路径（保存时写这里；空路径时保存会失败，但不会抛异常）。</param>
    /// <param name="onThemeChanged">
    /// 主题变化回调：传入 <c>ThemeManager.Apply</c> 时切换主题立即生效；
    /// 为 null 时只更新设置与落盘，便于单测。
    /// </param>
    public SettingsViewModel(AppSettings settings, string settingsPath, Action<ThemePreference>? onThemeChanged = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settingsPath = settingsPath ?? string.Empty;
        _onThemeChanged = onThemeChanged;
        SaveCommand = new RelayCommand(Save);
    }

    /// <summary>主题下拉框的选项：跟随系统 / 浅色 / 深色。</summary>
    public IReadOnlyList<ThemeOption> ThemeOptions { get; } = new[]
    {
        new ThemeOption(ThemePreference.System, "跟随系统"),
        new ThemeOption(ThemePreference.Light, "浅色"),
        new ThemeOption(ThemePreference.Dark, "深色")
    };

    /// <summary>
    /// 主题偏好。改动后立即通知 + 立即生效（<see cref="_onThemeChanged"/>）+ 立即落盘：
    /// 下拉一选中就切主题，不必再去点「保存设置」。
    /// </summary>
    public ThemePreference Theme
    {
        get => _settings.Theme;
        set
        {
            if (_settings.Theme == value)
                return;

            _settings.Theme = value;
            OnPropertyChanged();

            _onThemeChanged?.Invoke(value);
            PersistTheme();
        }
    }

    public bool CloseToTray
    {
        get => _settings.CloseToTray;
        set
        {
            if (_settings.CloseToTray != value)
            {
                _settings.CloseToTray = value;
                OnPropertyChanged();
            }
        }
    }

    public ICommand SaveCommand { get; }

    public void Save()
    {
        SettingsManager.Save(_settingsPath, _settings);
    }

    /// <summary>主题一改就落盘；没有可用路径时只改内存。</summary>
    private void PersistTheme()
    {
        if (string.IsNullOrWhiteSpace(_settingsPath))
            return;

        _ = SettingsManager.Save(_settingsPath, _settings);
    }
}
