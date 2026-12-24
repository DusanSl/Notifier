using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Notifier.MiniBiz.Tray;

/// <summary>
/// Crta tray ikonicu u obliku fakture (list sa savijenim uglom) i brojem na njoj, da se
/// razlikuje od Licence ključa. Plava = ima faktura, zelena = nema ih, siva sa „!“ = greška.
/// </summary>
internal static class TrayIconFactory
{
    private const int Size = 32;
    private const int Fold = 9;

    private static readonly Color Waiting = Color.FromArgb(37, 99, 235);
    private static readonly Color Empty = Color.FromArgb(22, 163, 74);
    private static readonly Color Inactive = Color.FromArgb(107, 114, 128);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>Ikonica pre prve provere, dok broj još nije poznat.</summary>
    public static Icon CreateUnknown() => Create(string.Empty, Inactive);

    public static Icon CreateError() => Create("!", Inactive);

    public static Icon CreateCount(int count) =>
        Create(count > 99 ? "99+" : count.ToString(), count == 0 ? Empty : Waiting);

    private static Icon Create(string text, Color color)
    {
        using var bitmap = new Bitmap(Size, Size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            DrawSheet(g, color);
            DrawText(g, text);
        }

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

    private static void DrawSheet(Graphics g, Color color)
    {
        const int left = 2, top = 0, right = Size - 2, bottom = Size;

        using var sheet = new SolidBrush(color);
        g.FillPolygon(sheet, new[]
        {
            new Point(left, top),
            new Point(right - Fold, top),
            new Point(right, top + Fold),
            new Point(right, bottom),
            new Point(left, bottom)
        });

        using var fold = new SolidBrush(Color.FromArgb(150, Color.White));
        g.FillPolygon(fold, new[]
        {
            new Point(right - Fold, top),
            new Point(right, top + Fold),
            new Point(right - Fold, top + Fold)
        });
    }

    private static void DrawText(Graphics g, string text)
    {
        var fontSize = text.Length switch
        {
            <= 1 => 23f,
            2 => 19f,
            _ => 13f
        };

        using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
        };
        g.DrawString(text, font, Brushes.White, new RectangleF(2, 6, Size - 4, Size - 6), format);
    }
}
