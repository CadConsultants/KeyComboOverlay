using static KeyComboOverlay.SmokeTests.Keyboard;

namespace KeyComboOverlay.SmokeTests;

/// <summary>
/// End-to-end checks against the real exe: real key presses in, real window out.
///
/// Only harmless keys are sent: modifier chords (Ctrl+Alt, Shift+Win…) and F24, which no Windows
/// shortcut uses. Don't type while they run: your keys would mix with the test's.
/// </summary>
public class OverlaySmokeTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    [SmokeFact]
    public void Starts_creates_default_settings_and_stays_hidden_until_a_shortcut()
    {
        using var app = OverlayProcess.Start(settingsJson: null);

        Assert.True(File.Exists(app.SettingsPath), "settings file should be created on first run");
        Assert.Contains("\"Anchor\": \"BottomCenter\"", File.ReadAllText(app.SettingsPath));
        Assert.False(app.HasExited);
        Assert.False(Win32.IsWindowVisible(app.OverlayWindow()));
    }

    [SmokeFact]
    public void Ctrl_Alt_chord_shows_the_overlay_then_it_hides_after_the_display_time()
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings());

        Chord(LCtrl, LAlt);

        app.WaitForLog(l => l.EndsWith("show Ctrl+Alt"), Wait, "Ctrl+Alt to be shown");
        Assert.True(app.WaitForVisible(true, Wait), "overlay window should become visible");
        Assert.True(app.WaitForVisible(false, Wait), "overlay window should hide after DisplayDurationMs");
        app.WaitForLog(l => l.EndsWith(" hide"), Wait, "the overlay to hide");
    }

    [SmokeFact]
    public void Shift_Win_combinations_are_shown()
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings());

        Chord(LShift, LWin, F24);
        app.WaitForLog(l => l.EndsWith("show Shift+Win+F24"), Wait, "Shift+Win+F24 to be shown");

        Chord(LShift, LWin);
        app.WaitForLog(l => l.EndsWith("combo Shift+Win"), Wait, "Shift+Win to be detected");
    }

    [SmokeFact]
    public void Keys_without_Ctrl_Alt_or_Shift_Win_are_not_shown()
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings());

        Chord(F24);          // not in the single-key list
        Chord(LShift, F24);  // Shift alone doesn't count
        Chord(LWin, F24);    // Win + key is off by default
        Chord(LCtrl, LAlt);  // marker: once this shows, everything before it has been processed

        app.WaitForLog(l => l.EndsWith("combo Ctrl+Alt"), Wait, "the marker combination");
        Assert.Equal(["combo Ctrl+Alt"], app.Events("combo"));
    }

    [SmokeFact]
    public void Configured_single_key_is_shown_on_its_own()
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings(s => s["SingleKeys"] = "F24"));

        Chord(F24);
        app.WaitForLog(l => l.EndsWith("show F24"), Wait, "F24 to be shown");
    }

    [SmokeFact]
    public void Combinations_pressed_while_one_is_showing_are_queued_and_shown_in_order()
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings(s => s["DisplayDurationMs"] = 500));

        Chord(LCtrl, LAlt);
        Chord(LShift, LWin, F24);
        Chord(LCtrl, F24);

        app.WaitForLog(l => l.EndsWith("show Ctrl+F24"), TimeSpan.FromSeconds(10), "the third combination to be shown");
        var shows = app.LogLines().Where(l => OverlayProcess.StripPrefix(l).StartsWith("show ")).ToArray();
        Assert.Equal(["show Ctrl+Alt", "show Shift+Win+F24", "show Ctrl+F24"], shows.Select(OverlayProcess.StripPrefix));

        // Each one gets (roughly) the full display time before the next appears.
        var times = shows.Select(OverlayProcess.TimeOf).ToArray();
        for (int i = 1; i < times.Length; i++)
            Assert.InRange((times[i] - times[i - 1]).TotalMilliseconds, 450, 1500);
    }

    [SmokeFact]
    public void Repeating_the_same_combination_bumps_a_counter_instead_of_queueing()
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings(s => s["DisplayDurationMs"] = 1500));

        Chord(LCtrl, F24);
        Chord(LCtrl, F24);
        Chord(LCtrl, F24);

        app.WaitForLog(l => l.EndsWith("collapse Ctrl+F24 x3"), Wait, "the counter to reach 3");
        Assert.Single(app.Events("show "));
    }

    [SmokeFact]
    public void Key_presses_are_not_blocked_by_the_overlay()
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings());

        // Windows only updates the key state if the event got past every keyboard hook.
        Down(LCtrl);
        Down(F24);
        bool f24Down = (Win32.GetAsyncKeyState(F24) & 0x8000) != 0;
        bool ctrlDown = (Win32.GetAsyncKeyState(LCtrl) & 0x8000) != 0;
        Up(F24);
        Up(LCtrl);

        Assert.True(ctrlDown && f24Down, "keys should reach Windows while the overlay runs");
        app.WaitForLog(l => l.EndsWith("show Ctrl+F24"), Wait, "Ctrl+F24 to be shown");
    }

    [SmokeFact]
    public void Overlay_is_click_through_top_most_and_never_takes_focus()
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings(s => s["DisplayDurationMs"] = 1500));
        var focusedBefore = Win32.GetForegroundWindow();

        Chord(LCtrl, LAlt);
        Assert.True(app.WaitForVisible(true, Wait));

        var hwnd = app.OverlayWindow();
        int ex = Win32.GetWindowLong(hwnd, Win32.GWL_EXSTYLE);
        Assert.True((ex & Win32.WS_EX_TRANSPARENT) != 0, "click-through");
        Assert.True((ex & Win32.WS_EX_LAYERED) != 0, "layered (per-pixel alpha)");
        Assert.True((ex & Win32.WS_EX_NOACTIVATE) != 0, "never activated");
        Assert.True((ex & Win32.WS_EX_TOPMOST) != 0, "top-most");
        Assert.Equal(focusedBefore, Win32.GetForegroundWindow());
    }

    [SmokeTheory]
    [InlineData("TopLeft")]
    [InlineData("TopRight")]
    [InlineData("BottomLeft")]
    [InlineData("BottomRight")]
    public void Overlay_appears_at_the_configured_corner(string anchor)
    {
        using var app = OverlayProcess.Start(OverlayProcess.FastSettings(s =>
        {
            s["Anchor"] = anchor;
            s["Margin"] = 0;
            s["DisplayDurationMs"] = 1500;
        }));

        Chord(LCtrl, LAlt);
        Assert.True(app.WaitForVisible(true, Wait));

        var r = Win32.Rect(app.OverlayWindow());
        var wa = Screen.PrimaryScreen!.WorkingArea;
        if (anchor.StartsWith("Top")) Assert.Equal(wa.Top, r.Top); else Assert.Equal(wa.Bottom, r.Bottom);
        if (anchor.EndsWith("Left")) Assert.Equal(wa.Left, r.Left); else Assert.Equal(wa.Right, r.Right);
    }

    [SmokeFact]
    public void Opaque_and_semi_transparent_appearance()
    {
        // A pure green, square-cornered panel: its padding area shows exactly the panel color when opaque.
        // Returns the pixel with the overlay showing, and the same pixel after it hid (what's behind it).
        (Color overlay, Color behind) PanelPixel(double opacity)
        {
            using var app = OverlayProcess.Start(OverlayProcess.FastSettings(s =>
            {
                s["Anchor"] = "Center";
                s["Opacity"] = opacity;
                s["PanelColor"] = "#FF00FF00";
                s["CornerRadius"] = 0;
                s["PanelPadding"] = 20;
                s["DisplayDurationMs"] = 800;
            }));
            Chord(LCtrl, LAlt);
            Assert.True(app.WaitForVisible(true, Wait));
            Thread.Sleep(150); // let the compositor present the frame
            var r = Win32.Rect(app.OverlayWindow());
            var spot = new Rectangle(r.Left + 4, r.Top + 4, 1, 1);
            using var shown = Win32.Capture(spot);
            Assert.True(app.WaitForVisible(false, Wait));
            Thread.Sleep(150);
            using var hidden = Win32.Capture(spot);
            return (shown.GetPixel(0, 0), hidden.GetPixel(0, 0));
        }

        var (opaque, _) = PanelPixel(1.0);
        Assert.Equal((0, 255, 0), (opaque.R, opaque.G, opaque.B));

        // 50% opacity: half panel green, half whatever is behind the overlay.
        var (mixed, behind) = PanelPixel(0.5);
        Assert.InRange(mixed.R, behind.R / 2 - 12, behind.R / 2 + 12);
        Assert.InRange(mixed.G, (255 + behind.G) / 2 - 12, (255 + behind.G) / 2 + 12);
        Assert.InRange(mixed.B, behind.B / 2 - 12, behind.B / 2 + 12);
    }
}
