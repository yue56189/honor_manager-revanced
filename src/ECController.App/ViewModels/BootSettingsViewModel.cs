using System.Collections.ObjectModel;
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
    private readonly bool _hasGroupOptions;
    private string _statusText = "就绪";
    private bool _hasError;

    public BootSettingsViewModel(
        AppSettings settings,
        IStartupManager startupManager,
        string settingsPath,
        IEnumerable<EcGroup>? groups = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _startupManager = startupManager ?? throw new ArgumentNullException(nameof(startupManager));
        _settingsPath = settingsPath;
        SaveCommand = new RelayCommand(Save);

        if (groups is not null)
        {
            _hasGroupOptions = true;

            foreach (EcGroup group in groups)
            {
                BootSelection? selection = _settings.BootSelections.FirstOrDefault(s =>
                    string.Equals(s.Group, group.Name, StringComparison.Ordinal));
                GroupOptions.Add(new BootGroupOption(group, selection));
            }
        }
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

    /// <summary>可从 ec ADDRESS.txt 勾选的功能组/模式（按功能组分别勾选）。</summary>
    public ObservableCollection<BootGroupOption> GroupOptions { get; } = new();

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
        if (_hasGroupOptions)
            SyncBootSelections();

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

    /// <summary>把界面上勾选的功能组与模式收集进 <see cref="AppSettings.BootSelections"/>。</summary>
    private void SyncBootSelections()
    {
        _settings.BootSelections.Clear();

        if (!_settings.ApplyOnBoot)
            return;

        foreach (BootGroupOption option in GroupOptions)
        {
            if (!option.IsEnabled || string.IsNullOrWhiteSpace(option.SelectedMode))
                continue;

            _settings.BootSelections.Add(new BootSelection
            {
                Group = option.GroupName,
                Mode = option.SelectedMode
            });
        }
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
                : "登录后自动应用：已启用（0 个功能组，需先勾选功能组才会生效）";

        return configPart + "；" + startupPart + "；" + bootPart + "。";
    }
}
