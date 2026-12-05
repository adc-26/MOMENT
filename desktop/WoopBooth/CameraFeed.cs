using OpenCvSharp;

namespace WoopBooth;

internal sealed class CameraFeed : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private byte[]? frame;
    private string? error;

    public CameraFeed(int index) => worker = Task.Run(() => Capture(index, stop.Token));

    public string? Error => Volatile.Read(ref error);

    public Bitmap? ReadFrame()
    {
        byte[]? bytes = Volatile.Read(ref frame);
        if (bytes is null) return null;
        using var stream = new MemoryStream(bytes, writable: false);
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    private void Capture(int index, CancellationToken token)
    {
        try
        {
            using var camera = new VideoCapture(index, VideoCaptureAPIs.MSMF);
            if (!camera.IsOpened()) throw new InvalidOperationException("Impossible d’ouvrir cette webcam.");
            using var pixels = new Mat();
            int failures = 0;
            while (!token.IsCancellationRequested)
            {
                if (camera.Read(pixels) && !pixels.Empty())
                {
                    Cv2.ImEncode(".jpg", pixels, out byte[] bytes);
                    Volatile.Write(ref frame, bytes);
                    failures = 0;
                }
                else if (++failures >= 25)
                {
                    throw new InvalidOperationException("La webcam ne transmet plus d’image.");
                }
                token.WaitHandle.WaitOne(40);
            }
        }
        catch (Exception ex)
        {
            Volatile.Write(ref frame, null);
            Volatile.Write(ref error, ex.Message);
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        _ = worker.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
    }
}
