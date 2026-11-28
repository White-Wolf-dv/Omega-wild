using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace OmegaWild.Models;

public sealed record DarkThemePreset(
    string Id,
    string Name,
    string BackgroundHex,
    string SurfaceHex,
    string HeaderHex,
    string BorderHex
);

public sealed class UserThemeSettings
{
    public string DarkPresetId { get; set; } = "github";
    public string AccentHex { get; set; } = "#58A6FF";
    public bool ScrollSyncEnabled { get; set; } = true;
    public bool RtlPreviewEnabled { get; set; } = false;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "OmegaWild",
        "settings.json");

    public static IReadOnlyList<DarkThemePreset> Presets { get; } =
    [
        new("github",   "GitHub",   "#0D1117", "#161B22", "#131820", "#30363D"),
        new("obsidian", "Obsidian", "#09090B", "#121216", "#0E0E12", "#27272A"),
        new("dracula",  "Dracula",  "#1A1B26", "#24283B", "#1F2335", "#3B4261"),
        new("slate",    "Slate",    "#0F172A", "#1E293B", "#162033", "#334155")
    ];

    public static DarkThemePreset GetPreset(string id)
    {
        foreach (var preset in Presets)
        {
            if (string.Equals(preset.Id, id, StringComparison.OrdinalIgnoreCase))
                return preset;
        }
        return Presets[0];
    }

    public static UserThemeSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<UserThemeSettings>(json) ?? new UserThemeSettings();
            }
        }
        catch
        {
            // Fallback to defaults if config file is corrupted
        }
        return new UserThemeSettings();
    }

    public void Save()
    {
        try
        {
            string? dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Ignore IO errors on save
        }
    }
}
