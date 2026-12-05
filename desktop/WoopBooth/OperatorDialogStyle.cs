namespace WoopBooth;

internal static class OperatorDialogStyle
{
    internal static readonly Color Canvas = Color.FromArgb(229, 236, 228);

    internal static void Apply(Form dialog, Button primary, params Button[] secondary)
    {
        dialog.BackColor = Color.FromArgb(245, 248, 243);
        dialog.ForeColor = OperatorForm.Ink;
        Style(primary, true);
        foreach (var button in secondary) Style(button, false);
    }

    private static void Style(Button button, bool primary)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.ForeColor = OperatorForm.Ink;
        button.BackColor = primary ? GuestStyle.Lime : Color.White;
        button.FlatAppearance.BorderColor = primary ? OperatorForm.Accent : Color.FromArgb(199, 212, 202);
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(224, 255, 165) : Canvas;
        button.MinimumSize = new Size(93, 32);
    }
}
