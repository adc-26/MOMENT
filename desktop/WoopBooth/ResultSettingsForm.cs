namespace WoopBooth;

internal sealed class ResultSettingsForm : Form
{
    internal ResultOptions Options { get; private set; }

    internal ResultSettingsForm(ResultOptions options)
    {
        Options = options;
        Text = "Écran de résultat · WoopBooth";
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(620, 370);
        MinimumSize = new Size(600, 390);
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(14) };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        Controls.Add(shell);
        var print = new ButtonEditor("Impression", options.Print);
        var qr = new ButtonEditor("Code QR", options.Qr);
        shell.Controls.Add(print, 0, 0);
        shell.Controls.Add(qr, 1, 0);
        var status = new Label { ForeColor = Color.DarkRed, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        shell.Controls.Add(status, 0, 1);
        shell.SetColumnSpan(status, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var apply = new Button { AutoSize = true, Text = "Appliquer" };
        var cancel = new Button { AutoSize = true, Text = "Annuler", DialogResult = DialogResult.Cancel };
        OperatorDialogStyle.Apply(this, apply, cancel);
        buttons.Controls.AddRange([apply, cancel]);
        shell.Controls.Add(buttons, 0, 2);
        shell.SetColumnSpan(buttons, 2);
        AcceptButton = apply;
        CancelButton = cancel;
        apply.Click += (_, _) =>
        {
            var result = new ResultOptions(print.Value, qr.Value);
            if (!result.IsValid())
            {
                status.Text = "Renseigne les libellés et donne une position différente aux deux boutons visibles.";
                return;
            }
            Options = result;
            DialogResult = DialogResult.OK;
        };
    }

    private sealed class ButtonEditor : GroupBox
    {
        private readonly CheckBox visible = new() { Text = "Afficher ce bouton", AutoSize = true };
        private readonly TextBox caption = new() { MaxLength = 30, Dock = DockStyle.Top };
        private readonly ComboBox position = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button color = new() { Text = "Couleur du bouton", AutoSize = true, UseVisualStyleBackColor = false };

        public ResultButton Value => new(visible.Checked, caption.Text.Trim(), (ButtonPosition)position.SelectedIndex, color.BackColor.ToArgb());

        internal ButtonEditor(string title, ResultButton options)
        {
            Text = title;
            Dock = DockStyle.Fill;
            var fields = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(10) };
            Controls.Add(fields);
            visible.Checked = options.Visible;
            caption.Text = options.Caption;
            caption.Width = 210;
            position.Width = 210;
            position.Items.AddRange(["Haut gauche", "Haut centre", "Haut droite", "Bas gauche", "Bas centre", "Bas droite"]);
            position.SelectedIndex = (int)options.Position;
            color.BackColor = Color.FromArgb(options.Color | unchecked((int)0xff000000));
            color.ForeColor = Foreground(color.BackColor);
            fields.Controls.AddRange([visible, Caption("Libellé"), caption, Caption("Position sur le montage"), position, color]);
            color.Click += (_, _) =>
            {
                using var dialog = new ColorDialog { Color = color.BackColor };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                color.BackColor = dialog.Color;
                color.ForeColor = Foreground(dialog.Color);
            };
        }

        private static Label Caption(string text) => new() { AutoSize = true, Text = text, Margin = new Padding(3, 10, 3, 2) };
    }

    internal static Color Foreground(Color background)
    {
        static double Linear(int value)
        {
            double channel = value / 255.0;
            return channel <= .04045 ? channel / 12.92 : Math.Pow((channel + .055) / 1.055, 2.4);
        }
        double luminance = .2126 * Linear(background.R) + .7152 * Linear(background.G) + .0722 * Linear(background.B);
        return luminance > .179 ? Color.Black : Color.White;
    }
}
