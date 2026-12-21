using System.Diagnostics;

namespace KeyComboOverlay;

/// <summary>
/// A top-most, click-through, never-activated layered window that shows one key combination at a
/// time. Combinations that arrive while one is showing wait in a queue and are shown in order.
/// </summary>
internal sealed class OverlayWindow : Form
{
    private enum Phase { Idle, FadeIn, Hold, FadeOut }

    private readonly DisplayQueue _queue = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();
    private AppSettings _settings;
    private Phase _phase = Phase.Idle;
    private float _alpha;

    private IntPtr _hBitmap;
    private Size _bmpSize;
    private Point _location;

    public OverlayWindow(AppSettings settings)
    {
        _settings = settings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "Key Combo Overlay";
        _timer.Tick += (_, _) => Tick();
        CreateHandle();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW
                          | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_NCHITTEST) { m.Result = Native.HTTRANSPARENT; return; }
        if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = Native.MA_NOACTIVATE; return; }
        base.WndProc(ref m);
    }

    public void ApplySettings(AppSettings s)
    {
        _settings = s;
        _queue.Trim(s.MaxQueueLength);
        if (_queue.Current != null) { RenderCurrent(); Push(); }
    }

    /// <summary>Add a combination to the display queue. Must be called on the UI thread.</summary>
    public void Enqueue(string[] keys)
    {
        switch (_queue.Enqueue(keys, _settings.CollapseRepeats, _settings.MaxQueueLength))
        {
            case DisplayQueue.EnqueueResult.CollapsedIntoCurrent:
                // Same combination again while it is on screen: bump the counter and restart its time.
                Log.Write("collapse " + _queue.Current);
                RenderCurrent();
                _phase = Phase.Hold;
                _alpha = 1;
                _clock.Restart();
                Push();
                break;

            case DisplayQueue.EnqueueResult.Queued:
                if (_phase == Phase.Idle) ShowNext(fromVisible: false);
                else if (_phase == Phase.FadeOut) ShowNext(fromVisible: true); // don't make the new one wait for a fade
                break;
        }
    }

    public void ClearQueue()
    {
        _queue.Clear();
        HideNow();
    }

    private void ShowNext(bool fromVisible)
    {
        if (_queue.TakeNext() is not { } item) { HideNow(); return; }
        Log.Write("show " + item);
        RenderCurrent();

        if (!fromVisible && _settings.FadeInMs > 0) { _phase = Phase.FadeIn; _alpha = 0; }
        else { _phase = Phase.Hold; _alpha = 1; }
        _clock.Restart();

        Push();
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        _timer.Start();
    }

    private void Tick()
    {
        double t = _clock.Elapsed.TotalMilliseconds;
        switch (_phase)
        {
            case Phase.FadeIn:
                _alpha = (float)Math.Min(1, t / Math.Max(1, _settings.FadeInMs));
                if (_alpha >= 1) { _phase = Phase.Hold; _clock.Restart(); }
                Push();
                break;

            case Phase.Hold:
                if (t < _settings.DisplayDurationMs) break;
                if (_queue.PendingCount > 0) ShowNext(fromVisible: true);
                else if (_settings.FadeOutMs > 0) { _phase = Phase.FadeOut; _clock.Restart(); }
                else HideNow();
                break;

            case Phase.FadeOut:
                _alpha = (float)Math.Max(0, 1 - t / Math.Max(1, _settings.FadeOutMs));
                if (_alpha <= 0)
                {
                    if (_queue.PendingCount > 0) ShowNext(fromVisible: false);
                    else HideNow();
                }
                else Push();
                break;

            default:
                _timer.Stop();
                break;
        }
    }

    private void HideNow()
    {
        _timer.Stop();
        if (_phase != Phase.Idle) Log.Write("hide");
        _phase = Phase.Idle;
        _queue.ClearCurrent();
        Native.ShowWindow(Handle, Native.SW_HIDE);
    }

    private void RenderCurrent()
    {
        if (_queue.Current is not { } current) return;
        var screen = PickScreen();
        float scale = Native.GetScaleForScreen(screen);

        using var bmp = ComboRenderer.Render(current.Keys, current.Count, _settings, scale);
        FreeBitmap();
        _hBitmap = bmp.GetHbitmap(Color.FromArgb(0)); // premultiplied DIB for UpdateLayeredWindow
        _bmpSize = bmp.Size;
        _location = ComputeLocation(_settings, screen.WorkingArea, _bmpSize, scale);
    }

    private Screen PickScreen()
    {
        var m = (_settings.Monitor ?? "Primary").Trim();
        if (m.Equals("Cursor", StringComparison.OrdinalIgnoreCase)) return Screen.FromPoint(Cursor.Position);
        if (m.Equals("ActiveWindow", StringComparison.OrdinalIgnoreCase))
        {
            var fg = Native.GetForegroundWindow();
            return fg != IntPtr.Zero ? Screen.FromHandle(fg) : Screen.PrimaryScreen!;
        }
        if (int.TryParse(m, out int n) && n >= 1 && n <= Screen.AllScreens.Length) return Screen.AllScreens[n - 1];
        return Screen.PrimaryScreen ?? Screen.AllScreens[0];
    }

    /// <summary>Top-left corner of the overlay inside <paramref name="area"/> (a monitor's working area).</summary>
    internal static Point ComputeLocation(AppSettings settings, Rectangle area, Size size, float scale)
    {
        int margin = (int)(settings.Margin * scale);
        int left = area.Left + margin, right = area.Right - margin - size.Width;
        int top = area.Top + margin, bottom = area.Bottom - margin - size.Height;
        int cx = area.Left + (area.Width - size.Width) / 2, cy = area.Top + (area.Height - size.Height) / 2;

        var (x, y) = settings.Anchor switch
        {
            ScreenAnchor.TopLeft => (left, top),
            ScreenAnchor.TopCenter => (cx, top),
            ScreenAnchor.TopRight => (right, top),
            ScreenAnchor.MiddleLeft => (left, cy),
            ScreenAnchor.Center => (cx, cy),
            ScreenAnchor.MiddleRight => (right, cy),
            ScreenAnchor.BottomLeft => (left, bottom),
            ScreenAnchor.BottomRight => (right, bottom),
            _ => (cx, bottom),
        };
        return new Point(x + (int)(settings.OffsetX * scale), y + (int)(settings.OffsetY * scale));
    }

    /// <summary>Copies the current bitmap to the layered window with the current alpha.</summary>
    private void Push()
    {
        if (_hBitmap == IntPtr.Zero) return;
        IntPtr screenDc = Native.GetDC(IntPtr.Zero);
        IntPtr memDc = Native.CreateCompatibleDC(screenDc);
        IntPtr old = Native.SelectObject(memDc, _hBitmap);
        try
        {
            var dst = new Native.POINT { X = _location.X, Y = _location.Y };
            var size = new Native.SIZE { cx = _bmpSize.Width, cy = _bmpSize.Height };
            var src = new Native.POINT();
            var blend = new Native.BLENDFUNCTION
            {
                BlendOp = Native.AC_SRC_OVER,
                SourceConstantAlpha = (byte)Math.Clamp(Math.Round(_alpha * _settings.Opacity * 255), 0, 255),
                AlphaFormat = Native.AC_SRC_ALPHA,
            };
            bool ok = Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
            if (Log.Enabled)
                Log.Write($"ULW ok={ok} err={System.Runtime.InteropServices.Marshal.GetLastPInvokeError()} at={_location} size={_bmpSize} alpha={blend.SourceConstantAlpha} phase={_phase}");
        }
        finally
        {
            Native.SelectObject(memDc, old);
            Native.DeleteDC(memDc);
            Native.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private void FreeBitmap()
    {
        if (_hBitmap != IntPtr.Zero) { Native.DeleteObject(_hBitmap); _hBitmap = IntPtr.Zero; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        FreeBitmap();
        base.Dispose(disposing);
    }
}
