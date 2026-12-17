using System.Drawing;
using System.IO;
using System.Windows.Media.Imaging;
using Notifier.Licence.Tray;

namespace Notifier.Licence.Tests;

public class TrayIconTests
{
    [Theory]
    [InlineData(null, false, false, (int)TrayIconState.Initial)]
    [InlineData(0, false, false, (int)TrayIconState.Zero)]
    [InlineData(1, false, false, (int)TrayIconState.Low)]
    [InlineData(9, false, false, (int)TrayIconState.Low)]
    [InlineData(10, false, false, (int)TrayIconState.High)]
    [InlineData(99, false, false, (int)TrayIconState.High)]
    [InlineData(100, false, false, (int)TrayIconState.Overflow)]
    [InlineData(101, false, false, (int)TrayIconState.Overflow)]
    [InlineData(int.MaxValue, false, false, (int)TrayIconState.Overflow)]
    [InlineData(null, false, true, (int)TrayIconState.Error)]
    [InlineData(5, false, true, (int)TrayIconState.Error)]
    [InlineData(null, true, false, (int)TrayIconState.Paused)]
    [InlineData(5, true, false, (int)TrayIconState.Paused)]
    [InlineData(5, true, true, (int)TrayIconState.Paused)]
    public void ResolveState_CoversAllVisibleStates(
        int? count,
        bool paused,
        bool lastPollFailed,
        int expectedState)
    {
        Assert.Equal(
            (TrayIconState)expectedState,
            TrayIconArtwork.ResolveState(count, paused, lastPollFailed));
    }

    [Fact]
    public void StateForCount_RejectsNegativeCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TrayIconArtwork.StateForCount(-1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TrayIconArtwork.ResolveState(-1, paused: false, lastPollFailed: false));
    }

    [Theory]
    [InlineData((int)TrayIconState.Initial, null, null)]
    [InlineData((int)TrayIconState.Zero, 0, "0")]
    [InlineData((int)TrayIconState.Low, 1, "1")]
    [InlineData((int)TrayIconState.Low, 9, "9")]
    [InlineData((int)TrayIconState.High, 10, "10")]
    [InlineData((int)TrayIconState.High, 99, "99")]
    [InlineData((int)TrayIconState.Overflow, 100, "99+")]
    [InlineData((int)TrayIconState.Overflow, 101, "99+")]
    [InlineData((int)TrayIconState.Overflow, int.MaxValue, "99+")]
    [InlineData((int)TrayIconState.Paused, 5, null)]
    [InlineData((int)TrayIconState.Error, 5, null)]
    public void GetBadgeText_ReturnsExpectedLabel(
        int state,
        int? count,
        string? expected)
    {
        Assert.Equal(expected, TrayIconArtwork.GetBadgeText((TrayIconState)state, count));
    }

    [Theory]
    [InlineData((int)TrayIconState.Zero, 1)]
    [InlineData((int)TrayIconState.Low, null)]
    [InlineData((int)TrayIconState.Low, 0)]
    [InlineData((int)TrayIconState.Low, 10)]
    [InlineData((int)TrayIconState.High, 9)]
    [InlineData((int)TrayIconState.High, 100)]
    [InlineData((int)TrayIconState.Overflow, 99)]
    public void GetBadgeText_RejectsMismatchedCount(int state, int? count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TrayIconArtwork.GetBadgeText((TrayIconState)state, count));
    }

    [Fact]
    public void UnknownState_IsRejected_NotTreatedAsNormal()
    {
        var unknown = (TrayIconState)999;

        Assert.Throws<ArgumentOutOfRangeException>(
            () => TrayIconArtwork.GetBadgeText(unknown, null));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TrayIconArtwork.Render(TrayIconArtwork.NativeSize, unknown, null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(257)]
    public void Render_RejectsInvalidSize(int size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TrayIconArtwork.Render(size, TrayIconState.Initial, null));
    }

    [Fact]
    public void TrayIconFactory_CreatesIconForEveryState()
    {
        var cases = new (int? Count, TrayIconState State)[]
        {
            (null, TrayIconState.Initial),
            (0, TrayIconState.Zero),
            (5, TrayIconState.Low),
            (10, TrayIconState.High),
            (150, TrayIconState.Overflow),
            (5, TrayIconState.Paused),
            (5, TrayIconState.Error)
        };

        foreach (var (count, state) in cases)
        {
            using var icon = TrayIconFactory.Create(count, state);
            Assert.Equal(TrayIconArtwork.NativeSize, icon.Width);
            Assert.Equal(TrayIconArtwork.NativeSize, icon.Height);
        }
    }

    [Fact]
    public void CheckedInProjectIcon_HasExpectedFrames_AndMatchesTrayArtwork()
    {
        var iconPath = Path.Combine(
            FindRepoRoot(),
            "src",
            "Notifier.Licence",
            "Assets",
            "app.ico");
        var frames = ReadIco(File.ReadAllBytes(iconPath));

        Assert.Equal(
            IconFile.ProjectIconSizes.OrderBy(size => size),
            frames.Select(frame => frame.Width).OrderBy(size => size));
        Assert.All(frames, frame =>
        {
            Assert.Equal(frame.Width, frame.Height);
            Assert.Equal(32, frame.BitCount);

            using var bitmap = DecodePng(frame.Png);
            Assert.Equal(frame.Width, bitmap.Width);
            Assert.Equal(frame.Height, bitmap.Height);
        });

        var nativeFrame = Assert.Single(frames, frame => frame.Width == TrayIconArtwork.NativeSize);
        using var checkedIn = DecodePng(nativeFrame.Png);
        using var rendered = TrayIconArtwork.Render(
            TrayIconArtwork.NativeSize,
            TrayIconState.Initial,
            count: null);
        AssertSamePixels(rendered, checkedIn);
    }

    [Fact]
    public void IconFile_RejectsInvalidFrameLists()
    {
        Assert.Throws<ArgumentException>(
            () => IconFile.Create(Array.Empty<int>(), TrayIconState.Initial));
        Assert.Throws<ArgumentException>(
            () => IconFile.Create(new[] { 16, 16 }, TrayIconState.Initial));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => IconFile.Create(new[] { 257 }, TrayIconState.Initial));
    }

    [Fact]
    public void AppIcon_Load_ReturnsLargestEmbeddedFrame()
    {
        Exception? error = null;
        System.Windows.Media.ImageSource? source = null;
        var thread = new Thread(() =>
        {
            try
            {
                source = AppIcon.Load();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(10)));
        Assert.Null(error);

        var bitmap = Assert.IsAssignableFrom<BitmapSource>(source);
        Assert.Equal(256, bitmap.PixelWidth);
        Assert.Equal(256, bitmap.PixelHeight);
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Notifier.sln")))
                return dir.FullName;
        }

        throw new DirectoryNotFoundException("Notifier.sln nije pronađen iznad test output foldera.");
    }

    private static IReadOnlyList<IcoFrame> ReadIco(byte[] bytes)
    {
        Assert.True(bytes.Length >= 6);
        Assert.Equal((ushort)0, BitConverter.ToUInt16(bytes, 0));
        Assert.Equal((ushort)1, BitConverter.ToUInt16(bytes, 2));

        var count = BitConverter.ToUInt16(bytes, 4);
        var frames = new List<IcoFrame>(count);
        for (var i = 0; i < count; i++)
        {
            var entry = 6 + i * 16;
            var width = bytes[entry] == 0 ? 256 : bytes[entry];
            var height = bytes[entry + 1] == 0 ? 256 : bytes[entry + 1];
            var bitCount = BitConverter.ToUInt16(bytes, entry + 6);
            var size = (int)BitConverter.ToUInt32(bytes, entry + 8);
            var offset = (int)BitConverter.ToUInt32(bytes, entry + 12);

            Assert.InRange(offset, 0, bytes.Length);
            Assert.InRange(size, 0, bytes.Length - offset);

            var png = bytes.AsSpan(offset, size).ToArray();
            Assert.True(png.Length >= 8);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
            frames.Add(new IcoFrame(width, height, bitCount, png));
        }

        return frames;
    }

    private static Bitmap DecodePng(byte[] png)
    {
        using var stream = new MemoryStream(png);
        using var decoded = new Bitmap(stream);
        return new Bitmap(decoded);
    }

    private static void AssertSamePixels(Bitmap expected, Bitmap actual)
    {
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        for (var y = 0; y < expected.Height; y++)
        {
            for (var x = 0; x < expected.Width; x++)
            {
                var expectedPixel = expected.GetPixel(x, y);
                var actualPixel = actual.GetPixel(x, y);

                Assert.Equal(expectedPixel.A, actualPixel.A);
                if (expectedPixel.A == 0)
                    continue;

                // PNG encode/decode kroz GDI+ ume da zaokruži kanal za 1 na
                // poluprovidnim ivicama; boja ispod potpuno providnih piksela
                // nije vidljiva, pa je ne poredimo.
                Assert.InRange(
                    Math.Abs(expectedPixel.R - actualPixel.R),
                    0,
                    1);
                Assert.InRange(
                    Math.Abs(expectedPixel.G - actualPixel.G),
                    0,
                    1);
                Assert.InRange(
                    Math.Abs(expectedPixel.B - actualPixel.B),
                    0,
                    1);
            }
        }
    }

    private sealed record IcoFrame(int Width, int Height, int BitCount, byte[] Png);
}
