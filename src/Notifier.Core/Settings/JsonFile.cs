using System.Text.Json;

namespace Notifier.Core.Settings;

/// <summary>
/// Čitanje i upis malih JSON fajlova u %AppData%.
/// </summary>
public static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Putanja %AppData%\{appFolder}\{fileName}.</summary>
    public static string PathInAppData(string appFolder, string fileName) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        appFolder,
        fileName);

    /// <summary>Vraća null ako fajl ne postoji, nije dostupan ili nije ispravan.</summary>
    public static T? Read<T>(string path) where T : class
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options)
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Upisuje preko privremenog fajla, pa prekid usred upisa ne ostavlja pola fajla.
    /// </summary>
    public static void Write<T>(string path, T value) where T : class
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(value, Options));
        File.Move(tempPath, path, overwrite: true);
    }
}
