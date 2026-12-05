using QRCoder;

namespace WoopBooth;

internal sealed class QrForm : Form
{
    private readonly Bitmap qrImage;

    internal QrForm(Uri link)
    {
        Text = "Récupérer le montage · WoopBooth";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(430, 475);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 10);
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 4 };
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        Controls.Add(shell);
        shell.Controls.Add(OperatorForm.Heading("Scanne le code QR", 17), 0, 0);
        using var data = QRCodeGenerator.GenerateQrCode(link.AbsoluteUri, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(data);
        using var stream = new MemoryStream(png.GetGraphic(10));
        using var bitmap = new Bitmap(stream);
        qrImage = new Bitmap(bitmap);
        shell.Controls.Add(new PictureBox { Image = qrImage, Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom,
            AccessibleName = "Code QR du montage" }, 0, 1);
        shell.Controls.Add(new Label { Text = "Connecte ton téléphone au même réseau que la borne.",
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter }, 0, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var done = new Button { Text = "Fermer", AutoSize = true, DialogResult = DialogResult.OK };
        actions.Controls.Add(done);
        shell.Controls.Add(actions, 0, 3);
        AcceptButton = CancelButton = done;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) qrImage.Dispose();
        base.Dispose(disposing);
    }
}
