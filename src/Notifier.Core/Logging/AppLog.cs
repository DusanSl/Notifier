using System.Text;

namespace Notifier.Core.Logging;

/// <summary>
/// Lokalni log jedne aplikacije. Kad pređe 1 MB, stari sadržaj ide u .old fajl.
/// </summary>
public sealed class AppLog
{
    private const long MaxFileBytes = 1024 * 1024;

    private readonly object _sync = new();
    private readonly string _filePath;

    public AppLog(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
    }

    public void Write(string message)
    {
        try
        {
            lock (_sync)
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                var info = new FileInfo(_filePath);
                if (info.Exists && info.Length >= MaxFileBytes)
                    File.Move(_filePath, _filePath + ".old", overwrite: true);

                File.AppendAllText(
                    _filePath,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} {message}{Environment.NewLine}",
                    Encoding.UTF8);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // logovanje ne sme da obori aplikaciju
        }
    }
}
