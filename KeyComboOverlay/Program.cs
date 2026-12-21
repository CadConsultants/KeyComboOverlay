namespace KeyComboOverlay;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\KeyComboOverlay.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            MessageBox.Show("Key Combo Overlay is already running — look for its icon in the notification area.",
                "Key Combo Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        using var context = new TrayContext();
        if (context.Started) Application.Run(context);
    }
}
