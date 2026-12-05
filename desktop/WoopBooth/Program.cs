namespace WoopBooth;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        try
        {
            Application.Run(new OperatorForm(new EventStore()));
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "WoopBooth", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
