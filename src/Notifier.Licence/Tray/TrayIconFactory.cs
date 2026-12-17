using System.Drawing;
using System.Runtime.InteropServices;

namespace Notifier.Licence.Tray;

/// <summary>
/// Pravi tray ikonicu od zajedničke umetnosti u <see cref="TrayIconArtwork"/>.
/// </summary>
internal static class TrayIconFactory
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon Create(int? count, TrayIconState state)
    {
        using var bitmap = TrayIconArtwork.Render(TrayIconArtwork.NativeSize, state, count);
        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }
}
