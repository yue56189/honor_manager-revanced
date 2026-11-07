namespace ECController.Core.Models;

public enum ThemePreference
{
    System,
    Light,
    Dark
}

public sealed class AppSettings
{
    public ThemePreference Theme { get; set; } = ThemePreference.System;

    public bool AutoStart { get; set; }

    public bool ApplyOnBoot { get; set; }

    public int BootDelaySeconds { get; set; } = 5;

    public List<BootSelection> BootSelections { get; set; } = new();

    public int WaitTimeMs { get; set; } = 5;

    public bool CloseToTray { get; set; } = true;

    public void Normalize()
    {
        BootDelaySeconds = Math.Clamp(BootDelaySeconds, 0, 300);
        WaitTimeMs = Math.Clamp(WaitTimeMs, 0, 1000);

        BootSelections = BootSelections
            .Where(s => !string.IsNullOrWhiteSpace(s.Group) && !string.IsNullOrWhiteSpace(s.Mode))
            .GroupBy(s => s.Group, StringComparer.Ordinal)
            .Select(g => g.First())
            .Take(16)
            .ToList();
    }
}
