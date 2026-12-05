using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace WoopBooth;

internal sealed class TextLayerForm : Form
{
    private readonly List<TextLayer> draft;
    private readonly Image? background;
    private readonly ListBox layerList = new() { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = "Calques de texte" };
    private readonly TextBox content = new() { Dock = DockStyle.Fill, MaxLength = 100 };
    private readonly NumericUpDown x = Number(0, PhotoZone.CanvasWidth - 1);
    private readonly NumericUpDown y = Number(0, PhotoZone.CanvasHeight - 1);
    private readonly NumericUpDown size = Number(16, 200);
    private readonly Button color = ButtonWith("Choisir la couleur");
    private readonly Button remove = ButtonWith("Supprimer");
    private readonly Button up = ButtonWith("Monter");
    private readonly Button down = ButtonWith("Descendre");
    private readonly Label status = new() { Dock = DockStyle.Fill, ForeColor = Color.DarkRed, TextAlign = ContentAlignment.MiddleLeft };
    private readonly PreviewPanel preview = new() { Dock = DockStyle.Fill, BackColor = OperatorDialogStyle.Canvas };
    private readonly TableLayoutPanel fields;
    private bool syncing;

    public TextLayer[] Layers { get; private set; }

    internal TextLayerForm(TextLayer[] layers) : this(layers, null) { }

    internal TextLayerForm(TextLayer[] layers, Image? background)
    {
        Layers = layers.ToArray();
        draft = layers.ToList();
        this.background = background;
        Text = "Calques de texte · WoopBooth";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(920, 600);
        MinimumSize = new Size(760, 550);
        BackColor = Color.FromArgb(243, 246, 251);
        ForeColor = Color.FromArgb(25, 38, 58);
        ShowInTaskbar = false;
        MinimizeBox = false;

        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(14) };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 315));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(shell);

        var sidebar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(0, 0, 10, 0) };
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sidebar.Controls.Add(new Label { AutoSize = true, Text = "Ordre des calques" }, 0, 0);
        sidebar.Controls.Add(layerList, 0, 1);
        shell.Controls.Add(sidebar, 0, 0);
        shell.Controls.Add(preview, 1, 0);

        var add = ButtonWith("Ajouter");
        var management = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 2 };
        management.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        management.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        management.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        management.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        foreach (Button button in new[] { add, remove, up, down })
        {
            button.Dock = DockStyle.Fill;
            management.Controls.Add(button);
        }
        sidebar.Controls.Add(management, 0, 2);
        fields = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 5, Padding = new Padding(0, 8, 0, 0) };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddField(0, "Texte", content);
        AddField(1, "Gauche (px)", x);
        AddField(2, "Haut (px)", y);
        AddField(3, "Taille (px)", size);
        AddField(4, "Couleur", color);
        sidebar.Controls.Add(fields, 0, 3);

        var apply = ButtonWith("Appliquer");
        var cancel = ButtonWith("Annuler");
        OperatorDialogStyle.Apply(this, apply, cancel, add, remove, up, down);
        cancel.DialogResult = DialogResult.Cancel;
        cancel.CausesValidation = false;
        shell.Controls.Add(status, 0, 1);
        shell.Controls.Add(Buttons(FlowDirection.RightToLeft, apply, cancel), 1, 1);
        AcceptButton = apply;
        CancelButton = cancel;

        layerList.SelectedIndexChanged += (_, _) => ShowSelection();
        content.TextChanged += (_, _) => UpdateLayer();
        x.ValueChanged += (_, _) => UpdateLayer();
        y.ValueChanged += (_, _) => UpdateLayer();
        size.ValueChanged += (_, _) => UpdateLayer();
        color.Click += (_, _) => PickColor();
        add.Click += (_, _) => AddLayer();
        remove.Click += (_, _) => RemoveLayer();
        up.Click += (_, _) => MoveLayer(-1);
        down.Click += (_, _) => MoveLayer(1);
        apply.Click += (_, _) => ApplyChanges();
        preview.Paint += PaintPreview;
        RefreshList(draft.Count == 0 ? -1 : 0);
    }

    private static NumericUpDown Number(int min, int max) => new() { Dock = DockStyle.Fill, Minimum = min, Maximum = max };

    private static Button ButtonWith(string text) => new() { AutoSize = true, Text = text };

    private static FlowLayoutPanel Buttons(FlowDirection direction, params Button[] buttons)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, FlowDirection = direction };
        panel.Controls.AddRange(buttons);
        return panel;
    }

    private void AddField(int row, string label, Control field)
    {
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.Controls.Add(new Label { Text = label, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, row);
        field.AccessibleName = label;
        fields.Controls.Add(field, 1, row);
    }

    private void RefreshList(int selected)
    {
        syncing = true;
        layerList.BeginUpdate();
        try
        {
            layerList.Items.Clear();
            foreach (TextLayer layer in draft)
                layerList.Items.Add(LabelFor(layer));
            layerList.SelectedIndex = selected;
        }
        finally
        {
            layerList.EndUpdate();
            syncing = false;
        }
        ShowSelection();
    }

    private static string LabelFor(TextLayer layer) => string.IsNullOrWhiteSpace(layer.Text) ? "(Texte vide)" : layer.Text;

    private void ShowSelection()
    {
        if (syncing) return;
        int index = layerList.SelectedIndex;
        fields.Enabled = remove.Enabled = index >= 0;
        up.Enabled = index > 0;
        down.Enabled = index >= 0 && index < draft.Count - 1;

        syncing = true;
        try
        {
            if (index >= 0)
            {
                TextLayer layer = draft[index];
                content.Text = layer.Text;
                x.Value = Math.Clamp(layer.X, x.Minimum, x.Maximum);
                y.Value = Math.Clamp(layer.Y, y.Minimum, y.Maximum);
                size.Value = Math.Clamp(layer.Size, size.Minimum, size.Maximum);
                SetColor(Opaque(layer.Color));
            }
            else
            {
                content.Clear();
            }
        }
        finally { syncing = false; }
        preview.Invalidate();
    }

    private void UpdateLayer()
    {
        int index = layerList.SelectedIndex;
        if (syncing || index < 0) return;

        var layer = new TextLayer(content.Text, (int)x.Value, (int)y.Value, (int)size.Value, color.BackColor.ToArgb());
        draft[index] = layer;
        string label = LabelFor(layer);
        if (!Equals(layerList.Items[index], label))
        {
            syncing = true;
            try
            {
                layerList.Items[index] = label;
                layerList.SelectedIndex = index;
            }
            finally { syncing = false; }
        }
        status.Text = "";
        preview.Invalidate();
    }

    private void AddLayer()
    {
        draft.Add(new TextLayer("Nouveau texte", 90, 90, 64, Color.FromArgb(25, 38, 58).ToArgb()));
        status.Text = "";
        RefreshList(draft.Count - 1);
        content.Focus();
        content.SelectAll();
    }

    private void RemoveLayer()
    {
        int index = layerList.SelectedIndex;
        if (index < 0) return;
        draft.RemoveAt(index);
        status.Text = "";
        RefreshList(Math.Min(index, draft.Count - 1));
    }

    private void MoveLayer(int offset)
    {
        int index = layerList.SelectedIndex;
        int target = index + offset;
        if (index < 0 || target < 0 || target >= draft.Count) return;
        (draft[target], draft[index]) = (draft[index], draft[target]);
        RefreshList(target);
    }

    private void PickColor()
    {
        using var picker = new ColorDialog { Color = color.BackColor, FullOpen = true };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        SetColor(picker.Color);
        UpdateLayer();
    }

    private void SetColor(Color value)
    {
        color.UseVisualStyleBackColor = false;
        color.BackColor = value;
        color.ForeColor = value.GetBrightness() < 0.46f ? Color.White : Color.Black;
    }

    private void ApplyChanges()
    {
        TextLayer[] candidate = draft.Select(layer => layer with { Text = layer.Text.Trim() }).ToArray();
        int invalid = Array.FindIndex(candidate, layer => !layer.IsValid);
        if (invalid >= 0)
        {
            layerList.SelectedIndex = invalid;
            status.Text = "Ce calque contient des réglages invalides.";
            content.Focus();
            return;
        }

        Layers = candidate;
        DialogResult = DialogResult.OK;
    }

    private void PaintPreview(object? sender, PaintEventArgs e)
    {
        const float margin = 14;
        float scale = Math.Min((preview.ClientSize.Width - 2 * margin) / PhotoZone.CanvasWidth,
            (preview.ClientSize.Height - 2 * margin) / PhotoZone.CanvasHeight);
        if (scale <= 0) return;

        float width = PhotoZone.CanvasWidth * scale;
        float height = PhotoZone.CanvasHeight * scale;
        var bounds = new RectangleF((preview.ClientSize.Width - width) / 2, (preview.ClientSize.Height - height) / 2, width, height);
        e.Graphics.FillRectangle(Brushes.LightGray, bounds);
        if (background is not null)
            e.Graphics.DrawImage(background, bounds);

        GraphicsState state = e.Graphics.Save();
        e.Graphics.SetClip(bounds);
        e.Graphics.TranslateTransform(bounds.X, bounds.Y);
        e.Graphics.ScaleTransform(scale, scale);
        e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using StringFormat format = StringFormat.GenericTypographic;
        using var outline = new Pen(Color.FromArgb(33, 75, 156), 1 / scale) { DashStyle = DashStyle.Dash };
        RectangleF? selection = null;
        for (int i = 0; i < draft.Count; i++)
        {
            TextLayer layer = draft[i];
            if (!layer.IsValid) continue;
            using var font = new Font("Segoe UI", layer.Size, FontStyle.Regular, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Opaque(layer.Color));
            var origin = new PointF(layer.X, layer.Y);
            e.Graphics.DrawString(layer.Text, font, brush, origin, format);
            if (i == layerList.SelectedIndex)
            {
                SizeF measured = e.Graphics.MeasureString(layer.Text, font, origin, format);
                selection = new RectangleF(origin, measured);
            }
        }
        if (selection is { } rectangle)
            e.Graphics.DrawRectangle(outline, rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);
        e.Graphics.Restore(state);
    }

    private static Color Opaque(int argb) => Color.FromArgb(argb | unchecked((int)0xff000000));

    private sealed class PreviewPanel : Panel
    {
        internal PreviewPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }
}
