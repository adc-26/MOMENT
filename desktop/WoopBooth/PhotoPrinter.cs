using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Runtime.InteropServices;

namespace WoopBooth;

internal sealed record PrintProfile(
    string? PrinterName = null,
    int Copies = 1,
    decimal ScalePercent = 100m,
    decimal OffsetXMillimeters = 0m,
    decimal OffsetYMillimeters = 0m,
    bool AutoPrint = false);

internal static class PhotoPrinter
{
    internal static bool Print(IWin32Window owner, string path, PrintProfile profile, bool prompt)
    {
        using var image = PhotoLayout.LoadImage(path);
        return PrintImage(owner, image, profile, prompt, "WoopBooth — Montage 10 × 15");
    }

    internal static bool PrintTest(IWin32Window owner, PrintProfile profile)
    {
        using var image = new Bitmap(1800, 1200, PixelFormat.Format24bppRgb);
        image.SetResolution(300, 300);
        using (var graphics = Graphics.FromImage(image))
        using (var border = new Pen(Color.FromArgb(33, 75, 156), 3))
        using (var heading = new Font("Segoe UI", 28, FontStyle.Bold))
        using (var caption = new Font("Segoe UI", 13))
        using (var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            graphics.Clear(Color.White);
            foreach (int millimeters in new[] { 2, 5, 10 })
            {
                float inset = millimeters * 300 / 25.4f;
                graphics.DrawRectangle(border, inset, inset, image.Width - 2 * inset, image.Height - 2 * inset);
            }
            graphics.DrawString("WoopBooth · Tirage de test", heading, Brushes.Black,
                new RectangleF(0, 420, image.Width, 150), centered);
            graphics.DrawString("10 × 15 cm · Repères à 2, 5 et 10 mm du bord", caption, Brushes.Black,
                new RectangleF(0, 565, image.Width, 95), centered);
            graphics.DrawLine(border, 880, 710, 920, 710);
            graphics.DrawLine(border, 900, 690, 900, 730);
        }

        return PrintImage(owner, image, profile with { Copies = 1 }, false, "WoopBooth — Tirage de test 10 × 15");
    }

    private static bool PrintImage(IWin32Window owner, Image image, PrintProfile profile, bool prompt, string name)
    {
        using var document = new PrintDocument { DocumentName = name, PrintController = new StandardPrintController() };
        if (!string.IsNullOrWhiteSpace(profile.PrinterName))
            document.PrinterSettings.PrinterName = profile.PrinterName;

        int copies = Math.Clamp(profile.Copies, 1, 99);
        if (prompt)
        {
            if (!document.PrinterSettings.IsValid)
                document.PrinterSettings = new PrinterSettings();
            document.PrinterSettings.Copies = (short)copies;
            using var dialog = new PrintDialog { Document = document, UseEXDialog = true };
            if (dialog.ShowDialog(owner) != DialogResult.OK)
                return false;
            copies = Math.Clamp((int)document.PrinterSettings.Copies, 1, 99);
        }

        var printer = document.PrinterSettings;
        if (!printer.IsValid)
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(profile.PrinterName)
                ? "Aucune imprimante Windows par défaut n’est disponible."
                : $"L’imprimante « {profile.PrinterName} » est indisponible dans Windows.");

        var page = document.DefaultPageSettings;
        PaperSize? paper = IsFourBySix(page.PaperSize) ? page.PaperSize : printer.PaperSizes.Cast<PaperSize>()
            .Where(IsFourBySix)
            .OrderBy(size => Math.Abs(Math.Min(size.Width, size.Height) - 400) + Math.Abs(Math.Max(size.Width, size.Height) - 600))
            .FirstOrDefault();
        if (paper is null)
            throw new InvalidOperationException("Le pilote ne propose pas de format 10 × 15 cm (4 × 6 pouces). Vérifie le pilote et le papier de l’imprimante.");

        page.PaperSize = paper;
        page.Landscape = (image.Width > image.Height) != (paper.Width > paper.Height);
        page.Margins = new Margins(0, 0, 0, 0);

        // Emit each copy as a page, including when a driver reports support for only one copy.
        printer.Copies = 1;
        int remaining = copies;
        document.PrintPage += (_, args) =>
        {
            DrawPhoto(args.Graphics ?? throw new InvalidOperationException("Surface d’impression indisponible."), image, profile);
            args.HasMorePages = --remaining > 0;
        };
        document.Print();
        return true;
    }

    private static bool IsFourBySix(PaperSize size) =>
        Math.Abs(Math.Min(size.Width, size.Height) - 400) <= 8 &&
        Math.Abs(Math.Max(size.Width, size.Height) - 600) <= 10;

    private static void DrawPhoto(Graphics graphics, Image image, PrintProfile profile)
    {
        // The print graphics origin is the upper left of the printable area. Read its width
        // and height from the oriented device context, independent of hard margins and paper rotation.
        SizeF printable;
        IntPtr device = graphics.GetHdc();
        try
        {
            int horizontalDpi = GetDeviceCaps(device, 88); // LOGPIXELSX
            int verticalDpi = GetDeviceCaps(device, 90); // LOGPIXELSY
            int width = GetDeviceCaps(device, 8); // HORZRES
            int height = GetDeviceCaps(device, 10); // VERTRES
            if (horizontalDpi <= 0 || verticalDpi <= 0 || width <= 0 || height <= 0)
                throw new InvalidOperationException("Le pilote n’a pas fourni de dimensions imprimables.");
            printable = new SizeF((float)width / horizontalDpi, (float)height / verticalDpi);
        }
        finally
        {
            graphics.ReleaseHdc(device);
        }

        graphics.PageUnit = GraphicsUnit.Inch;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        float scale = Math.Min(printable.Width / image.Width, printable.Height / image.Height)
            * (float)Math.Clamp(profile.ScalePercent, 80m, 120m) / 100;
        float widthInches = image.Width * scale;
        float heightInches = image.Height * scale;
        float x = (printable.Width - widthInches) / 2 + (float)Math.Clamp(profile.OffsetXMillimeters, -10m, 10m) / 25.4f;
        float y = (printable.Height - heightInches) / 2 + (float)Math.Clamp(profile.OffsetYMillimeters, -10m, 10m) / 25.4f;
        graphics.DrawImage(image, new RectangleF(x, y, widthInches, heightInches),
            new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel);
    }

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr device, int index);
}
