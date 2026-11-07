using System.Windows.Input;
using ECController.Core.Config;
using ECController.Core.Models;

namespace ECController.App.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly string _settingsPath;

    public SettingsViewModel(AppSettings settings, string settingsPath)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settingsPath = settingsPath;
        SaveCommand = new RelayCommand(Save);
    }

    public ThemePreference Theme
    {
        get => _settings.Theme;
        set
        {
            if (_settings.Theme != value)
            {
                _settings.Theme = value;
                OnPropertyChanged();
            }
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
}
