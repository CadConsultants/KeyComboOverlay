namespace KeyComboOverlay;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // One instance per settings file: the normal copy and a smoke-test copy (KEYCOMBO_SETTINGS) can coexist.
        var mutexName = @"Local\KeyComboOverlay.SingleInstance";
        if (AppSettings.SettingsPathOverride is { } custom)
            mutexName += "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(custom.ToUpperInvariant())))[..16];
        using var mutex = new Mutex(true, mutexName, out bool isFirst);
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
