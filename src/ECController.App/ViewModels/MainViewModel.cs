using System.Collections.ObjectModel;
using System.Windows.Input;
using ECController.Core.Config;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly EcService _ecService;
    private readonly IRemoteTransport _remoteTransport;
    private readonly AppSettings _settings;
    private readonly string? _settingsPath;

    private EcGroup? _selectedGroup;
    private EcMode? _selectedMode;
    private bool _isBusy;
    private string _statusText = "就绪";

    /// <summary>
    /// 创建主视图模型。
    /// </summary>
    /// <param name="ecService">EC 读写服务。</param>
    /// <param name="remoteTransport">远程传输通道（当前为占位实现）。</param>
    /// <param name="parse">地址解析结果。</param>
    /// <param name="settings">
    /// 应用设置；传入时与本视图模型共享（例如 <c>VerifyAfterApply</c> 会立即反映到共享配置上），
    /// 为 null 时使用一份新的默认设置，便于测试与独立使用。
    /// </param>
    /// <param name="settingsPath">
    /// 配置文件路径。非 null 时「应用后读回校验」的勾选会立即落盘（勾选即保存，无需再去设置页点保存）；
    /// 为 null 时只改内存，便于单测。
    /// </param>
    public MainViewModel(
        EcService ecService,
        IRemoteTransport remoteTransport,
        ParseResult parse,
        AppSettings? settings = null,
        string? settingsPath = null)
    {
        _ecService = ecService ?? throw new ArgumentNullException(nameof(ecService));
        _remoteTransport = remoteTransport ?? throw new ArgumentNullException(nameof(remoteTransport));
        _settings = settings ?? new AppSettings();
        _settingsPath = string.IsNullOrWhiteSpace(settingsPath) ? null : settingsPath;

        foreach (EcGroup group in parse.Groups)
            Groups.Add(group);

        if (Groups.Count > 0)
        {
            SelectedGroup = Groups[0];
            SelectedMode = Groups[0].Modes.Count > 0 ? Groups[0].Modes[0] : null;
        }

        ApplySelectedModeCommand = new RelayCommand(
            async () => await ApplySelectedModeAsync(),
            () => !IsBusy && SelectedMode is not null);
        ReadCurrentCommand = new RelayCommand(
            async () => await ReadCurrentAsync(),
            () => !IsBusy && SelectedMode is not null);
    }

    public ObservableCollection<EcGroup> Groups { get; } = new();

    public ObservableCollection<EcItemResult> CurrentResults { get; } = new();

    public EcGroup? SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (Set(ref _selectedGroup, value))
            {
                SelectedMode = value?.Modes.FirstOrDefault();
            }
        }
    }

    public EcMode? SelectedMode
    {
        get => _selectedMode;
        set => Set(ref _selectedMode, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value))
            {
                (ApplySelectedModeCommand as RelayCommand)?.RaiseCanExecuteChanged();
                (ReadCurrentCommand as RelayCommand)?.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => Set(ref _statusText, value);
    }

    /// <summary>
    /// 应用模式后是否回读校验；读写 <see cref="AppSettings.VerifyAfterApply"/>，默认 false。
    /// 勾选后立即生效（内存），并且在提供了配置文件路径时立即落盘。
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
            PersistSettings();
        }
    }

    /// <summary>
    /// 勾选即落盘：勾选框在「模式」页，用户不必再切到设置页点保存。
    /// 写盘失败不影响本次会话内的内存状态，故忽略保存结果。
    /// </summary>
    private void PersistSettings()
    {
        if (_settingsPath is null)
            return;

        _ = SettingsManager.Save(_settingsPath, _settings);
    }

    public ICommand ApplySelectedModeCommand { get; }

    public ICommand ReadCurrentCommand { get; }

    public async Task ApplySelectedModeAsync()
    {
        if (SelectedMode is null)
        {
            StatusText = "失败：未选择模式。";
            return;
        }

        bool verify = VerifyAfterApply;

        IsBusy = true;
        StatusText = verify ? "正在应用并校验..." : "正在应用...";

        try
        {
            EcMode mode = SelectedMode;
            ApplyResult result = await Task.Run(() => _ecService.Apply(mode, verify));
            StatusText = result.Success ? "成功：" + result.Message : "失败：" + result.Message;
        }
        catch (Exception ex)
        {
            StatusText = "失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ReadCurrentAsync()
    {
        if (SelectedMode is null)
        {
            StatusText = "失败：未选择模式。";
            return;
        }

        IsBusy = true;
        StatusText = "正在读取 EC...";
        CurrentResults.Clear();

        try
        {
            IReadOnlyList<EcItemResult> results = await Task.Run(() => _ecService.ReadCurrent(SelectedMode));

            foreach (EcItemResult result in results)
                CurrentResults.Add(result);

            StatusText = "读取完成。";
        }
        catch (Exception ex)
        {
            StatusText = "失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
