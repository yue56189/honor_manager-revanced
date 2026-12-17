using ECController.Core.Config;
using ECController.Core.Models;

namespace ECController.Core.Tests;

public sealed class SettingsManagerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ECController.Tests", Guid.NewGuid().ToString("N"));

    public SettingsManagerTests()
    {
        Directory.CreateDirectory(_dir);
    }

    [Fact]
    public void Load_returns_defaults_when_file_missing()
    {
        AppSettings s = SettingsManager.Load(Path.Combine(_dir, "missing.json"));

        Assert.False(s.AutoStart);
        Assert.False(s.ApplyOnBoot);
        Assert.False(s.VerifyAfterApply);
        Assert.Equal(5, s.BootDelaySeconds);
    }

    [Fact]
    public void VerifyAfterApply_defaults_to_false_when_key_is_missing()
    {
        string path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"AutoStart\": true }");

        AppSettings s = SettingsManager.Load(path);

        Assert.True(s.AutoStart);
        Assert.False(s.VerifyAfterApply);
    }

    [Fact]
    public void VerifyAfterApply_roundtrips()
    {
        string path = Path.Combine(_dir, "settings.json");

        Assert.True(SettingsManager.Save(path, new AppSettings { VerifyAfterApply = true }));

        AppSettings loaded = SettingsManager.Load(path);

        Assert.True(loaded.VerifyAfterApply);
    }

    [Fact]
    public void Save_then_load_roundtrips_values()
    {
        string path = Path.Combine(_dir, "settings.json");
        var settings = new AppSettings { AutoStart = true, BootDelaySeconds = 20 };

        Assert.True(SettingsManager.Save(path, settings));

        AppSettings loaded = SettingsManager.Load(path);

        Assert.True(loaded.AutoStart);
        Assert.Equal(20, loaded.BootDelaySeconds);
    }

    [Fact]
    public void Load_backs_up_corrupt_file_and_returns_defaults()
    {
        string path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{not json");

        AppSettings s = SettingsManager.Load(path);

        Assert.False(s.AutoStart);
        Assert.True(File.Exists(path + ".bad"));
    }

    [Fact]
    public void Normalize_clamps_boot_delay_to_valid_range()
    {
        string path = Path.Combine(_dir, "settings.json");
        var settings = new AppSettings { BootDelaySeconds = 999 };

        SettingsManager.Save(path, settings);

        AppSettings loaded = SettingsManager.Load(path);

        Assert.True(loaded.BootDelaySeconds <= 300);
        Assert.True(loaded.BootDelaySeconds >= 0);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, true);
        }
        catch
        {
            // test cleanup best-effort
        }
    }
}
