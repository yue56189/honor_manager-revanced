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

    public ICommand SaveCommand { get; }

    public void Save()
    {
        SettingsManager.Save(_settingsPath, _settings);
        _startupManager.Apply(_settings.AutoStart);
    }
}
