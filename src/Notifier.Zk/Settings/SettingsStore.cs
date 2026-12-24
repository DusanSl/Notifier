using System.IO;
using System.Text.Json;
using Notifier.Zk.Logic;

namespace Notifier.Zk.Settings;

public sealed class SettingsStore
{
    public const int MinIntervalSeconds = 5;
    public const int MaxIntervalSeconds = 86400;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _filePath;

    public SettingsStore(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
    }

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ZkNotifier",
        "settings.json");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
                return new AppSettings();

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_filePath), JsonOptions);

            return settings is not null && TryValidate(settings, out _) ? settings : new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var normalized = settings with { BaseUrl = settings.BaseUrl.Trim().TrimEnd('/') };

        var tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(normalized, JsonOptions));
        File.Move(tempPath, _filePath, overwrite: true);
    }

    public static bool TryValidate(AppSettings settings, out List<string> errors)
    {
        errors = new List<string>();

        if (!UrlPolicy.TryValidateServiceUrl(settings.BaseUrl, out _, out var urlError))
            errors.Add(urlError!);

        if (settings.IntervalSeconds < MinIntervalSeconds || settings.IntervalSeconds > MaxIntervalSeconds)
            errors.Add($"Interval mora biti između {MinIntervalSeconds} i {MaxIntervalSeconds} sekundi.");

        return errors.Count == 0;
    }
}