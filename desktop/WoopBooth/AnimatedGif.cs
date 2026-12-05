using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WoopBooth;

internal static class AnimatedGif
{
    private const int MaxDimension = 800;

    internal static void Save(string path, IReadOnlyList<Bitmap> frames, int delayMilliseconds, bool reverse)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count is < 1 or > 3)
            throw new ArgumentOutOfRangeException(nameof(frames), "Un GIF nécessite une à trois photos.");
        if (delayMilliseconds is < 100 or > 3000)
            throw new ArgumentOutOfRangeException(nameof(delayMilliseconds), "La durée d’une pose doit être comprise entre 100 et 3000 ms.");

        var first = frames[0];
        double scale = Math.Min(1d, (double)MaxDimension / Math.Max(first.Width, first.Height));
        int width = Math.Max(1, (int)Math.Round(first.Width * scale));
        int height = Math.Max(1, (int)Math.Round(first.Height * scale));
        var encoded = frames.Select(frame => EncodeFrame(frame, width, height)).ToArray();
        ushort delay = (ushort)((delayMilliseconds + 5) / 10); // GIF stores hundredths of a second.

        string destination = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".woop-gif-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write("GIF89a"u8);
                writer.Write((ushort)width);
                writer.Write((ushort)height);
                writer.Write((byte)(0xF0 | encoded[0].PaletteSize)); // Global palette and eight-bit color resolution.
                writer.Write((byte)0); // Background index.
                writer.Write((byte)0); // Square pixels.
                writer.Write(encoded[0].Palette);
                writer.Write(new byte[] { 0x21, 0xFF, 11 });
                writer.Write("NETSCAPE2.0"u8);
                writer.Write(new byte[] { 3, 1, 0, 0, 0 }); // Loop indefinitely.

                foreach (var frame in encoded)
                    WriteFrame(writer, frame, width, height, delay);
                if (reverse)
                    for (int index = encoded.Length - 2; index > 0; index--)
                        WriteFrame(writer, encoded[index], width, height, delay);
                writer.Write((byte)0x3B); // Trailer.
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { /* Keep the original write error. */ }
            catch (UnauthorizedAccessException) { /* Keep the original write error. */ }
        }
    }

    private static GifFrame EncodeFrame(Bitmap source, int width, int height)
    {
        using var canvas = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        canvas.SetResolution(96, 96);
        using (Graphics graphics = Graphics.FromImage(canvas))
        {
            graphics.Clear(Color.White);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            double fit = Math.Min((double)width / source.Width, (double)height / source.Height);
            float drawWidth = (float)(source.Width * fit);
            float drawHeight = (float)(source.Height * fit);
            using var edges = new ImageAttributes();
            edges.SetWrapMode(WrapMode.TileFlipXY);
            int pixelWidth = Math.Min(width, Math.Max(1, (int)Math.Round(drawWidth)));
            int pixelHeight = Math.Min(height, Math.Max(1, (int)Math.Round(drawHeight)));
            graphics.DrawImage(source, new Rectangle((width - pixelWidth) / 2, (height - pixelHeight) / 2, pixelWidth, pixelHeight),
                0, 0, source.Width, source.Height, GraphicsUnit.Pixel, edges);
        }

        using var standalone = new MemoryStream();
        using var indexed = Quantize(canvas);
        indexed.Save(standalone, ImageFormat.Gif);
        standalone.Position = 0;
        using var reader = new BinaryReader(standalone);
        reader.ReadBytes(6); // Signature and version from the system GIF encoder.
        if (reader.ReadUInt16() != width || reader.ReadUInt16() != height)
            throw InvalidFrame();
        byte screenFlags = reader.ReadByte();
        reader.ReadUInt16(); // Background and aspect ratio.
        byte[]? globalPalette = (screenFlags & 0x80) != 0 ? ReadPalette(reader, screenFlags) : null;

        // GDI+ creates one GIF image at a time. Reuse its quantized palette and compressed pixels for each image block.
        byte block = reader.ReadByte();
        while (block == 0x21)
        {
            reader.ReadByte(); // Extension type.
            SkipBlocks(reader);
            block = reader.ReadByte();
        }
        if (block != 0x2C || reader.ReadUInt16() != 0 || reader.ReadUInt16() != 0
            || reader.ReadUInt16() != width || reader.ReadUInt16() != height)
            throw InvalidFrame();

        byte imageFlags = reader.ReadByte();
        bool hasLocalPalette = (imageFlags & 0x80) != 0;
        byte[] palette = (hasLocalPalette ? ReadPalette(reader, imageFlags) : globalPalette) ?? throw InvalidFrame();
        int paletteSize = (hasLocalPalette ? imageFlags : screenFlags) & 7;
        long start = standalone.Position;
        reader.ReadByte(); // LZW minimum code size.
        SkipBlocks(reader);
        return new GifFrame(palette, paletteSize, (byte)(imageFlags & 0x40),
            standalone.GetBuffer().AsSpan((int)start, (int)(standalone.Position - start)).ToArray());
    }

    private static Bitmap Quantize(Bitmap canvas)
    {
        const int histogramSize = 1 << 15;
        int width = canvas.Width;
        int height = canvas.Height;
        var bounds = new Rectangle(0, 0, width, height);
        int[] pixels = new int[width * height];
        int[] histogram = new int[histogramSize];
        BitmapData source = canvas.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            byte[] row = new byte[width * 3];
            int position = 0;
            for (int y = 0; y < height; y++)
            {
                Marshal.Copy(source.Scan0 + y * source.Stride, row, 0, row.Length);
                for (int x = 0; x < row.Length; x += 3)
                {
                    int color = (row[x + 2] >> 3) << 10 | (row[x + 1] >> 3) << 5 | row[x] >> 3;
                    pixels[position++] = color;
                    histogram[color]++;
                }
            }
        }
        finally
        {
            canvas.UnlockBits(source);
        }

        // Keep a small, uniform color cube for rarer details. Dedicate the remaining entries
        // to the most frequent colors in this frame, including the colors in skin or backgrounds.
        var colors = new List<Color>(256);
        int[] levels = [0, 64, 128, 191, 255];
        foreach (int red in levels)
            foreach (int green in levels)
                foreach (int blue in levels)
                    colors.Add(Color.FromArgb(red, green, blue));

        var used = colors.Select(color => color.ToArgb()).ToHashSet();
        foreach (int key in Enumerable.Range(0, histogramSize).Where(key => histogram[key] > 0)
                     .OrderByDescending(key => histogram[key]))
        {
            Color color = ExpandColor(key);
            if (used.Add(color.ToArgb()))
                colors.Add(color);
            if (colors.Count == 256)
                break;
        }

        var indexed = new Bitmap(width, height, PixelFormat.Format8bppIndexed);
        try
        {
            ColorPalette palette = indexed.Palette;
            Array.Fill(palette.Entries, Color.Black);
            colors.CopyTo(palette.Entries);
            indexed.Palette = palette;

            int[] cache = new int[histogramSize];
            Array.Fill(cache, -1);
            BitmapData target = indexed.LockBits(bounds, ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            try
            {
                byte[] row = new byte[width];
                int position = 0;
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int key = pixels[position++];
                        if (cache[key] < 0)
                            cache[key] = ClosestColor(ExpandColor(key), colors);
                        row[x] = (byte)cache[key];
                    }
                    Marshal.Copy(row, 0, target.Scan0 + y * target.Stride, width);
                }
            }
            finally
            {
                indexed.UnlockBits(target);
            }
            return indexed;
        }
        catch
        {
            indexed.Dispose();
            throw;
        }
    }

    private static Color ExpandColor(int key) => Color.FromArgb(
        ((key >> 10) & 31) * 255 / 31,
        ((key >> 5) & 31) * 255 / 31,
        (key & 31) * 255 / 31);

    private static int ClosestColor(Color color, IReadOnlyList<Color> palette)
    {
        int best = 0;
        int distance = int.MaxValue;
        for (int index = 0; index < palette.Count; index++)
        {
            int red = color.R - palette[index].R;
            int green = color.G - palette[index].G;
            int blue = color.B - palette[index].B;
            int candidate = 2 * red * red + 4 * green * green + blue * blue;
            if (candidate == 0)
                return index;
            if (candidate < distance)
            {
                distance = candidate;
                best = index;
            }
        }
        return best;
    }

    private static byte[] ReadPalette(BinaryReader reader, byte flags)
    {
        int length = 3 * (2 << (flags & 7));
        byte[] palette = reader.ReadBytes(length);
        if (palette.Length != length)
            throw InvalidFrame();
        return palette;
    }

    private static void SkipBlocks(BinaryReader reader)
    {
        int length;
        while ((length = reader.ReadByte()) != 0)
            if (reader.ReadBytes(length).Length != length)
                throw InvalidFrame();
    }

    private static void WriteFrame(BinaryWriter writer, GifFrame frame, int width, int height, ushort delay)
    {
        writer.Write(new byte[] { 0x21, 0xF9, 4, 4 }); // Graphics control: keep the current image until the next one.
        writer.Write(delay);
        writer.Write((ushort)0); // No transparent index; extension terminator.
        writer.Write((byte)0x2C);
        writer.Write(0u); // Origin: X and Y are both zero.
        writer.Write((ushort)width);
        writer.Write((ushort)height);
        writer.Write((byte)(0x80 | frame.Interlace | frame.PaletteSize));
        writer.Write(frame.Palette);
        writer.Write(frame.Pixels);
    }

    private static InvalidDataException InvalidFrame() => new("Impossible d’encoder une image du GIF.");

    private sealed record GifFrame(byte[] Palette, int PaletteSize, byte Interlace, byte[] Pixels);
}
