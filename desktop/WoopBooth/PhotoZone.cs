namespace WoopBooth;

internal sealed record PhotoZone(int X, int Y, int Width, int Height)
{
    public const int CanvasWidth = 1800;
    public const int CanvasHeight = 1200;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsValid => X >= 0 && Y >= 0 && Width > 0 && Height > 0 &&
        X <= CanvasWidth - Width && Y <= CanvasHeight - Height;

    public Rectangle ToRectangle() => new(X, Y, Width, Height);
    public static PhotoZone FromRectangle(Rectangle zone) => new(zone.X, zone.Y, zone.Width, zone.Height);
}
