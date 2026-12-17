using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace Notifier.Licence.Tray;

/// <summary>
/// Eksplicitna stanja ikonice. Ranije su boja, broj i prelivanje preko 99
/// bili skriveni u nullable count-u i switch fallback-u.
/// </summary>
internal enum TrayIconState
{
    Initial,
    Zero,
    Low,
    High,
    Overflow,
    Paused,
    Error
}

/// <summary>
/// Crta ikonicu na virtuelnoj mreži 32x32, tako da ista umetnost može da se
/// koristi i za tray (32 px) i za više rezolucija u app.ico fajlu.
/// </summary>
internal static class TrayIconArtwork
{
    public const int NativeSize = 32;

    private const int HighCountThreshold = 10;
    private const int OverflowThreshold = 100;

    public static TrayIconState ResolveState(int? count, bool paused, bool lastPollFailed)
    {
        if (paused)
            return TrayIconState.Paused;
        if (lastPollFailed)
            return TrayIconState.Error;

        return StateForCount(count);
    }

    public static TrayIconState StateForCount(int? count)
    {
        if (count is null)
            return TrayIconState.Initial;

        if (count.Value < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                count,
                "Broj licenci ne može biti negativan.");
        }

        return count.Value switch
        {
            0 => TrayIconState.Zero,
            < HighCountThreshold => TrayIconState.Low,
            < OverflowThreshold => TrayIconState.High,
            _ => TrayIconState.Overflow
        };
    }

    /// <summary>
    /// Tekst koji se crta ispod ključa. Ovo je ujedno i deo ključa za keširanje
    /// ikonice, pa npr. 100 i 101 ne prave novo crtanje jer oba prikazuju "99+".
    /// </summary>
    public static string? GetBadgeText(TrayIconState state, int? count)
    {
        switch (state)
        {
            case TrayIconState.Initial:
            case TrayIconState.Paused:
            case TrayIconState.Error:
                return null;
            case TrayIconState.Zero:
                RequireCount(state, count, 0, 0);
                return "0";
            case TrayIconState.Low:
                RequireCount(state, count, 1, 9);
                return count!.Value.ToString(CultureInfo.InvariantCulture);
            case TrayIconState.High:
                RequireCount(state, count, 10, 99);
                return count!.Value.ToString(CultureInfo.InvariantCulture);
            case TrayIconState.Overflow:
                RequireCount(state, count, OverflowThreshold, int.MaxValue);
                return "99+";
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, "Nepoznato stanje ikonice.");
        }
    }

    public static Bitmap Render(int size, TrayIconState state, int? count)
    {
        if (size is <= 0 or > 256)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size),
                size,
                "Veličina ikonice mora biti između 1 i 256 piksela.");
        }

        var badge = GetBadgeText(state, count);
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);

        try
        {
            using var g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            if (size != NativeSize)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / (float)NativeSize, size / (float)NativeSize);
            }

            Draw(g, state, badge);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static void Draw(Graphics g, TrayIconState state, string? badge)
    {
        switch (state)
        {
            case TrayIconState.Initial:
                DrawBase(g, Color.FromArgb(15, 118, 110));
                DrawKey(g);
                break;
            case TrayIconState.Zero:
            case TrayIconState.Low:
            case TrayIconState.High:
            case TrayIconState.Overflow:
                var background = state switch
                {
                    TrayIconState.Zero => Color.FromArgb(22, 163, 74),
                    TrayIconState.Low => Color.FromArgb(229, 106, 22),
                    _ => Color.FromArgb(220, 38, 38)
                };
                DrawBase(g, background);
                DrawKey(g);
                DrawNumber(g, badge!);
                break;
            case TrayIconState.Error:
                DrawBase(g, Color.FromArgb(107, 114, 128));
                DrawCenteredGlyph(g, "!", 19f);
                break;
            case TrayIconState.Paused:
                DrawBase(g, Color.FromArgb(107, 114, 128));
                using (var brush = new SolidBrush(Color.White))
                {
                    g.FillRectangle(brush, 10, 8, 4, 16);
                    g.FillRectangle(brush, 18, 8, 4, 16);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, "Nepoznato stanje ikonice.");
        }
    }

    private static void RequireCount(TrayIconState state, int? count, int min, int max)
    {
        if (count is null || count.Value < min || count.Value > max)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                count,
                $"Stanje {state} zahteva broj između {min} i {max}.");
        }
    }

    private static void DrawBase(Graphics g, Color color)
    {
        using var path = RoundedRect(new RectangleF(1, 1, 30, 30), 7f);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>
    /// Beli ključ preko gornjeg dela pločice, da se ikonica jasno razlikuje
    /// od drugih aplikacija koje samo prikazuju broj.
    /// </summary>
    private static void DrawKey(Graphics g)
    {
        using var pen = new Pen(Color.White, 2.1f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        // Glava ključa (prsten)
        g.DrawEllipse(pen, 4.6f, 4.2f, 7.4f, 7.4f);
        // Vrat ključa
        g.DrawLine(pen, 11.8f, 7.9f, 25.5f, 7.9f);
        // Zupci
        g.DrawLine(pen, 18.8f, 7.9f, 18.8f, 11.8f);
        g.DrawLine(pen, 23.2f, 7.9f, 23.2f, 11.2f);
    }

    private static void DrawNumber(Graphics g, string text)
    {
        var fontSize = text.Length switch
        {
            <= 1 => 17f,
            2 => 13.5f,
            _ => 9f
        };

        using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(
            text,
            font,
            Brushes.White,
            new RectangleF(2, 12, 28, 18),
            format);
    }

    private static void DrawCenteredGlyph(Graphics g, string text, float fontSize)
    {
        using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(text, font, Brushes.White, new RectangleF(0, 1, 32, 31), format);
    }
}
