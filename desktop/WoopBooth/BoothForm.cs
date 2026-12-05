using System.Drawing.Imaging;

namespace WoopBooth;

internal sealed class BoothForm : Form
{
    private readonly EventStore store;
    private readonly BoothEvent item;
    private readonly CameraFeed? camera;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 70 };
    private readonly CancellationTokenSource closed = new();
    private readonly GuestStage image = new() { Dock = DockStyle.Fill };
    private readonly Panel surface = new() { Dock = DockStyle.Fill, BackColor = GuestStyle.Ink };
    private readonly Label status = new()
    {
        TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, ForeColor = GuestStyle.Muted
    };
    private readonly Label phase = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight,
        ForeColor = GuestStyle.Lime, Text = "Accueil",
    };
    private readonly Button start = GuestStyle.Button("Démarrer les photos", primary: true);
    private readonly Button print = new() { Text = "Imprimer", Visible = false };
    private readonly Button qr = new() { Text = "Récupérer par QR", Visible = false };
    private readonly Button secondary = GuestStyle.Button("Cadrage", primary: false);
    private readonly Control welcome;
    private readonly PrintProfile printing;
    private readonly ResultOptions resultOptions;
    private readonly LocalShare share = new();
    private Task? sharing;
    private BoothSession? session;
    private bool reviewOrResult, takingPhotos;

    public BoothForm(EventStore store, BoothEvent item)
    {
        this.store = store;
        this.item = item;
        printing = item.Printing ?? new PrintProfile();
        resultOptions = item.Result is { } result && result.IsValid() ? result : ResultOptions.Default;
        Text = $"WoopBooth — {item.Name}";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = GuestStyle.Ink;
        ForeColor = GuestStyle.Paper;
        Font = new Font("Segoe UI", 13);
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, Padding = new Padding(24, 12, 24, 16) };
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        Controls.Add(shell);
        var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 174));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        heading.Controls.Add(new Label
        {
            Text = "WoopBooth", Font = new Font("Segoe UI", 18, FontStyle.Bold),
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = GuestStyle.Lime
        }, 0, 0);
        heading.Controls.Add(new Label
        {
            Text = item.Name, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true
        }, 1, 0);
        heading.Controls.Add(phase, 2, 0);
        shell.Controls.Add(heading, 0, 0);
        shell.Controls.Add(surface, 0, 1);
        surface.Controls.Add(image);
        welcome = GuestStyle.Welcome(item.Poses);
        surface.Controls.AddRange([welcome, print, qr]);
        welcome.BringToFront();
        print.BringToFront();
        qr.BringToFront();
        ConfigureOverlayButton(print, resultOptions.Print);
        ConfigureOverlayButton(qr, resultOptions.Qr);
        surface.Resize += (_, _) => PlaceResultButtons();
        shell.Controls.Add(status, 0, 2);
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 310));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var exit = GuestStyle.Button("Quitter", primary: false);
        exit.AccessibleName = "Quitter la borne";
        exit.Anchor = AnchorStyles.Right;
        exit.Size = new Size(100, 46);
        start.Dock = DockStyle.Fill;
        secondary.Anchor = AnchorStyles.Left;
        secondary.Size = new Size(135, 46);
        bar.Controls.Add(secondary, 0, 0);
        bar.Controls.Add(start, 1, 0);
        bar.Controls.Add(exit, 2, 0);
        shell.Controls.Add(bar, 0, 3);

        exit.Click += (_, _) => Close();
        KeyDown += (_, args) =>
        {
            if (args.KeyCode == Keys.Escape) Close();
            if (args.Control && args.KeyCode == Keys.P && session is not null)
            {
                args.SuppressKeyPress = true;
                PrintSession(prompt: true);
            }
        };
        start.Click += async (_, _) => await CaptureAsync();
        print.Click += (_, _) => PrintSession(prompt: true);
        qr.Click += (_, _) => sharing = ShowQrAsync();
        secondary.Click += (_, _) => ShowSecondary();

        if (item.Camera >= 0)
        {
            camera = new CameraFeed(item.Camera);
            start.Enabled = false;
            status.Text = "Connexion à la webcam…";
            timer.Tick += (_, _) => UpdatePreview();
            timer.Start();
        }
        else
        {
            status.Text = "Appareil simulé";
        }
    }

    protected override void OnShown(EventArgs args)
    {
        Bounds = Screen.FromControl(Owner ?? this).Bounds;
        base.OnShown(args);
    }

    private void Present(string title, string message, bool showWelcome = false, bool showStart = false)
    {
        phase.Text = title;
        status.Text = message;
        welcome.Visible = showWelcome;
        start.Visible = showStart;
        secondary.Visible = showWelcome;
        if (showWelcome) secondary.Text = "Cadrage";
        image.SetMoment(null);
    }

    private void ShowSecondary()
    {
        if (session is { } current)
        {
            if (!File.Exists(current.Animation)) return;
            using var viewer = new AnimationPreviewForm(current.Animation);
            viewer.ShowDialog(this);
            return;
        }
        bool showWelcome = !welcome.Visible;
        Present(showWelcome ? "Accueil" : "Cadrage",
            showWelcome ? "" : "Placez-vous face à l’appareil.", showWelcome, showStart: true);
        if (!showWelcome && camera is null)
            OperatorForm.ReplaceImage(image, PhotoLayout.Placeholder(1));
        secondary.Visible = true;
        secondary.Text = showWelcome ? "Cadrage" : "Accueil";
    }

    private static void ConfigureOverlayButton(Button button, ResultButton options)
    {
        button.Text = options.Caption;
        button.UseVisualStyleBackColor = false;
        button.BackColor = Color.FromArgb(options.Color | unchecked((int)0xff000000));
        button.ForeColor = ResultSettingsForm.Foreground(button.BackColor);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = button.ForeColor;
        button.FlatAppearance.BorderSize = 1;
    }

    private void PlaceResultButtons()
    {
        if (session is null || image.Image is not Image montage) return;
        float factor = Math.Min((float)surface.Width / montage.Width, (float)surface.Height / montage.Height);
        int width = (int)(montage.Width * factor);
        int height = (int)(montage.Height * factor);
        var bounds = new Rectangle((surface.Width - width) / 2, (surface.Height - height) / 2, width, height);
        PlaceButton(print, resultOptions.Print, bounds);
        PlaceButton(qr, resultOptions.Qr, bounds);
    }

    private static void PlaceButton(Button button, ResultButton options, Rectangle bounds)
    {
        const int inset = 12;
        int slot = (int)options.Position;
        int width = Math.Min(Math.Max(112, button.GetPreferredSize(Size.Empty).Width + 18), Math.Max(1, (bounds.Width - 4 * inset) / 3));
        int height = Math.Min(50, Math.Max(1, (bounds.Height - 3 * inset) / 2));
        int left = (slot % 3) switch
        {
            0 => bounds.Left + inset,
            1 => bounds.Left + (bounds.Width - width) / 2,
            _ => bounds.Right - inset - width,
        };
        int top = slot < 3 ? bounds.Top + inset : bounds.Bottom - inset - height;
        button.SetBounds(left, top, width, height);
    }

    private async Task ShowQrAsync()
    {
        if (session is null || sharing is { IsCompleted: false }) return;
        qr.Enabled = start.Enabled = false;
        try
        {
            Uri link = await share.PublishAsync(session.Montage);
            if (IsDisposed || closed.IsCancellationRequested) return;
            using var dialog = new QrForm(link);
            dialog.ShowDialog(this);
        }
        catch (Exception error)
        {
            if (!IsDisposed) status.Text = error.Message;
        }
        finally
        {
            if (!IsDisposed) qr.Enabled = start.Enabled = true;
        }
    }

    private void PrintSession(bool prompt)
    {
        if (session is null) return;
        try
        {
            if (PhotoPrinter.Print(this, session.Montage, printing, prompt))
                status.Text = "Tirage envoyé à Windows.";
        }
        catch (Exception error) { status.Text = error.Message; }
    }

    private void UpdatePreview()
    {
        if (reviewOrResult || camera is null) return;
        if (camera.Error is string error && !takingPhotos)
        {
            status.Text = error;
            start.Enabled = false;
            return;
        }
        Bitmap? frame = camera.ReadFrame();
        if (frame is null) return;
        if (takingPhotos) OperatorForm.ReplaceImage(image, frame);
        else frame.Dispose();
        if (!takingPhotos && !start.Enabled)
        {
            start.Enabled = true;
            status.Text = "";
        }
    }

    private async Task CaptureAsync()
    {
        if (takingPhotos) return;
        CancellationToken token = closed.Token;
        takingPhotos = true;
        reviewOrResult = false;
        start.Enabled = false;
        print.Visible = false;
        qr.Visible = false;
        session = null;
        Present("Capture", "Placez-vous face à l’appareil.");
        var frames = new List<Bitmap>();
        try
        {
            if (camera is not null) OperatorForm.ReplaceImage(image, camera.ReadFrame());
            var pending = store.BeginSession(item.Id);
            for (int i = 0; i < item.Poses; i++)
            {
                if (camera is null) OperatorForm.ReplaceImage(image, PhotoLayout.Placeholder(i + 1));
                int seconds = i == 0 ? item.FirstDelay : item.NextDelay;
                for (int count = seconds; count > 0; count--)
                {
                    status.Text = $"Photo {i + 1} sur {item.Poses} · Regardez l’objectif";
                    image.SetMoment(count.ToString());
                    await Task.Delay(1000, token);
                }
                token.ThrowIfCancellationRequested();
                image.SetMoment(null);
                Bitmap frame = camera is null ? PhotoLayout.Placeholder(i + 1) :
                    camera.ReadFrame() ?? throw new InvalidOperationException("La webcam ne transmet plus d’image.");
                frames.Add(frame);
                frame.Save(Path.Combine(pending.Directory, $"photo-{i + 1:00}.jpg"), ImageFormat.Jpeg);
                if (item.ReviewDelay > 0)
                {
                    reviewOrResult = true;
                    status.Text = $"Aperçu de la photo {i + 1} sur {item.Poses}";
                    OperatorForm.ReplaceImage(image, new Bitmap(frame));
                    await Task.Delay(item.ReviewDelay * 1000, token);
                    reviewOrResult = false;
                }
            }

            reviewOrResult = true;
            Present("Traitement", "Vos photos sont en cours d’assemblage.");
            image.SetMoment("Un instant…");
            image.Update();
            token.ThrowIfCancellationRequested();
            using var montage = PhotoLayout.Compose(frames, store.GetOverlay(item), item.Zones, item.TextLayers);
            string temporary = pending.Montage + ".tmp";
            montage.Save(temporary, ImageFormat.Jpeg);
            File.Move(temporary, pending.Montage);
            string resultMessage = "Votre montage est prêt.";
            if (item.Gif is { Enabled: true } gif)
            {
                try { await Task.Run(() => AnimatedGif.Save(pending.Animation, frames, gif.DelayMilliseconds, gif.Reverse)); }
                catch (Exception error)
                {
                    System.Diagnostics.Trace.TraceError(error.ToString());
                    resultMessage = "Le montage est prêt. L’animation n’a pas pu être créée.";
                }
                token.ThrowIfCancellationRequested();
            }
            session = pending;
            reviewOrResult = true;
            OperatorForm.ReplaceImage(image, new Bitmap(montage));
            start.Text = "Nouvelle session";
            Present("Résultat", resultMessage, showStart: true);
            secondary.Text = "Voir le GIF";
            secondary.Visible = File.Exists(pending.Animation);
            PlaceResultButtons();
            print.Visible = resultOptions.Print.Visible;
            qr.Visible = resultOptions.Qr.Visible;
            if (printing.AutoPrint)
            {
                await Task.Yield();
                if (!token.IsCancellationRequested)
                    PrintSession(prompt: false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (!IsDisposed)
            {
                reviewOrResult = false;
                start.Text = "Démarrer les photos";
                Present("Accueil", error.Message, showWelcome: true, showStart: true);
            }
        }
        finally
        {
            foreach (var frame in frames) frame.Dispose();
            takingPhotos = false;
            if (!IsDisposed) start.Enabled = camera is null || camera.Error is null;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs args)
    {
        closed.Cancel();
        timer.Stop();
        camera?.Dispose();
        _ = CloseShareAsync();
        base.OnFormClosed(args);
    }

    private async Task CloseShareAsync()
    {
        try
        {
            if (sharing is not null) await sharing;
            await share.DisposeAsync();
        }
        catch (Exception error) { System.Diagnostics.Trace.TraceError(error.ToString()); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            image.Image?.Dispose();
            closed.Dispose();
        }
        base.Dispose(disposing);
    }
}
