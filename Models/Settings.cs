using System.IO;
using System.Text.Json;

namespace WinFluidScroll.Models;

/// <summary>
/// Application settings model with JSON persistence.
/// </summary>
public class Settings
{
    private static readonly string SettingsFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "WinFluidScroll"
    );
    private static readonly string SettingsPath = Path.Combine(SettingsFolder, "settings.json");

    // Scroll parameters
    public int StepSize { get; set; } = 120;
    public int AnimationTime { get; set; } = 300;
    public int AccelerationDelta { get; set; } = 80;
    public int AccelerationMax { get; set; } = 5;
    public bool UseEasing { get; set; } = true;
    public bool SmoothHorizontal { get; set; } = true;
    public bool ReverseDirection { get; set; } = false;

    // App settings
    public bool ShowSettingsOnStartup { get; set; } = true;

    public static Settings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<Settings>(json) ?? new Settings();
            }
        }
        catch
        {
            // Ignore errors, return defaults
        }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsFolder);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Ignore save errors
        }
    }

    public void Reset()
    {
        StepSize = 120;
        AnimationTime = 300;
        AccelerationDelta = 80;
        AccelerationMax = 5;
        UseEasing = true;
        SmoothHorizontal = true;
        ReverseDirection = false;
    }

    public Settings Clone()
    {
        return new Settings
        {
            StepSize = StepSize,
            AnimationTime = AnimationTime,
            AccelerationDelta = AccelerationDelta,
            AccelerationMax = AccelerationMax,
            UseEasing = UseEasing,
            SmoothHorizontal = SmoothHorizontal,
            ReverseDirection = ReverseDirection,
            ShowSettingsOnStartup = ShowSettingsOnStartup
        };
    }
}
