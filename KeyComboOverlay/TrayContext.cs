using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Microsoft.Win32;

namespace KeyComboOverlay;

/// <summary>Owns the tray icon, the keyboard hook and the overlay.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "KeyComboOverlay";

    private AppSettings _settings;
    private readonly OverlayWindow _overlay;
    private readonly ComboDetector _detector = new();
    private readonly KeyboardHookThread _hook;
    private readonly NotifyIcon _tray;
    private readonly Icon _icon;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _startupItem;
    private SettingsForm? _settingsForm;

    /// <summary>False if the keyboard hook could not be installed.</summary>
    public bool Started { get; }

    public TrayContext()
    {
        _settings = AppSettings.Load(out var loadError);
        _overlay = new OverlayWindow(_settings);

        _detector.Configure(_settings);
        _detector.ComboDetected = keys =>
        {
            // Called on the hook thread: hand off to the UI thread and return immediately.
            Log.Write("combo " + string.Join("+", keys));
            try { _overlay.BeginInvoke((MethodInvoker)(() => _overlay.Enqueue(keys))); }
            catch (InvalidOperationException) { /* shutting down */ }
        };

        _hook = new KeyboardHookThread(_detector.Process);

        _pauseItem = new ToolStripMenuItem("Pause", null, (_, _) => TogglePause());
        _startupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) => ToggleStartup()) { Checked = IsStartupEnabled() };

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Settings…", null, (_, _) => ShowSettings()) { Font = new Font(menu.Font, FontStyle.Bold) });
        menu.Items.Add("Show test combination", null, (_, _) => ShowSample());
        menu.Items.Add("Open settings file", null, (_, _) => OpenInEditor(AppSettings.FilePath));
        menu.Items.Add("Reload settings file", null, (_, _) => ReloadFromFile());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_pauseItem);
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        _icon = CreateTrayIcon();
        _tray = new NotifyIcon
        {
            Icon = _icon,
            Text = "Key Combo Overlay",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => ShowSettings();

        try
        {
            _hook.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Key Combo Overlay", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _tray.Visible = false;
            return;
        }
        Started = true;
        Log.Write($"started settings={AppSettings.FilePath}");

        if (loadError != null)
            MessageBox.Show(loadError, "Key Combo Overlay", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        else if (AppSettings.SettingsPathOverride == null) // no welcome balloon for test instances
            _tray.ShowBalloonTip(2500, "Key Combo Overlay", "Running. Right-click the tray icon for settings.", ToolTipIcon.Info);
    }

    private void Apply(AppSettings s)
    {
        _settings = s;
        _detector.Configure(s);
        _overlay.ApplySettings(s);
    }

    private void ShowSample()
    {
        _overlay.ClearQueue();
        _overlay.Enqueue(["Ctrl", "Shift", "S"]);
    }

    private void ShowSettings()
    {
        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.Activate();
            return;
        }
        _settingsForm = new SettingsForm(_settings, Apply, ShowSample);
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.Show();
        _settingsForm.Activate();
    }

    private void ReloadFromFile()
    {
        var s = AppSettings.Load(out var err);
        if (err != null)
        {
            MessageBox.Show(err.Replace("Default settings are being used.", "The current settings were kept."),
                "Key Combo Overlay", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Apply(s);
        ShowSample();
    }

    private void TogglePause()
    {
        _pauseItem.Checked = !_pauseItem.Checked;
        _detector.Paused = _pauseItem.Checked;
        if (_pauseItem.Checked) _overlay.ClearQueue();
        _tray.Text = _pauseItem.Checked ? "Key Combo Overlay (paused)" : "Key Combo Overlay";
    }

    private static bool IsStartupEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(RunValue) is string;
    }

    private void ToggleStartup()
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (_startupItem.Checked) k.DeleteValue(RunValue, false);
            else k.SetValue(RunValue, $"\"{Environment.ProcessPath}\"");
            _startupItem.Checked = IsStartupEnabled();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not change the startup setting:\n{ex.Message}", "Key Combo Overlay");
        }
    }

    internal static void OpenInEditor(string path)
    {
        try { Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Key Combo Overlay"); }
    }

    private static Icon CreateTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            using var side = new SolidBrush(Color.FromArgb(255, 110, 110, 110));
            using var face = new SolidBrush(Color.FromArgb(255, 50, 50, 50));
            using var pen = new Pen(Color.FromArgb(255, 140, 140, 140), 1.5f);
            g.FillRectangle(side, 2, 5, 28, 25);
            g.FillRectangle(face, 2, 2, 28, 25);
            g.DrawRectangle(pen, 2, 2, 28, 25);
            using var font = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Ctrl", font, Brushes.White, new RectangleF(0, 2, 32, 25), fmt);
        }
        IntPtr h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        Native.DestroyIcon(h);
        return icon;
    }

    protected override void ExitThreadCore()
    {
        _hook.Dispose();
        _tray.Visible = false;
        _settingsForm?.Close();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.Dispose();
            _icon.Dispose();
            _overlay.Dispose();
        }
        base.Dispose(disposing);
    }
}
