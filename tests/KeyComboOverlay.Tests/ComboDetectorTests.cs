namespace KeyComboOverlay.Tests;

/// <summary>Which key presses produce an overlay, and what text they produce.</summary>
public class ComboDetectorTests
{
    // Virtual-key codes as delivered by the low-level hook (left/right variants for modifiers).
    private const uint LCtrl = 0xA2, RCtrl = 0xA3, LAlt = 0xA4, RAlt = 0xA5, LShift = 0xA0, RShift = 0xA1, LWin = 0x5B, RWin = 0x5C;
    private const uint Esc = 0x1B, Tab = 0x09, Left = 0x25, A = 0x41, C = 0x43, E = 0x45, S = 0x53, Z = 0x5A;
    private const uint F1 = 0x70, F5 = 0x74, F12 = 0x7B, F13 = 0x7C, F24 = 0x87, PrintScreen = 0x2C, Mask = 0xE8;

    private sealed class Harness
    {
        private readonly HashSet<uint> _physical = new();
        public ComboDetector Detector { get; }
        public List<string> Shown { get; } = new();

        public Harness(AppSettings? settings = null)
        {
            Detector = new ComboDetector(vk => _physical.Contains(vk));
            Detector.Configure(settings ?? new AppSettings());
            Detector.ComboDetected = keys => Shown.Add(string.Join("+", keys));
        }

        public void Down(uint vk, uint flags = 0) { _physical.Add(vk); Detector.Process(vk, 0, flags, isDown: true); }
        public void Up(uint vk, uint flags = 0) { _physical.Remove(vk); Detector.Process(vk, 0, flags | 0x80, isDown: false); }

        /// <summary>Press the keys in order, then release them in reverse order.</summary>
        public void Chord(params uint[] keys)
        {
            foreach (var k in keys) Down(k);
            foreach (var k in keys.Reverse()) Up(k);
        }

        /// <summary>The key is released but Windows never delivers the key-up (Win+L, UAC...).</summary>
        public void LoseKeyUp(uint vk) => _physical.Remove(vk);
    }

    // ---- Ctrl / Alt combinations ----------------------------------------------------

    [Theory]
    [InlineData(new uint[] { LCtrl, C }, "Ctrl+C")]
    [InlineData(new uint[] { RCtrl, Z }, "Ctrl+Z")]
    [InlineData(new uint[] { LAlt, Tab }, "Alt+Tab")]
    [InlineData(new uint[] { RAlt, F5 }, "Alt+F5")]
    [InlineData(new uint[] { LCtrl, Esc }, "Ctrl+Esc")]
    [InlineData(new uint[] { LCtrl, LAlt, Left }, "Ctrl+Alt+←")]
    [InlineData(new uint[] { LCtrl, LShift, S }, "Ctrl+Shift+S")]
    [InlineData(new uint[] { LCtrl, LWin, Left }, "Ctrl+Win+←")]
    public void Key_with_Ctrl_or_Alt_held_is_shown(uint[] keys, string expected)
    {
        var h = new Harness();
        h.Chord(keys);
        Assert.Equal([expected], h.Shown);
    }

    [Fact]
    public void Modifiers_are_listed_in_a_fixed_order_whatever_order_they_were_pressed()
    {
        var h = new Harness();
        h.Chord(LShift, LAlt, RCtrl, S);
        Assert.Equal(["Ctrl+Alt+Shift+S"], h.Shown);
    }

    [Fact]
    public void Each_press_of_the_key_while_modifiers_stay_held_is_shown()
    {
        var h = new Harness();
        h.Down(LAlt);
        h.Down(Tab); h.Up(Tab);
        h.Down(Tab); h.Up(Tab);
        h.Up(LAlt);
        Assert.Equal(["Alt+Tab", "Alt+Tab"], h.Shown);
    }

    [Fact]
    public void Auto_repeat_while_a_key_is_held_is_ignored()
    {
        var h = new Harness();
        h.Down(LCtrl);
        h.Down(C); h.Down(C); h.Down(C); // repeat
        h.Up(C);
        h.Up(LCtrl);
        Assert.Equal(["Ctrl+C"], h.Shown);
    }

    // ---- Shift + Win ----------------------------------------------------------------

    [Theory]
    [InlineData(new uint[] { LShift, LWin, S }, "Shift+Win+S")]
    [InlineData(new uint[] { LWin, LShift, S }, "Shift+Win+S")]
    [InlineData(new uint[] { RShift, RWin, Left }, "Shift+Win+←")]
    [InlineData(new uint[] { LShift, LWin, F24 }, "Shift+Win+F24")]
    public void Key_with_Shift_and_Win_held_is_shown(uint[] keys, string expected)
    {
        var h = new Harness();
        h.Chord(keys);
        Assert.Equal([expected], h.Shown);
    }

    [Fact]
    public void Shift_and_Win_pressed_alone_are_shown_on_release()
    {
        var h = new Harness();
        h.Down(LShift);
        h.Down(LWin);
        Assert.Empty(h.Shown);
        h.Up(LWin);
        h.Up(LShift);
        Assert.Equal(["Shift+Win"], h.Shown);
    }

    // ---- Modifier-only chords --------------------------------------------------------

    [Theory]
    [InlineData(new uint[] { LCtrl, LShift }, "Ctrl+Shift")]
    [InlineData(new uint[] { LCtrl, LAlt }, "Ctrl+Alt")]
    [InlineData(new uint[] { LAlt, LShift }, "Alt+Shift")]
    [InlineData(new uint[] { LCtrl, LWin }, "Ctrl+Win")]
    [InlineData(new uint[] { LCtrl, LAlt, LShift }, "Ctrl+Alt+Shift")]
    public void Modifier_only_chord_with_Ctrl_or_Alt_is_shown_once_on_release(uint[] keys, string expected)
    {
        var h = new Harness();
        foreach (var k in keys) h.Down(k);
        Assert.Empty(h.Shown);
        foreach (var k in keys.Reverse()) h.Up(k);
        Assert.Equal([expected], h.Shown);
    }

    [Fact]
    public void Modifier_chord_is_not_shown_again_after_a_combination_used_it()
    {
        var h = new Harness();
        h.Chord(LCtrl, LShift, S);
        Assert.Equal(["Ctrl+Shift+S"], h.Shown);
    }

    [Fact]
    public void Releasing_modifiers_one_by_one_shows_the_chord_only_when_all_are_released()
    {
        var h = new Harness();
        h.Down(LCtrl); h.Down(LAlt);
        h.Up(LAlt);
        Assert.Empty(h.Shown);
        h.Up(LCtrl);
        Assert.Equal(["Ctrl+Alt"], h.Shown);
    }

    [Theory]
    [InlineData(LCtrl)]
    [InlineData(LAlt)]
    [InlineData(LShift)]
    [InlineData(RShift)]
    public void A_single_modifier_tapped_alone_is_not_shown(uint key)
    {
        var h = new Harness();
        h.Chord(key);
        Assert.Empty(h.Shown);
    }

    // ---- Things that must NOT be shown -----------------------------------------------

    [Theory]
    [InlineData(new uint[] { A })]
    [InlineData(new uint[] { LShift, A })]
    [InlineData(new uint[] { RShift, Tab })]
    [InlineData(new uint[] { LShift, F24 })]
    [InlineData(new uint[] { F13 })]
    [InlineData(new uint[] { Tab })]
    [InlineData(new uint[] { LWin, E })] // Win + key without Shift: off by default
    public void Ordinary_typing_is_not_shown(uint[] keys)
    {
        var h = new Harness();
        h.Chord(keys);
        Assert.Empty(h.Shown);
    }

    // ---- Single keys -----------------------------------------------------------------

    [Theory]
    [InlineData(Esc, "Esc")]
    [InlineData(F1, "F1")]
    [InlineData(F5, "F5")]
    [InlineData(F12, "F12")]
    public void Default_single_keys_are_shown_alone(uint key, string expected)
    {
        var h = new Harness();
        h.Chord(key);
        Assert.Equal([expected], h.Shown);
    }

    [Fact]
    public void Single_key_includes_Shift_when_held()
    {
        var h = new Harness();
        h.Chord(LShift, F5);
        Assert.Equal(["Shift+F5"], h.Shown);
    }

    [Theory]
    [InlineData(LWin)]
    [InlineData(RWin)]
    public void Win_tapped_alone_is_shown_on_release(uint win)
    {
        var h = new Harness();
        h.Down(win);
        Assert.Empty(h.Shown);
        h.Up(win);
        Assert.Equal(["Win"], h.Shown);
    }

    [Fact]
    public void Win_is_not_shown_when_removed_from_single_keys()
    {
        var h = new Harness(new AppSettings { SingleKeys = "Escape, F1-F12" });
        h.Chord(LWin);
        Assert.Empty(h.Shown);
    }

    [Fact]
    public void Custom_single_key_list_replaces_the_default()
    {
        var h = new Harness(new AppSettings { SingleKeys = "Tab, PrintScreen, F13-F24" });
        h.Chord(Tab);
        h.Chord(PrintScreen);
        h.Chord(F24);
        h.Chord(Esc);
        h.Chord(F1);
        Assert.Equal(["Tab", "PrtSc", "F24"], h.Shown);
    }

    [Fact]
    public void Masking_keys_Windows_injects_do_not_count_as_another_key()
    {
        var h = new Harness();
        h.Down(LWin);
        h.Down(Mask); h.Up(Mask);
        h.Up(LWin);
        Assert.Equal(["Win"], h.Shown);
    }

    // ---- Options ---------------------------------------------------------------------

    [Fact]
    public void Win_plus_key_is_shown_when_ShowWinCombos_is_on()
    {
        var h = new Harness(new AppSettings { ShowWinCombos = true });
        h.Chord(LWin, E);
        Assert.Equal(["Win+E"], h.Shown);
    }

    [Fact]
    public void Injected_keys_are_ignored_only_when_configured()
    {
        const uint injected = 0x10;
        var shows = new Harness();
        shows.Down(LCtrl, injected); shows.Down(C, injected); shows.Up(C, injected); shows.Up(LCtrl, injected);
        Assert.Equal(["Ctrl+C"], shows.Shown);

        var ignores = new Harness(new AppSettings { IgnoreInjectedKeys = true });
        ignores.Down(LCtrl, injected); ignores.Down(C, injected); ignores.Up(C, injected); ignores.Up(LCtrl, injected);
        Assert.Empty(ignores.Shown);
    }

    [Fact]
    public void Nothing_is_shown_while_paused()
    {
        var h = new Harness();
        h.Detector.Paused = true;
        h.Chord(LCtrl, C);
        h.Chord(Esc);
        h.Chord(LCtrl, LShift);
        Assert.Empty(h.Shown);

        h.Detector.Paused = false;
        h.Chord(LCtrl, C);
        Assert.Equal(["Ctrl+C"], h.Shown);
    }

    [Fact]
    public void Reconfiguring_takes_effect_immediately()
    {
        var h = new Harness();
        h.Chord(LWin, E);
        h.Detector.Configure(new AppSettings { ShowWinCombos = true });
        h.Chord(LWin, E);
        Assert.Equal(["Win+E"], h.Shown);
    }

    // ---- Recovery from lost key-ups --------------------------------------------------

    [Fact]
    public void A_modifier_whose_key_up_was_lost_does_not_stick()
    {
        var h = new Harness();
        h.Down(LCtrl);
        h.LoseKeyUp(LCtrl); // e.g. Ctrl+Alt+Del or a UAC prompt swallowed the release

        h.Chord(A);   // plain typing afterwards must not show "Ctrl+A"
        Assert.Empty(h.Shown);

        h.Chord(LAlt, Tab);
        Assert.Equal(["Alt+Tab"], h.Shown);
    }

    [Fact]
    public void Win_lost_after_lock_screen_does_not_turn_later_keys_into_Shift_Win_combos()
    {
        var h = new Harness();
        h.Down(LWin);
        h.LoseKeyUp(LWin); // Win+L locks the PC; the key-up never arrives

        h.Chord(LShift, S);
        Assert.Empty(h.Shown);
    }
}
