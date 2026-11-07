using System.Text.Json;
using System.Text.Json.Serialization;
using ECController.Core.Models;

namespace ECController.Core.Config;

public static class SettingsManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
            return new AppSettings();

        try
        {
            string json = File.ReadAllText(path);
            AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);

            if (settings is null)
                return new AppSettings();

            settings.Normalize();
            return settings;
        }
        catch (Exception)
        {
            BackupBrokenFile(path);
            return new AppSettings();
        }
    }

    public static bool Save(string path, AppSettings settings)
    {
        if (settings is null)
            return false;

        settings.Normalize();

        string temp = path + ".tmp";

        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, JsonOptions));

            if (File.Exists(path))
                File.Delete(path);

            File.Move(temp, path);
            return true;
        }
        catch
        {
            try
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
            catch
            {
                // best effort cleanup
            }

            return false;
        }
    }

    private static void BackupBrokenFile(string path)
    {
        try
        {
            string backup = path + ".bad";

            if (File.Exists(backup))
                File.Delete(backup);

            File.Move(path, backup);
        }
        catch
        {
            // best effort
        }
    }
}
