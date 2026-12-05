using System.Drawing.Printing;

namespace WoopBooth;

internal sealed class PrintSettingsForm : Form
{
    private readonly ComboBox printer = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown copies = Number(1, 99);
    private readonly NumericUpDown scale = Number(80, 120, 1);
    private readonly NumericUpDown horizontal = Number(-10, 10, 1);
    private readonly NumericUpDown vertical = Number(-10, 10, 1);
    private readonly CheckBox automatic = new() { AutoSize = true, Text = "Imprimer automatiquement après chaque session" };
    private readonly Label status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };

    internal PrintProfile Profile { get; private set; }

    internal PrintSettingsForm(PrintProfile profile, Action<PrintProfile> printTest)
    {
        Profile = profile;
        Text = "Impression · 10 × 15 cm";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(600, 370);
        MinimumSize = new Size(530, 405);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("Segoe UI", 10);

        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(18) };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 245));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(fields);

        var choices = PrinterSettings.InstalledPrinters.Cast<string>()
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .Select(name => new PrinterChoice(name, name)).ToList();
        choices.Insert(0, new PrinterChoice(null, "Imprimante Windows par défaut"));
        PrinterChoice? selected = choices.FirstOrDefault(choice => string.Equals(choice.Name, profile.PrinterName, StringComparison.OrdinalIgnoreCase));
        if (selected is null)
        {
            selected = new PrinterChoice(profile.PrinterName, $"{profile.PrinterName} (indisponible)");
            choices.Add(selected);
        }
        printer.Items.AddRange(choices.Cast<object>().ToArray());
        printer.SelectedItem = selected;

        copies.Value = Math.Clamp(profile.Copies, 1, 99);
        scale.Value = Math.Clamp(profile.ScalePercent, 80m, 120m);
        horizontal.Value = Math.Clamp(profile.OffsetXMillimeters, -10m, 10m);
        vertical.Value = Math.Clamp(profile.OffsetYMillimeters, -10m, 10m);
        automatic.Checked = profile.AutoPrint;

        AddField(fields, "Imprimante", printer);
        AddField(fields, "Nombre d’exemplaires", copies);
        AddField(fields, "Échelle (%)", scale);
        AddField(fields, "Décalage horizontal (mm)", horizontal);
        AddField(fields, "Décalage vertical (mm)", vertical);
        AddFullRow(fields, automatic, 32);
        AddFullRow(fields, status, 40);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var save = new Button { AutoSize = true, Text = "Appliquer", DialogResult = DialogResult.OK };
        save.Click += (_, _) => Profile = ReadProfile();
        var cancel = new Button { AutoSize = true, Text = "Annuler", DialogResult = DialogResult.Cancel };
        var test = new Button { AutoSize = true, Text = "Imprimer un test" };
        OperatorDialogStyle.Apply(this, save, cancel, test);
        test.Click += (_, _) =>
        {
            try
            {
                printTest(ReadProfile());
                status.Text = "Tirage de test envoyé à Windows.";
            }
            catch (Exception error)
            {
                status.Text = "Échec de l’impression du test.";
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        actions.Controls.AddRange([save, cancel, test]);
        AddFullRow(fields, actions, 40);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private PrintProfile ReadProfile() => new(
        (printer.SelectedItem as PrinterChoice)?.Name,
        (int)copies.Value,
        scale.Value,
        horizontal.Value,
        vertical.Value,
        automatic.Checked);

    private static NumericUpDown Number(int min, int max, int decimalPlaces = 0) => new()
    {
        Dock = DockStyle.Left,
        Minimum = min,
        Maximum = max,
        DecimalPlaces = decimalPlaces,
        Increment = decimalPlaces == 0 ? 1m : 0.1m,
        Width = 100,
    };

    private static void AddField(TableLayoutPanel fields, string label, Control control)
    {
        int row = fields.RowCount++;
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        fields.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        fields.Controls.Add(control, 1, row);
    }

    private static void AddFullRow(TableLayoutPanel fields, Control control, int height)
    {
        int row = fields.RowCount++;
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        fields.Controls.Add(control, 0, row);
        fields.SetColumnSpan(control, 2);
    }

    private sealed record PrinterChoice(string? Name, string Label)
    {
        public override string ToString() => Label;
    }
}
