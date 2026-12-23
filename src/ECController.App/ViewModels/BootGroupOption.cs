using ECController.Core.Models;

namespace ECController.App.ViewModels;

/// <summary>「开机应用」页的一个功能组选项：勾选后登录后自动应用所选模式。</summary>
public sealed class BootGroupOption : ViewModelBase
{
    private bool _isEnabled;
    private string? _selectedMode;

    public BootGroupOption(EcGroup group, BootSelection? selection)
    {
        GroupName = group.Name;
        ModeNames = group.Modes
            .Select(m => m.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToList();

        _isEnabled = selection is not null;
        _selectedMode = selection?.Mode ?? DefaultMode();
    }

    /// <summary>功能组名（对应 <see cref="BootSelection.Group"/>）。</summary>
    public string GroupName { get; }

    /// <summary>该功能组下的可选模式名。</summary>
    public IReadOnlyList<string> ModeNames { get; }

    /// <summary>是否勾选登录后自动应用本组。</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set => Set(ref _isEnabled, value);
    }

    /// <summary>勾选后要应用的模式名（对应 <see cref="BootSelection.Mode"/>）。</summary>
    public string? SelectedMode
    {
        get => _selectedMode;
        set => Set(ref _selectedMode, value);
    }

    private string? DefaultMode()
    {
        return ModeNames.FirstOrDefault(n =>
            string.Equals(n, ModeGroupViewModel.DefaultModeName, StringComparison.OrdinalIgnoreCase))
            ?? ModeNames.FirstOrDefault();
    }
}
