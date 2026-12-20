using System.IO;
using System.Text.Json;
using Notch2027.Models;

namespace Notch2027.Services;

public class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;

    public AppSettings Current { get; private set; }

    public event Action? SettingsChanged;

    public SettingsService()
    {
        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Notch2027");
        Directory.CreateDirectory(appData);
        _settingsPath = Path.Combine(appData, "settings.json");
        Current = Load();
    }

    private AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    // Ensure all known feature keys exist
                    var defaults = new AppSettings();
                    foreach (var kv in defaults.EnabledFeatures)
                    {
                        loaded.EnabledFeatures.TryAdd(kv.Key, kv.Value);
                    }
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults if file is corrupted
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(_settingsPath, json);
        }
        catch
        {
            // Ignore transient IO issues
        }

        SettingsChanged?.Invoke();
    }
}
