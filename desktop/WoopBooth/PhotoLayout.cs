using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace WoopBooth;

internal static class PhotoLayout
{
    public static Bitmap LoadImage(string path)
    {
        using var source = Image.FromFile(path);
        return new Bitmap(source);
    }

    public static Bitmap Placeholder(int number, int width = 1200, int height = 800)
    {
        var bitmap = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(bitmap);
        using var pen = new Pen(Color.FromArgb(140, 166, 148), 3);
        using var brush = new SolidBrush(Color.FromArgb(41, 66, 50));
        Color background = number % 2 == 0 ? Color.FromArgb(206, 226, 208) : Color.FromArgb(233, 239, 216);
        using var shade = new LinearGradientBrush(new Rectangle(0, 0, width, height), background,
            Color.FromArgb(245, 245, 233), 55f);
        using var font = new Font("Segoe UI", 26, FontStyle.Bold);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        graphics.FillRectangle(shade, 0, 0, width, height);
        graphics.DrawRectangle(pen, 18, 18, width - 36, height - 36);
        graphics.DrawString($"Photo {number}", font, brush, new Rectangle(0, 0, width, height), format);
        return bitmap;
    }

    public static Rectangle[] DefaultZones(int poses) => poses switch
    {
        1 => [new(54, 54, 1692, 1092)],
        2 => [new(54, 54, 828, 1092), new(918, 54, 828, 1092)],
        3 => [new(54, 54, 1100, 1092), new(1190, 54, 556, 528), new(1190, 618, 556, 528)],
        _ => throw new ArgumentOutOfRangeException(nameof(poses)),
    };

    public static Rectangle[] ResolveZones(int poses, PhotoZone[]? custom) =>
        custom is not null && custom.Length == poses && custom.All(zone => zone is { IsValid: true })
            ? custom.Select(zone => zone.ToRectangle()).ToArray()
            : DefaultZones(poses);

    public static Bitmap Compose(IReadOnlyList<Bitmap> frames, string? overlayPath,
        PhotoZone[]? custom = null, TextLayer[]? textLayers = null)
    {
        Rectangle[] zones = ResolveZones(frames.Count, custom);
        var bitmap = new Bitmap(PhotoZone.CanvasWidth, PhotoZone.CanvasHeight, PixelFormat.Format24bppRgb);
        bitmap.SetResolution(300, 300);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.Clear(Color.White);
        for (int i = 0; i < frames.Count; i++)
        {
            Bitmap frame = frames[i];
            Rectangle zone = zones[i];
            float scale = Math.Max((float)zone.Width / frame.Width, (float)zone.Height / frame.Height);
            float width = zone.Width / scale;
            float height = zone.Height / scale;
            graphics.DrawImage(frame, zone, new RectangleF(
                (frame.Width - width) / 2, (frame.Height - height) / 2, width, height), GraphicsUnit.Pixel);
        }
        if (overlayPath is not null)
        {
            using var overlay = LoadImage(overlayPath);
            graphics.DrawImage(overlay, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
        }
        if (textLayers is not null)
        {
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            foreach (var layer in textLayers.Where(layer => layer is { IsValid: true }).Take(12))
            {
                using var font = new Font("Segoe UI", layer.Size, FontStyle.Regular, GraphicsUnit.Pixel);
                using var brush = new SolidBrush(Color.FromArgb(layer.Color | unchecked((int)0xff000000)));
                graphics.DrawString(layer.Text, font, brush, layer.X, layer.Y, StringFormat.GenericTypographic);
            }
        }
        return bitmap;
    }

}
