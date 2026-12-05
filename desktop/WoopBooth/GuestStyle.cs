using System.Drawing.Drawing2D;

namespace WoopBooth;

internal static class GuestStyle
{
    internal static readonly Color Ink = Color.FromArgb(20, 24, 25);
    internal static readonly Color Paper = Color.FromArgb(245, 245, 233);
    internal static readonly Color Muted = Color.FromArgb(190, 202, 190);
    internal static readonly Color Lime = Color.FromArgb(210, 245, 130);
    private static readonly Color Surface = Color.FromArgb(33, 41, 39);
    private static readonly Color Edge = Color.FromArgb(76, 91, 83);

    internal static Button Button(string text, bool primary)
    {
        var button = new Button
        {
            Text = text, UseVisualStyleBackColor = false, FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Lime : Surface, ForeColor = primary ? Ink : Paper,
            Font = new Font("Segoe UI", primary ? 16 : 11, primary ? FontStyle.Bold : FontStyle.Regular)
        };
        button.FlatAppearance.BorderColor = primary ? Lime : Edge;
        if (primary)
        {
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(169, 208, 77);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(224, 255, 165);
        }
        return button;
    }

    internal static Control Welcome(int poses)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(12),
            BackColor = Surface, ColumnCount = 2, RowCount = 1
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var copy = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
            Padding = new Padding(20, 0, 0, 0)
        };
        copy.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        copy.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        copy.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        copy.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        copy.Controls.Add(new Label
        {
            Text = "Prenez\nla pose !", AutoSize = true, Margin = new Padding(0, 0, 0, 16),
            Font = new Font("Segoe UI", 39, FontStyle.Bold), ForeColor = Paper
        }, 0, 1);
        copy.Controls.Add(new Label
        {
            Text = poses == 1 ? "Un compte à rebours, une photo." : $"Un compte à rebours pour chacune des {poses} photos.",
            AutoSize = true, Margin = Padding.Empty, Padding = new Padding(0, 0, 4, 0), ForeColor = Muted
        }, 0, 2);
        panel.Controls.Add(copy, 0, 0);
        panel.Controls.Add(new WelcomeArt { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Surface }, 1, 0);
        return panel;
    }

    private sealed class WelcomeArt : Control
    {
        public WelcomeArt()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float scale = Math.Min(ClientSize.Width / 340f, ClientSize.Height / 300f);
            if (scale <= 0) return;

            Graphics drawing = e.Graphics;
            drawing.SmoothingMode = SmoothingMode.AntiAlias;
            drawing.TranslateTransform(ClientSize.Width / 2f, ClientSize.Height / 2f);
            drawing.ScaleTransform(scale, scale);

            using var track = new Pen(Edge, 1);
            drawing.DrawEllipse(track, -140, -139, 280, 278);
            drawing.DrawEllipse(track, -118, -117, 236, 234);
            DrawPhoto(drawing, -46, -94, -15, Color.FromArgb(183, 210, 185), Color.FromArgb(53, 87, 67));
            DrawPhoto(drawing, -24, -98, 14, Paper, Color.FromArgb(45, 59, 52));
            DrawSpark(drawing, -117, -56, 13);
            DrawSpark(drawing, 116, 65, 16);
            DrawSpark(drawing, 105, -91, 8);
        }

        private static void DrawPhoto(Graphics drawing, int x, int y, int angle, Color mat, Color photo)
        {
            GraphicsState state = drawing.Save();
            drawing.TranslateTransform(x, y);
            drawing.RotateTransform(angle);
            using var paper = new SolidBrush(mat);
            using var backdrop = new SolidBrush(photo);
            using var circle = new SolidBrush(Lime);
            using var arc = new Pen(Lime, 3);
            drawing.FillRectangle(paper, 0, 0, 118, 166);
            drawing.FillRectangle(backdrop, 10, 10, 98, 123);
            drawing.FillEllipse(circle, 45, 41, 28, 28);
            drawing.DrawArc(arc, 28, 81, 62, 42, 190, 160);
            drawing.Restore(state);
        }

        private static void DrawSpark(Graphics drawing, int x, int y, int radius)
        {
            using var color = new SolidBrush(Lime);
            Point[] points =
            [
                new(x, y - radius), new(x + 2, y - 2), new(x + radius, y), new(x + 2, y + 2),
                new(x, y + radius), new(x - 2, y + 2), new(x - radius, y), new(x - 2, y - 2),
            ];
            drawing.FillPolygon(color, points);
        }
    }
}

internal sealed class GuestStage : PictureBox
{
    private string? moment;

    public GuestStage()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        SizeMode = PictureBoxSizeMode.Zoom;
        BackColor = GuestStyle.Ink;
        AccessibleName = "Aperçu photo";
    }

    internal void SetMoment(string? text)
    {
        moment = text;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (moment is null) return;

        if (moment.Length == 1 || int.TryParse(moment, out _))
        {
            int diameter = Math.Min(180, Math.Min(ClientSize.Width, ClientSize.Height) * 2 / 3);
            if (diameter < 1) return;
            var bounds = new Rectangle((ClientSize.Width - diameter) / 2, (ClientSize.Height - diameter) / 2, diameter, diameter);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(GuestStyle.Ink);
            using var ring = new Pen(GuestStyle.Lime, 4);
            using var number = new Font("Segoe UI", diameter * 0.34f, FontStyle.Bold);
            e.Graphics.FillEllipse(fill, bounds);
            e.Graphics.DrawEllipse(ring, bounds);
            TextRenderer.DrawText(e.Graphics, moment, number, bounds, GuestStyle.Paper,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        else
        {
            using var cover = new SolidBrush(Color.FromArgb(226, GuestStyle.Ink));
            using var title = new Font("Segoe UI", 32, FontStyle.Bold);
            e.Graphics.FillRectangle(cover, ClientRectangle);
            TextRenderer.DrawText(e.Graphics, moment, title, ClientRectangle, GuestStyle.Paper,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
