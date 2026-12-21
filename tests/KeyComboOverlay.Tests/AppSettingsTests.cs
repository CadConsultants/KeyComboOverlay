namespace KeyComboOverlay.Tests;

/// <summary>Settings parsing, validation and persistence.</summary>
public class AppSettingsTests
{
    // ---- Single-key list -------------------------------------------------------------

    [Fact]
    public void Default_single_keys_are_Esc_Win_and_F1_to_F12()
    {
        var set = AppSettings.ParseKeyList(new AppSettings().SingleKeys);
        uint[] expected = [0x1B, 0x5B, 0x5C, .. Enumerable.Range(0x70, 12).Select(i => (uint)i)];
        Assert.Equal(expected.OrderBy(x => x), set.OrderBy(x => x));
    }

    [Theory]
    [InlineData("F3-F1", new uint[] { 0x70, 0x71, 0x72 })]
    [InlineData("f22 - f30", new uint[] { 0x85, 0x86, 0x87 })] // clamped at F24
    [InlineData("esc, DEL, ins, PrtSc", new uint[] { 0x1B, 0x2E, 0x2D, 0x2C })]
    [InlineData("windows", new uint[] { 0x5B, 0x5C })]
    [InlineData("Tab, Pause, Apps", new uint[] { 0x09, 0x13, 0x5D })]
    [InlineData("NotAKey, , Tab", new uint[] { 0x09 })]
    [InlineData("", new uint[0])]
    public void Single_key_list_parsing(string text, uint[] expected)
    {
        Assert.Equal(expected.OrderBy(x => x), AppSettings.ParseKeyList(text).OrderBy(x => x));
    }

    [Fact]
    public void Null_single_key_list_is_empty()
    {
        Assert.Empty(AppSettings.ParseKeyList(null));
    }

    // ---- Colors ----------------------------------------------------------------------

    [Theory]
    [InlineData("#80112233", 0x80, 0x11, 0x22, 0x33)]
    [InlineData("#112233", 0xFF, 0x11, 0x22, 0x33)]
    [InlineData("  #ff00ff00 ", 0xFF, 0x00, 0xFF, 0x00)]
    [InlineData("Red", 0xFF, 0xFF, 0x00, 0x00)]
    [InlineData("128, 10, 20, 30", 128, 10, 20, 30)]
    public void Color_parsing(string text, int a, int r, int g, int b)
    {
        var c = AppSettings.ParseColor(text);
        Assert.Equal((a, r, g, b), (c.A, c.R, c.G, c.B));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_color_is_fully_transparent(string text)
    {
        Assert.Equal(0, AppSettings.ParseColor(text).A);
    }

    [Fact]
    public void Unparseable_color_falls_back_to_white()
    {
        Assert.Equal(Color.White.ToArgb(), AppSettings.ParseColor("#nothex").ToArgb());
    }

    [Fact]
    public void Color_hex_round_trips_including_alpha()
    {
        var c = Color.FromArgb(0x40, 0x12, 0xAB, 0xEF);
        Assert.Equal("#4012ABEF", AppSettings.ToHex(c));
        Assert.Equal(c.ToArgb(), AppSettings.ParseColor(AppSettings.ToHex(c)).ToArgb());
    }

    [Fact]
    public void Color_pickers_in_the_settings_window_write_the_stored_hex_values()
    {
        var s = new AppSettings { PanelColorValue = Color.FromArgb(128, 0, 0, 0), TextColorValue = Color.Yellow };
        Assert.Equal("#80000000", s.PanelColor);
        Assert.Equal("#FFFFFF00", s.TextColor);
    }

    [Fact]
    public void Font_picker_writes_family_size_and_bold()
    {
        var s = new AppSettings();
        using var f = new Font("Arial", 31f, FontStyle.Regular);
        s.Font = f;
        Assert.Equal(("Arial", 31f, false), (s.FontFamily, s.FontSize, s.Bold));
    }

    // ---- Validation ------------------------------------------------------------------

    [Fact]
    public void Normalize_clamps_out_of_range_values()
    {
        var s = new AppSettings
        {
            DisplayDurationMs = 0, FadeInMs = -5, FadeOutMs = 999_999, MaxQueueLength = 0,
            Opacity = 7, FontSize = 1, CornerRadius = -1, KeySpacing = -3, KeyDepth = -2,
            FontFamily = " ", Monitor = null!, Separator = null!, SingleKeys = null!,
        };
        s.Normalize();

        Assert.Equal(100, s.DisplayDurationMs);
        Assert.Equal(0, s.FadeInMs);
        Assert.Equal(5000, s.FadeOutMs);
        Assert.Equal(1, s.MaxQueueLength);
        Assert.Equal(1.0, s.Opacity);
        Assert.Equal(6f, s.FontSize);
        Assert.Equal(0, s.CornerRadius);
        Assert.Equal(0, s.KeySpacing);
        Assert.Equal(0, s.KeyDepth);
        Assert.Equal("Segoe UI", s.FontFamily);
        Assert.Equal("Primary", s.Monitor);
        Assert.Equal("", s.Separator);
        Assert.Equal("", s.SingleKeys);
    }

    [Theory]
    [InlineData(0.0, 0.1)]
    [InlineData(0.05, 0.1)]
    [InlineData(0.5, 0.5)]
    [InlineData(1.0, 1.0)]
    [InlineData(double.NaN, 1.0)]
    public void Opacity_is_kept_between_0_1_and_1(double input, double expected)
    {
        var s = new AppSettings { Opacity = input };
        s.Normalize();
        Assert.Equal(expected, s.Opacity, 3);
    }

    // ---- JSON ------------------------------------------------------------------------

    [Fact]
    public void Json_with_comments_trailing_commas_and_enum_names_is_accepted()
    {
        var s = AppSettings.FromJson("""
            {
              // where it goes
              "Anchor": "TopRight",
              "monitor": "Cursor",          /* property names are case-insensitive */
              "Style": "Text",
              "DisplayDurationMs": 2500,
              "Opacity": 0.6,
              "PanelColor": "#40000000",
            }
            """);
        Assert.Equal(ScreenAnchor.TopRight, s.Anchor);
        Assert.Equal("Cursor", s.Monitor);
        Assert.Equal(DisplayStyle.Text, s.Style);
        Assert.Equal(2500, s.DisplayDurationMs);
        Assert.Equal(0.6, s.Opacity, 3);
        Assert.Equal(0x40, s.PanelColorValue.A);
    }

    [Fact]
    public void Json_values_are_normalized_on_load()
    {
        var s = AppSettings.FromJson("""{ "Opacity": 0, "DisplayDurationMs": 1 }""");
        Assert.Equal(0.1, s.Opacity, 3);
        Assert.Equal(100, s.DisplayDurationMs);
    }

    [Fact]
    public void Json_round_trip_keeps_every_setting()
    {
        var s = new AppSettings
        {
            Anchor = ScreenAnchor.MiddleLeft, Monitor = "2", Margin = 11, OffsetX = -5, OffsetY = 7,
            DisplayDurationMs = 900, FadeInMs = 0, FadeOutMs = 10, MaxQueueLength = 4, CollapseRepeats = false,
            SingleKeys = "F1-F4", ShowWinCombos = true, IgnoreInjectedKeys = true, Style = DisplayStyle.Text,
            Opacity = 0.4, FontFamily = "Consolas", FontSize = 14, Bold = false, Separator = "-",
            TextColor = "#FF010203", KeyColor = "#80040506", KeyBorderColor = "#FF070809",
            SeparatorColor = "#FF0A0B0C", PanelColor = "#00000000", KeyDepth = 0,
        };
        var back = AppSettings.FromJson(s.ToJson());
        Assert.Equal(s.ToJson(), back.ToJson());
    }

    [Fact]
    public void Json_contains_only_the_stored_values_not_the_settings_window_helpers()
    {
        var json = new AppSettings().ToJson();
        Assert.DoesNotContain("TextColorValue", json);
        Assert.DoesNotContain("\"Font\"", json);
        Assert.Contains("\"Anchor\": \"BottomCenter\"", json);
        Assert.Contains("\"PanelColor\": \"#D0181818\"", json);
    }

    [Fact]
    public void Clone_is_independent_of_the_original()
    {
        var s = new AppSettings { Margin = 10 };
        var c = s.Clone();
        c.Margin = 99;
        Assert.Equal(10, s.Margin);
    }

    // ---- File load / save ------------------------------------------------------------

    [Fact]
    public void Loading_a_missing_file_creates_it_with_defaults()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "sub", "settings.json");

        var s = AppSettings.Load(path, out var error);

        Assert.Null(error);
        Assert.True(File.Exists(path));
        Assert.Equal(new AppSettings().ToJson(), s.ToJson());
    }

    [Fact]
    public void Saved_settings_load_back()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        new AppSettings { Anchor = ScreenAnchor.TopLeft, Opacity = 1.0 }.Save(path);

        var s = AppSettings.Load(path, out var error);

        Assert.Null(error);
        Assert.Equal(ScreenAnchor.TopLeft, s.Anchor);
        Assert.Equal(1.0, s.Opacity);
    }

    [Fact]
    public void A_broken_file_gives_defaults_and_an_error_and_is_left_alone()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(path, "{ this is not json");

        var s = AppSettings.Load(path, out var error);

        Assert.NotNull(error);
        Assert.Contains(path, error);
        Assert.Equal(new AppSettings().ToJson(), s.ToJson());
        Assert.Equal("{ this is not json", File.ReadAllText(path));
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("kco-tests-").FullName;
        public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
    }
}
