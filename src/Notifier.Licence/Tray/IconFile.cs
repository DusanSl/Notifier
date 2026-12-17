using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace Notifier.Licence.Tray;

/// <summary>
/// Pravi višerezolucijski .ico fajl od iste umetnosti koju koristi tray ikonica.
/// </summary>
internal static class IconFile
{
    public static IReadOnlyList<int> ProjectIconSizes { get; } = new[]
    {
        16, 20, 24, 32, 40, 48, 64, 256
    };

    public static byte[] Create(TrayIconState state, int? count = null)
    {
        return Create(ProjectIconSizes, state, count);
    }

    public static byte[] Create(IEnumerable<int> sizes, TrayIconState state, int? count = null)
    {
        ArgumentNullException.ThrowIfNull(sizes);

        var sizeList = sizes.ToList();
        if (sizeList.Count == 0)
            throw new ArgumentException("Potreban je najmanje jedan ulaz u ikonici.", nameof(sizes));
        if (sizeList.Any(size => size is <= 0 or > 256))
            throw new ArgumentOutOfRangeException(nameof(sizes), "Veličine ikonice moraju biti između 1 i 256 piksela.");
        if (sizeList.Distinct().Count() != sizeList.Count)
            throw new ArgumentException("Veličine ikonice ne smeju da se ponavljaju.", nameof(sizes));

        var frames = new List<(int Size, byte[] Data)>(sizeList.Count);
        foreach (var size in sizeList.OrderBy(value => value))
        {
            using var bitmap = TrayIconArtwork.Render(size, state, count);
            using var png = new MemoryStream();
            bitmap.Save(png, ImageFormat.Png);
            frames.Add((size, png.ToArray()));
        }

        using var output = new MemoryStream();
        using (var writer = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true))
        {
            // ICONDIR
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)frames.Count);

            // ICONDIRENTRY za svaku PNG sličicu
            var imageOffset = (uint)(6 + frames.Count * 16);
            foreach (var frame in frames)
            {
                var dimension = (byte)(frame.Size == 256 ? 0 : frame.Size);
                writer.Write(dimension);
                writer.Write(dimension);
                writer.Write((byte)0);   // broj boja (0 = truecolor)
                writer.Write((byte)0);   // rezervisano
                writer.Write((ushort)1); // planes
                writer.Write((ushort)32); // bit depth
                writer.Write((uint)frame.Data.Length);
                writer.Write(imageOffset);
                imageOffset += (uint)frame.Data.Length;
            }

            foreach (var frame in frames)
                writer.Write(frame.Data);
        }

        return output.ToArray();
    }
}
