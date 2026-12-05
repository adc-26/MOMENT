namespace WoopBooth;

internal sealed class AnimationPreviewForm : Form
{
    private readonly Image animation;

    internal AnimationPreviewForm(string path)
    {
        animation = Image.FromFile(path);
        Text = "Animation de la session · WoopBooth";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(750, 650);
        MinimumSize = new Size(440, 350);
        BackColor = GuestStyle.Ink;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        Controls.Add(layout);
        layout.Controls.Add(new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom,
            Image = animation, AccessibleName = "GIF de la session" }, 0, 0);
        var done = GuestStyle.Button("Fermer", primary: false);
        done.DialogResult = DialogResult.OK;
        done.Dock = DockStyle.Right;
        done.Width = 108;
        layout.Controls.Add(done, 0, 1);
        AcceptButton = CancelButton = done;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) animation.Dispose();
    }
}
