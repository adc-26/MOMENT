using System.Text.Json;

namespace WoopBooth;

internal sealed record BoothEvent(
    Guid Id, string Name, int Poses, int FirstDelay, int NextDelay, int ReviewDelay,
    string? OverlayFile, int Camera, PhotoZone[]? Zones = null, PrintProfile? Printing = null,
    ResultOptions? Result = null, TextLayer[]? TextLayers = null, GifOptions? Gif = null)
{
    public override string ToString() => Name;
}

internal sealed record BoothSession(string Directory, DateTime Created)
{
    public string Montage => Path.Combine(Directory, "montage.jpg");
    public string Animation => Path.Combine(Directory, "animation.gif");
    public override string ToString() => Created.ToLocalTime().ToString("dd/MM/yyyy  HH:mm:ss");
}

internal sealed class EventStore
{
    private readonly string root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WoopBooth");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string EventDirectory(Guid id) => Path.Combine(root, "Events", id.ToString("N"));

    public IEnumerable<BoothEvent> ReadEvents()
    {
        string events = Path.Combine(root, "Events");
        if (!Directory.Exists(events)) yield break;
        foreach (string directory in Directory.EnumerateDirectories(events))
        {
            string path = Path.Combine(directory, "event.json");
            if (!File.Exists(path)) continue;
            var item = JsonSerializer.Deserialize<BoothEvent>(File.ReadAllText(path));
            if (item is not null) yield return item;
        }
    }

    public BoothEvent Save(BoothEvent item, string? pendingOverlay)
    {
        string directory = EventDirectory(item.Id);
        Directory.CreateDirectory(directory);
        if (pendingOverlay is not null)
        {
            string name = $"cadre-{Guid.NewGuid():N}.png";
            File.Copy(pendingOverlay, Path.Combine(directory, name));
            item = item with { OverlayFile = name };
        }

        string path = Path.Combine(directory, "event.json");
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(item, JsonOptions));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }

        return item;
    }

    public IEnumerable<BoothSession> ReadSessions(Guid id)
    {
        string directory = Path.Combine(EventDirectory(id), "Sessions");
        if (!Directory.Exists(directory)) yield break;
        foreach (string session in Directory.EnumerateDirectories(directory))
        {
            var montage = new FileInfo(Path.Combine(session, "montage.jpg"));
            if (montage.Exists) yield return new BoothSession(session, montage.CreationTimeUtc);
        }
    }

    public BoothSession BeginSession(Guid id)
    {
        DateTime now = DateTime.UtcNow;
        string directory = Path.Combine(EventDirectory(id), "Sessions", $"{now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return new BoothSession(directory, now);
    }

    public string? GetOverlay(BoothEvent item) => item.OverlayFile is null
        ? null : Path.Combine(EventDirectory(item.Id), Path.GetFileName(item.OverlayFile));
}
