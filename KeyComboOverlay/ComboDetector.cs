namespace KeyComboOverlay;

/// <summary>
/// Decides which key presses are worth showing. Runs on the hook thread; it is cheap and never blocks.
///
/// Rules:
///  * A key pressed while Ctrl or Alt is held  -> shown with all held modifiers (Ctrl + Shift + S).
///  * A key pressed while Shift and Win are both held -> shown (Shift + Win + S, Shift + Win + ←).
///  * Modifier-only chords containing Ctrl or Alt (e.g. Ctrl + Shift), or exactly Shift + Win,
///    -> shown when released, provided no other key was pressed meanwhile.
///  * Single keys from the configured list (default Esc, Win, F1-F12) -> shown on their own
///    (with Shift/Win if held, e.g. Shift + F5). Win is shown when tapped and released alone.
///  * Optionally Win + key combinations (ShowWinCombos).
///  * Auto-repeat while a key is held is ignored.
/// </summary>
internal sealed class ComboDetector
{
    [Flags]
    private enum Mods { None = 0, Ctrl = 1, Alt = 2, Shift = 4, Win = 8 }

    private const Mods ShiftWin = Mods.Shift | Mods.Win;

    public sealed record Options(HashSet<uint> SingleKeys, bool ShowWinCombos, bool IgnoreInjected);

    private volatile Options _options = new(new HashSet<uint>(), false, false);
    private volatile bool _paused;

    private readonly Func<uint, bool> _isPhysicallyDown;
    private readonly HashSet<uint> _down = new();
    private Mods _held;
    private Mods _seenSinceIdle;
    private bool _otherKeyUsed;

    /// <summary>Raised on the hook thread with the key names to display.</summary>
    public Action<string[]>? ComboDetected;

    /// <param name="isPhysicallyDown">
    /// Asks Windows whether a key is really down, used to recover from lost key-up events.
    /// Tests pass their own; the default asks GetAsyncKeyState.
    /// </param>
    public ComboDetector(Func<uint, bool>? isPhysicallyDown = null) =>
        _isPhysicallyDown = isPhysicallyDown ?? (vk => (Native.GetAsyncKeyState((int)vk) & 0x8000) != 0);

    public bool Paused { get => _paused; set => _paused = value; }

    public void Configure(AppSettings s) =>
        _options = new Options(AppSettings.ParseKeyList(s.SingleKeys), s.ShowWinCombos, s.IgnoreInjectedKeys);

    public void Process(uint vk, uint scanCode, uint flags, bool isDown)
    {
        var opt = _options;
        if (opt.IgnoreInjected && (flags & Native.LLKHF_INJECTED) != 0) return;
        if (vk is 0x07 or 0xE8 or 0xFF) return; // masking / unassigned keys Windows injects around Win and Alt

        var mod = ModOf(vk);

        if (isDown)
        {
            if (!_down.Add(vk)) return; // auto-repeat
            PruneStaleKeys(vk);

            if (mod != Mods.None)
            {
                _held |= mod;
                _seenSinceIdle |= mod;
                return;
            }

            var held = _held;
            if (held != Mods.None) _otherKeyUsed = true;

            bool show = (held & (Mods.Ctrl | Mods.Alt)) != 0
                        || (held & ShiftWin) == ShiftWin
                        || opt.SingleKeys.Contains(vk)
                        || (opt.ShowWinCombos && (held & Mods.Win) != 0);

            if (show && !_paused)
            {
                var keys = ModNames(held);
                keys.Add(KeyNames.Get(vk, scanCode, (flags & Native.LLKHF_EXTENDED) != 0));
                ComboDetected?.Invoke(keys.ToArray());
            }
        }
        else
        {
            _down.Remove(vk);
            if (mod == Mods.None) return;

            _held = ComputeHeld();
            if (_held != Mods.None) return;

            // All modifiers released: was it a modifier-only chord?
            if (!_otherKeyUsed && !_paused)
            {
                var seen = _seenSinceIdle;
                if (BitCount(seen) >= 2 && ((seen & (Mods.Ctrl | Mods.Alt)) != 0 || seen == ShiftWin))
                    ComboDetected?.Invoke(ModNames(seen).ToArray());
                else if (seen == Mods.Win && (opt.SingleKeys.Contains(0x5B) || opt.SingleKeys.Contains(0x5C)))
                    ComboDetected?.Invoke(["Win"]);
            }
            _seenSinceIdle = Mods.None;
            _otherKeyUsed = false;
        }
    }

    /// <summary>
    /// Key-up events can be lost (Win+L, UAC prompts, Ctrl+Alt+Del). Drop keys Windows no longer
    /// reports as down so modifiers don't get stuck.
    /// </summary>
    private void PruneStaleKeys(uint currentVk)
    {
        if (_down.Count <= 1) return;
        List<uint>? stale = null;
        foreach (var k in _down)
            if (k != currentVk && !_isPhysicallyDown(k))
                (stale ??= new()).Add(k);
        if (stale == null) return;

        foreach (var k in stale) _down.Remove(k);
        _held = ComputeHeld();
        var currentMod = ModOf(currentVk);
        if ((_held & ~currentMod) == Mods.None)
        {
            _seenSinceIdle = _held;
            _otherKeyUsed = false;
        }
    }

    private Mods ComputeHeld()
    {
        var m = Mods.None;
        foreach (var k in _down) m |= ModOf(k);
        return m;
    }

    private static Mods ModOf(uint vk) => vk switch
    {
        0x11 or 0xA2 or 0xA3 => Mods.Ctrl,
        0x12 or 0xA4 or 0xA5 => Mods.Alt,
        0x10 or 0xA0 or 0xA1 => Mods.Shift,
        0x5B or 0x5C => Mods.Win,
        _ => Mods.None,
    };

    private static List<string> ModNames(Mods m)
    {
        var l = new List<string>(5);
        if ((m & Mods.Ctrl) != 0) l.Add("Ctrl");
        if ((m & Mods.Alt) != 0) l.Add("Alt");
        if ((m & Mods.Shift) != 0) l.Add("Shift");
        if ((m & Mods.Win) != 0) l.Add("Win");
        return l;
    }

    private static int BitCount(Mods m) => System.Numerics.BitOperations.PopCount((uint)m);
}
