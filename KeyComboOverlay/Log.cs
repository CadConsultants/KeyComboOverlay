namespace KeyComboOverlay;

/// <summary>Opt-in diagnostics: set environment variable KEYCOMBO_DEBUG=1 to log to %TEMP%\KeyComboOverlay.log.</summary>
internal static class Log
{
    public static readonly bool Enabled = Environment.GetEnvironmentVariable("KEYCOMBO_DEBUG") == "1";
    private static readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "KeyComboOverlay.log");
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        if (!Enabled) return;
        lock (Gate)
        {
            try { File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss.fff} [{Environment.CurrentManagedThreadId}] {message}{Environment.NewLine}"); }
            catch { /* diagnostics must never break the app */ }
        }
    }
}
