using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

// Smoke tests drive the real keyboard input queue: never run them in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace KeyComboOverlay.SmokeTests;

/// <summary>
/// Starts KeyComboOverlay.exe with its own settings file and debug log in a temp folder, so the
/// user's settings and any copy they already have running are not affected.
/// </summary>
internal sealed class OverlayProcess : IDisposable
{
    private readonly string _dir;
    private readonly Process _process;

    public string LogPath { get; }
    public string SettingsPath { get; }
    public int ProcessId => _process.Id;
    public bool HasExited => _process.HasExited;

    private OverlayProcess(string dir, Process process, string log, string settings)
    {
        _dir = dir;
        _process = process;
        LogPath = log;
        SettingsPath = settings;
    }

    /// <summary>Starts the app; <paramref name="settingsJson"/> null means "no settings file yet".</summary>
    public static OverlayProcess Start(string? settingsJson = null)
    {
        Win32.EnsureDpiAware();

        // KEYCOMBO_EXE tests a specific build (e.g. artifacts\publish\win-x86\KeyComboOverlay.exe);
        // by default the exe built alongside these tests is used.
        var exe = Environment.GetEnvironmentVariable("KEYCOMBO_EXE") is { Length: > 0 } custom
            ? Path.GetFullPath(custom)
            : Path.Combine(AppContext.BaseDirectory, "KeyComboOverlay.exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("Build the solution first: KeyComboOverlay.exe not found.", exe);

        var dir = Directory.CreateTempSubdirectory("kco-smoke-").FullName;
        var log = Path.Combine(dir, "overlay.log");
        var settings = Path.Combine(dir, "settings.json");
        if (settingsJson != null) File.WriteAllText(settings, settingsJson);

        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = dir };
        psi.Environment["KEYCOMBO_DEBUG"] = "1";
        psi.Environment["KEYCOMBO_LOG"] = log;
        psi.Environment["KEYCOMBO_SETTINGS"] = settings;

        var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start KeyComboOverlay.exe");
        var overlay = new OverlayProcess(dir, p, log, settings);
        overlay.WaitForLog(l => l.Contains(" started "), TimeSpan.FromSeconds(15), "the app to start and install its keyboard hook");
        return overlay;
    }

    /// <summary>Settings JSON tuned for fast, deterministic tests (no fades, short display time).</summary>
    public static string FastSettings(Action<Dictionary<string, object>>? tweak = null)
    {
        var d = new Dictionary<string, object>
        {
            ["DisplayDurationMs"] = 400,
            ["FadeInMs"] = 0,
            ["FadeOutMs"] = 0,
            ["Monitor"] = "Primary",
        };
        tweak?.Invoke(d);
        return System.Text.Json.JsonSerializer.Serialize(d);
    }

    public string[] LogLines()
    {
        if (!File.Exists(LogPath)) return [];
        using var fs = new FileStream(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(fs, Encoding.UTF8);
        return r.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>Log lines after the timestamp/thread prefix, e.g. "show Ctrl+Alt".</summary>
    public string[] Events(string prefix) =>
        LogLines().Select(StripPrefix).Where(e => e.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

    public static string StripPrefix(string line)
    {
        int i = line.IndexOf("] ", StringComparison.Ordinal);
        return i >= 0 ? line[(i + 2)..] : line;
    }

    public static TimeSpan TimeOf(string line) => TimeSpan.Parse(line[..12]);

    public string WaitForLog(Func<string, bool> match, TimeSpan timeout, string what)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (_process.HasExited) throw new Xunit.Sdk.XunitException($"KeyComboOverlay exited (code {_process.ExitCode}) while waiting for {what}.");
            var hit = LogLines().FirstOrDefault(match);
            if (hit != null) return hit;
            Thread.Sleep(25);
        }
        throw new Xunit.Sdk.XunitException($"Timed out waiting for {what}. Log:\n{string.Join("\n", LogLines().TakeLast(30))}");
    }

    /// <summary>The overlay window: a top-level window of the app titled "Key Combo Overlay".</summary>
    public IntPtr OverlayWindow() => Win32.FindWindow(ProcessId, "Key Combo Overlay")
        ?? throw new Xunit.Sdk.XunitException("Overlay window not found.");

    public bool WaitForVisible(bool visible, TimeSpan timeout)
    {
        var hwnd = OverlayWindow();
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (Win32.IsWindowVisible(hwnd) == visible) return true;
            Thread.Sleep(15);
        }
        return Win32.IsWindowVisible(hwnd) == visible;
    }

    public void Dispose()
    {
        try { if (!_process.HasExited) { _process.Kill(); _process.WaitForExit(5000); } } catch { }
        _process.Dispose();
        Keyboard.ReleaseAll();
        try { Directory.Delete(_dir, true); } catch { }
    }
}

/// <summary>Sends key presses through the real input system (SendInput), as a user would.</summary>
internal static class Keyboard
{
    public const byte LCtrl = 0xA2, LAlt = 0xA4, LShift = 0xA0, LWin = 0x5B, F24 = 0x87, Mask = 0xE8;
    private static readonly HashSet<byte> Held = new();

    public static void Down(byte vk) { Send(vk, up: false); Held.Add(vk); Thread.Sleep(25); }
    public static void Up(byte vk) { Send(vk, up: true); Held.Remove(vk); Thread.Sleep(25); }

    /// <summary>Press keys in order and release in reverse.</summary>
    public static void Chord(params byte[] keys)
    {
        foreach (var k in keys) Down(k);
        // Releasing Win with nothing else pressed opens Start: an unassigned "mask" key prevents it.
        if (keys.Contains(LWin) && keys.All(k => k is LShift or LWin or LCtrl or LAlt)) { Down(Mask); Up(Mask); }
        foreach (var k in keys.Reverse()) Up(k);
    }

    public static void ReleaseAll()
    {
        foreach (var k in Held.ToArray()) Up(k);
    }

    private static void Send(byte vk, bool up)
    {
        var input = new Win32.INPUT
        {
            type = 1, // INPUT_KEYBOARD
            u = new Win32.InputUnion { ki = new Win32.KEYBDINPUT { wVk = vk, dwFlags = up ? 2u : 0u } },
        };
        if (Win32.SendInput(1, [input], Marshal.SizeOf<Win32.INPUT>()) != 1)
            throw new InvalidOperationException($"SendInput failed: {Marshal.GetLastWin32Error()}");
    }
}

internal static class Win32
{
    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    /// <summary>
    /// INPUT is { DWORD type; union { MOUSEINPUT; KEYBDINPUT; HARDWAREINPUT; } }. Letting .NET lay out the
    /// union after <c>type</c> gives the right offset and size for both 32-bit (4 / 28 bytes) and
    /// 64-bit (8 / 40 bytes) processes; SendInput rejects any other size.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi; // largest member: decides the union's size
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hwnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int rop);

    public delegate bool EnumProc(IntPtr hwnd, IntPtr l);

    public const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8;

    private static bool _dpiAware;

    /// <summary>Use physical pixels, like the app does, so window and screen coordinates agree.</summary>
    public static void EnsureDpiAware()
    {
        if (_dpiAware) return;
        SetProcessDpiAwarenessContext(new IntPtr(-4)); // PER_MONITOR_AWARE_V2
        _dpiAware = true;
    }

    public static IntPtr? FindWindow(int pid, string title)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var p);
            if (p != pid) return true;
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, sb.Capacity);
            if (sb.ToString() != title) return true;
            found = h;
            return false;
        }, IntPtr.Zero);
        return found == IntPtr.Zero ? null : found;
    }

    public static Rectangle Rect(IntPtr hwnd)
    {
        GetWindowRect(hwnd, out var r);
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    /// <summary>Screen capture that includes layered (per-pixel alpha) windows.</summary>
    public static Bitmap Capture(Rectangle area)
    {
        var bmp = new Bitmap(area.Width, area.Height);
        using var g = Graphics.FromImage(bmp);
        IntPtr dst = g.GetHdc(), src = GetDC(IntPtr.Zero);
        try { BitBlt(dst, 0, 0, area.Width, area.Height, src, area.X, area.Y, 0x00CC0020 | 0x40000000); }
        finally { ReleaseDC(IntPtr.Zero, src); g.ReleaseHdc(dst); }
        return bmp;
    }
}
