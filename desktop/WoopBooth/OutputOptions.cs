namespace WoopBooth;

internal sealed record TextLayer(string Text, int X, int Y, int Size, int Color)
{
    [System.Text.Json.Serialization.JsonIgnore]
    internal bool IsValid => !string.IsNullOrWhiteSpace(Text) && Text.Length <= 100 &&
        X is >= 0 and < PhotoZone.CanvasWidth && Y is >= 0 and < PhotoZone.CanvasHeight &&
        Size is >= 16 and <= 200;
}

internal sealed record GifOptions(bool Enabled = false, int DelayMilliseconds = 600, bool Reverse = false)
{
    internal bool IsValid() => DelayMilliseconds is >= 100 and <= 3000;
}
