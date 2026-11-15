using System.Text.Json;
using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Persists and loads <see cref="TrayIconSettings"/> as JSON in the user's local application data folder.
/// </summary>
public sealed class TrayIconSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsFilePath;

    public TrayIconSettingsStore(string? settingsFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(settingsFilePath))
        {
            _settingsFilePath = settingsFilePath;
            return;
        }

        string appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PCMonitor");
        _settingsFilePath = Path.Combine(appDataDir, "tray-settings.json");
    }

    public TrayIconSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return TrayIconSettings.Default;
            }

            string json = File.ReadAllText(_settingsFilePath);
            return JsonSerializer.Deserialize<TrayIconSettings>(json, SerializerOptions) ?? TrayIconSettings.Default;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return TrayIconSettings.Default;
        }
    }

    public void Save(TrayIconSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        string? directory = Path.GetDirectoryName(_settingsFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(settings, SerializerOptions);
        File.WriteAllText(_settingsFilePath, json);
    }
}
