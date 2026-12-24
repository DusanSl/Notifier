namespace Notifier.Core.Settings;

/// <summary>
/// Čuva podešavanja u JSON fajlu. Ako fajla nema ili nije ispravan, važe podrazumevana.
/// </summary>
public sealed class SettingsStore<TSettings> where TSettings : NotifierSettings, new()
{
    private readonly string _filePath;

    public SettingsStore(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
    }

    public TSettings Load()
    {
        var settings = JsonFile.Read<TSettings>(_filePath);
        return settings is not null && settings.Validate().Count == 0 ? settings : new TSettings();
    }

    public void Save(TSettings settings) => JsonFile.Write(_filePath, settings);
}
