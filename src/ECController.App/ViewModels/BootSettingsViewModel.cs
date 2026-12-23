using System.Windows.Input;
using ECController.Core.Config;
using ECController.Core.Models;
using ECController.Core.Startup;

namespace ECController.App.ViewModels;

public sealed class BootSettingsViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly IStartupManager _startupManager;
    private readonly string _settingsPath;
    private string _statusText = "就绪";
    private bool _hasError;

    public BootSettingsViewModel(AppSettings settings, IStartupManager startupManager, string settingsPath)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _startupManager = startupManager ?? throw new ArgumentNullException(nameof(startupManager));
        _settingsPath = settingsPath;
        SaveCommand = new RelayCommand(Save);
    }

    public bool AutoStart
    {
        get => _settings.AutoStart;
        set
        {
            if (_settings.AutoStart != value)
            {
                _settings.AutoStart = value;
                OnPropertyChanged();
            }
        }
    }

    public bool ApplyOnBoot
    {
        get => _settings.ApplyOnBoot;
        set
        {
            if (_settings.ApplyOnBoot != value)
            {
                _settings.ApplyOnBoot = value;
                OnPropertyChanged();
            }
        }
    }

    public int BootDelaySeconds
    {
        get => _settings.BootDelaySeconds;
        set
        {
            if (_settings.BootDelaySeconds != value)
            {
                _settings.BootDelaySeconds = value;
                OnPropertyChanged();
            }
        }
    }

    public IReadOnlyList<BootSelection> BootSelections => _settings.BootSelections;

    /// <summary>点「保存配置」后的结果反馈（配置 / 开机自启 / 登录后自动应用分别说明）。</summary>
    public string StatusText
    {
        get => _statusText;
        private set => Set(ref _statusText, value);
    }

    /// <summary>最近一次保存是否有失败项（用于把反馈显示成错误色）。</summary>
    public bool HasError
    {
        get => _hasError;
        private set => Set(ref _hasError, value);
    }

    public ICommand SaveCommand { get; }

    public void Save()
    {
        bool configSaved = SettingsManager.Save(_settingsPath, _settings);
        bool startupApplied = _startupManager.Apply(_settings.AutoStart);

        HasError = !configSaved || !startupApplied;
        StatusText = BuildFeedback(
            configSaved,
            startupApplied,
            _settings.AutoStart,
            _settings.ApplyOnBoot,
            _settings.BootSelections.Count);
    }

    /// <summary>把三项保存结果拼成一句明确反馈，避免点了按钮没反应。</summary>
    public static string BuildFeedback(
        bool configSaved,
        bool startupApplied,
        bool autoStart,
        bool applyOnBoot,
        int selectionCount)
    {
        string configPart = configSaved ? "配置已保存" : "配置保存失败";
        string startupPart = startupApplied
            ? (autoStart ? "开机自启已启用" : "开机自启已关闭")
            : (autoStart ? "开机自启设置失败" : "开机自启关闭失败");

        string bootPart = !applyOnBoot
            ? "登录后自动应用：未启用"
            : selectionCount > 0
                ? $"登录后自动应用：已启用（{selectionCount} 个功能组）"
                : "登录后自动应用：已启用（0 个功能组，需先添加功能组才会生效）";

        return configPart + "；" + startupPart + "；" + bootPart + "。";
    }
}
