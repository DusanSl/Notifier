using System.Drawing;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Notifier.Licence.Tray;

/// <summary>
/// Učitava ikonicu aplikacije za WPF prozore. Prvo koristi najveći ulaz iz
/// ugrađenog app.ico fajla (da 56 px sličica u About dijalogu ne bi bila
/// uvećan 32 px HICON), a ako to ne uspe, pada na ikonicu iz .exe-a.
/// </summary>
internal static class AppIcon
{
    private const string ResourceName = "Notifier.Licence.Assets.app.ico";
    private static System.Windows.Media.ImageSource? _cached;

    public static System.Windows.Media.ImageSource Load()
    {
        if (_cached is not null)
            return _cached;

        if (TryLoadFromResource(out var resourceIcon))
        {
            _cached = resourceIcon;
            return _cached!;
        }

        if (TryLoadFromExecutable(out var executableIcon))
        {
            _cached = executableIcon;
            return _cached!;
        }

        var empty = BitmapSource.Create(
            1, 1, 96, 96,
            System.Windows.Media.PixelFormats.Bgra32,
            null,
            new byte[4],
            4);
        empty.Freeze();
        _cached = empty;
        return _cached;
    }

    private static bool TryLoadFromResource(out System.Windows.Media.ImageSource? source)
    {
        source = null;

        try
        {
            using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream(ResourceName);
            if (stream is null)
                return false;

            var decoder = new IconBitmapDecoder(
                stream,
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);
            var frame = decoder.Frames
                .OrderByDescending(item => item.PixelWidth)
                .ThenByDescending(item => item.PixelHeight)
                .FirstOrDefault();
            if (frame is null)
                return false;

            if (frame.CanFreeze)
                frame.Freeze();
            source = frame;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryLoadFromExecutable(out System.Windows.Media.ImageSource? source)
    {
        source = null;

        try
        {
            var processPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(processPath))
                return false;

            using var icon = Icon.ExtractAssociatedIcon(processPath);
            if (icon is null)
                return false;

            var bitmap = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();
            source = bitmap;
            return true;
        }
        catch
        {
            // ako iz nekog razloga ne uspe, koristi se prazna sličica
            return false;
        }
    }
}
