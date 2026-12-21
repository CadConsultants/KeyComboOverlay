using System.Text;

namespace KeyComboOverlay;

internal static class KeyNames
{
    private static readonly Dictionary<uint, string> Map = new()
    {
        [0x1B] = "Esc", [0x0D] = "Enter", [0x08] = "Backspace", [0x09] = "Tab", [0x20] = "Space",
        [0x2E] = "Del", [0x2D] = "Ins", [0x24] = "Home", [0x23] = "End", [0x21] = "PgUp", [0x22] = "PgDn",
        [0x25] = "←", [0x26] = "↑", [0x27] = "→", [0x28] = "↓",
        [0x2C] = "PrtSc", [0x13] = "Pause", [0x03] = "Break", [0x14] = "Caps Lock", [0x90] = "Num Lock",
        [0x91] = "Scroll Lock", [0x5D] = "Menu",
        [0x6A] = "Num *", [0x6B] = "Num +", [0x6D] = "Num -", [0x6E] = "Num .", [0x6F] = "Num /",
        [0xAD] = "Mute", [0xAE] = "Vol -", [0xAF] = "Vol +", [0xB0] = "Next Track", [0xB1] = "Prev Track",
        [0xB2] = "Stop", [0xB3] = "Play/Pause",
        [0xA6] = "Browser Back", [0xA7] = "Browser Fwd",
    };

    public static string Get(uint vk, uint scanCode, bool extended)
    {
        if (Map.TryGetValue(vk, out var n)) return n;
        if (vk is >= 0x70 and <= 0x87) return "F" + (vk - 0x6F);
        if (vk is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A)) return ((char)vk).ToString();
        if (vk is >= 0x60 and <= 0x69) return "Num " + (vk - 0x60);

        // Punctuation keys: use the character from the current keyboard layout (; / [ etc.)
        uint ch = Native.MapVirtualKey(vk, Native.MAPVK_VK_TO_CHAR) & 0x7FFF;
        if (ch > 0x20) return char.ToUpperInvariant((char)ch).ToString();

        var sb = new StringBuilder(64);
        int lParam = (int)((scanCode & 0xFF) << 16) | (extended ? 1 << 24 : 0);
        if (Native.GetKeyNameText(lParam, sb, sb.Capacity) > 0) return sb.ToString();

        return ((Keys)vk).ToString();
    }
}
