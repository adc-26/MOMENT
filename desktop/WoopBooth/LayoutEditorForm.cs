namespace WoopBooth;

internal sealed class LayoutEditorForm : Form
{
    private const int MontageWidth = 1800;
    private const int MontageHeight = 1200;

    private readonly Rectangle[] zones;
    private readonly ComboBox zonePicker = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown x = Coordinate(0, MontageWidth - 1);
    private readonly NumericUpDown y = Coordinate(0, MontageHeight - 1);
    private readonly NumericUpDown width = Coordinate(1, MontageWidth);
    private readonly NumericUpDown height = Coordinate(1, MontageHeight);
    private readonly Canvas canvas = new() { Dock = DockStyle.Fill, BackColor = OperatorDialogStyle.Canvas };
    private readonly Bitmap? overlay;
    private bool syncing;
    private Point? dragStart;
    private Point dragOrigin;

    public Rectangle[] Zones => (Rectangle[])zones.Clone();

    internal LayoutEditorForm(Rectangle[] zones, string? overlayPath)
    {
        ArgumentNullException.ThrowIfNull(zones);
        if (zones.Length is < 1 or > 3)
            throw new ArgumentOutOfRangeException(nameof(zones));
        this.zones = zones.Select(FitToMontage).ToArray();

        Text = "Zones photo · WoopBooth";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 10);
        MinimumSize = new Size(640, 450);
        ClientSize = new Size(850, 580);
        BackColor = Color.FromArgb(243, 246, 251);
        ForeColor = Color.FromArgb(25, 38, 58);
        ShowInTaskbar = false;
        MinimizeBox = false;

        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(16) };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 245));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(shell);

        var instructions = new Label
        {
            AutoSize = true,
            Margin = new Padding(3, 0, 3, 12),
            Text = "Déplace une zone dans l’aperçu ou règle sa position et ses dimensions."
        };
        shell.Controls.Add(instructions, 0, 0);
        shell.SetColumnSpan(instructions, 2);
        shell.Controls.Add(canvas, 0, 1);

        var settings = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(10, 0, 0, 0) };
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
        for (int i = 0; i < zones.Length; i++)
            zonePicker.Items.Add($"Photo {i + 1}");
        AddField(settings, 0, "Zone photo", zonePicker);
        AddField(settings, 1, "Gauche (px)", x);
        AddField(settings, 2, "Haut (px)", y);
        AddField(settings, 3, "Largeur (px)", width);
        AddField(settings, 4, "Hauteur (px)", height);
        shell.Controls.Add(settings, 1, 1);

        var apply = new Button { AutoSize = true, Text = "Appliquer", DialogResult = DialogResult.OK };
        var cancel = new Button { AutoSize = true, Text = "Annuler", DialogResult = DialogResult.Cancel, CausesValidation = false };
        OperatorDialogStyle.Apply(this, apply, cancel);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        actions.Controls.AddRange([apply, cancel]);
        shell.Controls.Add(actions, 0, 2);
        shell.SetColumnSpan(actions, 2);
        AcceptButton = apply;
        CancelButton = cancel;

        if (overlayPath is not null)
            overlay = PhotoLayout.LoadImage(overlayPath);

        zonePicker.SelectedIndexChanged += (_, _) => ShowZone();
        foreach (NumericUpDown coordinate in new[] { x, y, width, height })
            coordinate.ValueChanged += (_, _) => UpdateZoneFromFields(coordinate);
        canvas.Paint += PaintCanvas;
        canvas.MouseDown += BeginDrag;
        canvas.MouseMove += MoveZone;
        canvas.MouseUp += (_, _) => canvas.Capture = false;
        canvas.MouseCaptureChanged += (_, _) => { if (!canvas.Capture) dragStart = null; };
        zonePicker.SelectedIndex = 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            overlay?.Dispose();
        base.Dispose(disposing);
    }

    private static NumericUpDown Coordinate(int minimum, int maximum) =>
        new() { Dock = DockStyle.Fill, Minimum = minimum, Maximum = maximum };

    private static void AddField(TableLayoutPanel settings, int row, string label, Control field)
    {
        settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        settings.Controls.Add(new Label { Text = label, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, row);
        field.AccessibleName = label;
        settings.Controls.Add(field, 1, row);
    }

    private static Rectangle FitToMontage(Rectangle zone)
    {
        int left = Math.Clamp(zone.X, 0, MontageWidth - 1);
        int top = Math.Clamp(zone.Y, 0, MontageHeight - 1);
        return new Rectangle(left, top, Math.Clamp(zone.Width, 1, MontageWidth - left),
            Math.Clamp(zone.Height, 1, MontageHeight - top));
    }

    private void ShowZone()
    {
        Rectangle zone = zones[zonePicker.SelectedIndex];
        syncing = true;
        x.Value = zone.X;
        y.Value = zone.Y;
        width.Value = zone.Width;
        height.Value = zone.Height;
        syncing = false;
        canvas.Invalidate();
    }

    private void UpdateZoneFromFields(NumericUpDown coordinate)
    {
        if (syncing)
            return;

        var proposed = new Rectangle((int)x.Value, (int)y.Value, (int)width.Value, (int)height.Value);
        if (coordinate == x)
            proposed.X = Math.Min(proposed.X, MontageWidth - proposed.Width);
        if (coordinate == y)
            proposed.Y = Math.Min(proposed.Y, MontageHeight - proposed.Height);

        zones[zonePicker.SelectedIndex] = FitToMontage(proposed);
        ShowZone();
    }

    private RectangleF PreviewBounds()
    {
        const int margin = 14;
        float scale = Math.Max(0, Math.Min((canvas.ClientSize.Width - margin * 2f) / MontageWidth,
            (canvas.ClientSize.Height - margin * 2f) / MontageHeight));
        float w = MontageWidth * scale;
        float h = MontageHeight * scale;
        return new RectangleF((canvas.ClientSize.Width - w) / 2, (canvas.ClientSize.Height - h) / 2, w, h);
    }

    private static RectangleF ToPreview(Rectangle zone, RectangleF preview)
    {
        float scale = preview.Width / MontageWidth;
        return new RectangleF(preview.X + zone.X * scale, preview.Y + zone.Y * scale, zone.Width * scale, zone.Height * scale);
    }

    private void PaintCanvas(object? sender, PaintEventArgs e)
    {
        RectangleF preview = PreviewBounds();
        if (preview.IsEmpty)
            return;

        e.Graphics.FillRectangle(Brushes.White, preview);
        using var fill = new SolidBrush(Color.FromArgb(204, 219, 242));
        using var border = new Pen(Color.FromArgb(96, 116, 145));
        using var selected = new Pen(Color.FromArgb(33, 75, 156), 3);
        using var labelFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 0; i < zones.Length; i++)
        {
            RectangleF box = ToPreview(zones[i], preview);
            e.Graphics.FillRectangle(fill, box);
            e.Graphics.DrawString($"Photo {i + 1}", Font, Brushes.Black, box, labelFormat);
        }

        if (overlay is not null)
            e.Graphics.DrawImage(overlay, preview);

        for (int i = 0; i < zones.Length; i++)
        {
            RectangleF box = ToPreview(zones[i], preview);
            e.Graphics.DrawRectangle(i == zonePicker.SelectedIndex ? selected : border, box.X, box.Y, box.Width, box.Height);
        }
    }

    private void BeginDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        RectangleF preview = PreviewBounds();
        for (int i = zones.Length - 1; i >= 0; i--)
        {
            if (!ToPreview(zones[i], preview).Contains(e.Location))
                continue;

            zonePicker.SelectedIndex = i;
            dragStart = e.Location;
            dragOrigin = zones[i].Location;
            canvas.Capture = true;
            return;
        }
    }

    private void MoveZone(object? sender, MouseEventArgs e)
    {
        float previewWidth = PreviewBounds().Width;
        if (dragStart is not Point start || previewWidth <= 0)
            return;

        int index = zonePicker.SelectedIndex;
        Rectangle zone = zones[index];
        float ratio = MontageWidth / previewWidth;
        zone.X = Math.Clamp(dragOrigin.X + (int)Math.Round((e.X - start.X) * ratio), 0, MontageWidth - zone.Width);
        zone.Y = Math.Clamp(dragOrigin.Y + (int)Math.Round((e.Y - start.Y) * ratio), 0, MontageHeight - zone.Height);
        zones[index] = zone;
        ShowZone();
    }

    private sealed class Canvas : Panel
    {
        public Canvas()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }
}
