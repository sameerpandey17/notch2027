using System.IO;
using System.Text.Json;

namespace Notch2027.Services;

public record WidgetRect(double X, double Y, double W, double H);

/// <summary>
/// Saves and loads normalized (0..1) widget positions and sizes for the dynamic desktop bento canvas.
/// </summary>
public class LayoutService
{
    private readonly string _path;
    public Dictionary<string, WidgetRect> Rects { get; private set; }

    public LayoutService()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Notch2027");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "layout.json");
        Rects = Load();
    }

    public static Dictionary<string, WidgetRect> GetDefaults() => new()
    {
        // Row 1 (0.00 -> 0.21)
        ["Date"]      = new(0.000, 0.000, 0.345, 0.205),
        ["BrainDump"] = new(0.358, 0.000, 0.642, 0.205),

        // Row 2 (0.225 -> 0.685)
        ["Plan"]      = new(0.000, 0.225, 0.330, 0.455),
        ["Water"]     = new(0.343, 0.225, 0.168, 0.235),
        ["Sleep"]     = new(0.524, 0.225, 0.168, 0.235),
        ["Move"]      = new(0.343, 0.478, 0.349, 0.202),
        ["Habits"]    = new(0.705, 0.225, 0.295, 0.455),

        // Row 3 (0.70 -> 1.00)
        ["Reading"]   = new(0.000, 0.700, 0.222, 0.295),
        ["CheckIn"]   = new(0.235, 0.700, 0.245, 0.295),
        ["Streaks"]   = new(0.493, 0.700, 0.245, 0.295),
        ["OneLine"]   = new(0.751, 0.700, 0.249, 0.295)
    };

    private Dictionary<string, WidgetRect> Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, WidgetRect>>(File.ReadAllText(_path));
                if (loaded != null && loaded.Count > 0)
                {
                    foreach (var kv in GetDefaults())
                        loaded.TryAdd(kv.Key, kv.Value);
                    return loaded;
                }
            }
        }
        catch { }
        return GetDefaults();
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(Rects, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public void Reset()
    {
        Rects = GetDefaults();
        Save();
    }
}
