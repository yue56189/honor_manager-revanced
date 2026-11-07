using System.Collections.ObjectModel;
using System.Windows.Input;
using ECController.Core.Models;
using ECController.Core.Remote;
using ECController.Core.Services;

namespace ECController.App.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly EcService _ecService;
    private readonly IRemoteTransport _remoteTransport;

    private EcGroup? _selectedGroup;
    private EcMode? _selectedMode;
    private bool _isBusy;
    private string _statusText = "就绪";

    public MainViewModel(EcService ecService, IRemoteTransport remoteTransport, ParseResult parse)
    {
        _ecService = ecService ?? throw new ArgumentNullException(nameof(ecService));
        _remoteTransport = remoteTransport ?? throw new ArgumentNullException(nameof(remoteTransport));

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

    public ICommand ApplySelectedModeCommand { get; }

    public ICommand ReadCurrentCommand { get; }

    public async Task ApplySelectedModeAsync()
    {
        if (SelectedMode is null)
        {
            StatusText = "失败：未选择模式。";
            return;
        }

        IsBusy = true;
        StatusText = "正在应用并校验...";

        try
        {
            ApplyResult result = await Task.Run(() => _ecService.Apply(SelectedMode));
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
