using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text.Json;

namespace WoopBooth;

internal static class EventPackage
{
    private const int Version = 1;
    private const string ManifestName = "event.json";
    private const string OverlayName = "overlay.png";
    private const int MaxManifestBytes = 64 * 1024;
    private const int MaxOverlayBytes = 20 * 1024 * 1024;
    private const int MaxPackageBytes = MaxOverlayBytes + 2 * MaxManifestBytes;
    private const int MaxOverlaySide = 8192;
    private const int MaxOverlayPixels = 16_000_000;

    private sealed record Manifest(int Version, BoothEvent Event);

    public static void Export(string destination, BoothEvent item, string? overlayPath)
    {
        ValidateEvent(item);
        destination = Path.GetFullPath(destination);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".woopbooth-{Guid.NewGuid():N}.tmp");
        byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(new Manifest(Version, item with
        {
            Id = Guid.Empty,
            OverlayFile = overlayPath is null ? null : OverlayName,
        }));
        if (manifest.Length > MaxManifestBytes)
            throw new InvalidDataException("Les réglages de l’événement sont trop volumineux.");

        using var overlay = overlayPath is null ? null : File.OpenRead(overlayPath);
        if (overlay is not null)
        {
            ValidateOverlay(overlay);
            overlay.Position = 0;
        }

        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (file)
            using (var package = new ZipArchive(file, ZipArchiveMode.Create))
            {
                using (Stream entry = package.CreateEntry(ManifestName).Open())
                    entry.Write(manifest);
                if (overlay is not null)
                {
                    using Stream entry = package.CreateEntry(OverlayName, CompressionLevel.NoCompression).Open();
                    CopyLimited(overlay, entry, MaxOverlayBytes);
                }
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public static BoothEvent Import(string source, EventStore store)
    {
        using var file = File.OpenRead(source);
        if (file.Length > MaxPackageBytes)
            throw new InvalidDataException("Le fichier d’événement est trop volumineux.");

        using var package = new ZipArchive(file, ZipArchiveMode.Read);
        ZipArchiveEntry[] manifests = package.Entries.Where(entry => entry.FullName == ManifestName).ToArray();
        ZipArchiveEntry[] overlays = package.Entries.Where(entry => entry.FullName == OverlayName).ToArray();
        if (manifests.Length != 1 || overlays.Length > 1 || package.Entries.Count != 1 + overlays.Length)
            throw new InvalidDataException("Le fichier doit contenir les réglages et, éventuellement, un cadre PNG.");

        using var settings = new MemoryStream();
        ReadEntry(manifests[0], settings, MaxManifestBytes);
        settings.Position = 0;
        Manifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<Manifest>(settings);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Les réglages de l’événement sont illisibles.", error);
        }
        if (manifest?.Version != Version || manifest.Event is null)
            throw new InvalidDataException("Cette version du fichier d’événement n’est pas prise en charge.");
        if (manifest.Event.OverlayFile != (overlays.Length == 1 ? OverlayName : null))
            throw new InvalidDataException("Le cadre PNG indiqué dans les réglages ne correspond pas au fichier.");

        ValidateEvent(manifest.Event);
        BoothEvent item = manifest.Event with
        {
            Id = Guid.NewGuid(),
            OverlayFile = null,
            Printing = manifest.Event.Printing is { } printing
                ? printing with { PrinterName = null, AutoPrint = false }
                : null,
        };
        if (overlays.Length == 0)
            return store.Save(item, null);

        string temporary = Path.GetTempFileName();
        try
        {
            using (FileStream overlay = File.Open(temporary, FileMode.Open, FileAccess.ReadWrite))
            {
                ReadEntry(overlays[0], overlay, MaxOverlayBytes);
                overlay.Position = 0;
                ValidateOverlay(overlay);
            }
            return store.Save(item, temporary);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static void ValidateEvent(BoothEvent item)
    {
        if (string.IsNullOrWhiteSpace(item.Name) || item.Name.Length > 100 ||
            item.Poses is < 1 or > 3 || item.Camera is < -1 or > 3 ||
            item.FirstDelay is < 0 or > 60 || item.NextDelay is < 0 or > 60 ||
            item.ReviewDelay is < 0 or > 30)
            throw new InvalidDataException("Le fichier contient des réglages d’événement invalides.");

        if (item.Zones is { } zones &&
            (zones.Length != item.Poses || zones.Any(zone => zone is null || !zone.IsValid)))
            throw new InvalidDataException("Le fichier contient des zones photo invalides.");

        if (item.Result is { } result && !result.IsValid())
            throw new InvalidDataException("Le fichier contient des réglages d’écran de résultat invalides.");
        if (item.TextLayers is { } layers && (layers.Length > 12 || layers.Any(layer => layer is not { IsValid: true })))
            throw new InvalidDataException("Le fichier contient des calques de texte invalides.");
        if (item.Gif is { } gif && !gif.IsValid())
            throw new InvalidDataException("Le fichier contient une durée d’image GIF invalide.");

        if (item.Printing is { } printing &&
            (printing.Copies is < 1 or > 99 || printing.ScalePercent is < 80m or > 120m ||
             printing.OffsetXMillimeters is < -10m or > 10m || printing.OffsetYMillimeters is < -10m or > 10m))
            throw new InvalidDataException("Le fichier contient des réglages d’impression invalides.");
    }

    private static void ValidateOverlay(Stream overlay)
    {
        if (overlay.Length is < 24 or > MaxOverlayBytes)
            throw new InvalidDataException("Le cadre PNG est vide ou trop volumineux.");

        Span<byte> header = stackalloc byte[24];
        overlay.ReadExactly(header);
        if (!header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
            BinaryPrimitives.ReadUInt32BigEndian(header[8..12]) != 13 || !header[12..16].SequenceEqual("IHDR"u8))
            throw new InvalidDataException("Le cadre doit être un fichier PNG.");

        uint width = BinaryPrimitives.ReadUInt32BigEndian(header[16..20]);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(header[20..24]);
        if (width is 0 or > MaxOverlaySide || height is 0 or > MaxOverlaySide || width * height > MaxOverlayPixels)
            throw new InvalidDataException("Les dimensions du cadre PNG dépassent les limites prises en charge.");

        overlay.Position = 0;
        try
        {
            using Image image = Image.FromStream(overlay, useEmbeddedColorManagement: false, validateImageData: true);
            if (image.RawFormat.Guid != ImageFormat.Png.Guid)
                throw new InvalidDataException("Le cadre doit être un fichier PNG.");
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException("Le cadre PNG est illisible.", error);
        }
    }

    private static void ReadEntry(ZipArchiveEntry entry, Stream destination, int limit)
    {
        if (entry.Length > limit)
            throw new InvalidDataException("Un élément du fichier d’événement est trop volumineux.");
        using Stream source = entry.Open();
        if (CopyLimited(source, destination, limit) != entry.Length)
            throw new InvalidDataException("Le fichier d’événement est incomplet.");
    }

    private static int CopyLimited(Stream source, Stream destination, int limit)
    {
        byte[] buffer = new byte[8192];
        int total = 0;
        int read;
        while ((read = source.Read(buffer)) != 0)
        {
            if (read > limit - total)
                throw new InvalidDataException("Un élément du fichier d’événement est trop volumineux.");
            destination.Write(buffer, 0, read);
            total += read;
        }
        return total;
    }
}
