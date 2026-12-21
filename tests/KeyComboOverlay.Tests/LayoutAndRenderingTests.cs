namespace KeyComboOverlay.Tests;

/// <summary>Where the overlay goes on a monitor, and what the drawn bitmap looks like.</summary>
public class LayoutTests
{
    private static readonly Rectangle WorkArea = new(0, 0, 1920, 1040); // 1080p minus a 40px taskbar
    private static readonly Size Box = new(200, 50);

    [Theory]
    [InlineData(ScreenAnchor.TopLeft, 60, 60)]
    [InlineData(ScreenAnchor.TopCenter, 860, 60)]
    [InlineData(ScreenAnchor.TopRight, 1660, 60)]
    [InlineData(ScreenAnchor.MiddleLeft, 60, 495)]
    [InlineData(ScreenAnchor.Center, 860, 495)]
    [InlineData(ScreenAnchor.MiddleRight, 1660, 495)]
    [InlineData(ScreenAnchor.BottomLeft, 60, 930)]
    [InlineData(ScreenAnchor.BottomCenter, 860, 930)]
    [InlineData(ScreenAnchor.BottomRight, 1660, 930)]
    public void Each_anchor_places_the_overlay_inside_the_margin(ScreenAnchor anchor, int x, int y)
    {
        var s = new AppSettings { Anchor = anchor, Margin = 60 };
        Assert.Equal(new Point(x, y), OverlayWindow.ComputeLocation(s, WorkArea, Box, 1f));
    }

    [Fact]
    public void Offsets_shift_the_overlay()
    {
        var s = new AppSettings { Anchor = ScreenAnchor.TopLeft, Margin = 0, OffsetX = 25, OffsetY = -10 };
        Assert.Equal(new Point(25, -10), OverlayWindow.ComputeLocation(s, WorkArea, Box, 1f));
    }

    [Fact]
    public void Margin_and_offsets_scale_with_display_scaling()
    {
        var s = new AppSettings { Anchor = ScreenAnchor.TopLeft, Margin = 60, OffsetX = 10, OffsetY = 10 };
        Assert.Equal(new Point(140, 140), OverlayWindow.ComputeLocation(s, WorkArea, Box, 2f));
    }

    [Fact]
    public void Position_is_relative_to_the_chosen_monitor()
    {
        var secondMonitor = new Rectangle(1920, -200, 2560, 1400);
        var s = new AppSettings { Anchor = ScreenAnchor.BottomRight, Margin = 0 };
        Assert.Equal(new Point(1920 + 2560 - 200, -200 + 1400 - 50), OverlayWindow.ComputeLocation(s, secondMonitor, Box, 1f));
    }
}

public class RenderingTests
{
    private static Bitmap Render(AppSettings s, int count = 1, float scale = 1f, params string[] keys) =>
        ComboRenderer.Render(keys.Length == 0 ? ["Ctrl", "C"] : keys, count, s, scale);

    [Theory]
    [InlineData(DisplayStyle.Keycaps)]
    [InlineData(DisplayStyle.Text)]
    public void Renders_a_non_empty_bitmap(DisplayStyle style)
    {
        using var bmp = Render(new AppSettings { Style = style });
        Assert.True(bmp.Width > 20 && bmp.Height > 10, $"size {bmp.Size}");
        Assert.Equal(System.Drawing.Imaging.PixelFormat.Format32bppArgb, bmp.PixelFormat);
    }

    [Fact]
    public void More_keys_make_it_wider()
    {
        var s = new AppSettings();
        using var two = Render(s, 1, 1f, "Ctrl", "C");
        using var three = Render(s, 1, 1f, "Ctrl", "Shift", "C");
        Assert.True(three.Width > two.Width);
        Assert.Equal(two.Height, three.Height);
    }

    [Fact]
    public void Repeat_counter_adds_width()
    {
        var s = new AppSettings();
        using var once = Render(s, 1);
        using var thrice = Render(s, 3);
        Assert.True(thrice.Width > once.Width);
    }

    [Fact]
    public void Display_scaling_scales_the_bitmap()
    {
        var s = new AppSettings();
        using var x1 = Render(s, 1, 1f);
        using var x2 = Render(s, 1, 2f);
        Assert.InRange(x2.Width / (double)x1.Width, 1.8, 2.2);
        Assert.InRange(x2.Height / (double)x1.Height, 1.8, 2.2);
    }

    [Fact]
    public void Bigger_font_makes_it_bigger()
    {
        using var small = Render(new AppSettings { FontSize = 12 });
        using var big = Render(new AppSettings { FontSize = 30 });
        Assert.True(big.Height > small.Height && big.Width > small.Width);
    }

    [Fact]
    public void Opaque_panel_fills_the_corners_when_not_rounded()
    {
        using var bmp = Render(new AppSettings { PanelColor = "#FF00FF00", CornerRadius = 0 });
        Assert.Equal(Color.FromArgb(255, 0, 255, 0).ToArgb(), bmp.GetPixel(1, 1).ToArgb());
    }

    [Fact]
    public void Rounded_panel_leaves_the_very_corner_transparent()
    {
        using var bmp = Render(new AppSettings { PanelColor = "#FF00FF00", CornerRadius = 12 });
        Assert.Equal(0, bmp.GetPixel(0, 0).A);
    }

    [Fact]
    public void Semi_transparent_panel_color_keeps_its_alpha()
    {
        using var bmp = Render(new AppSettings { PanelColor = "#80000000", CornerRadius = 0 });
        Assert.InRange(bmp.GetPixel(1, 1).A, 0x7E, 0x82);
    }

    [Fact]
    public void Panel_with_zero_alpha_is_not_drawn()
    {
        using var bmp = Render(new AppSettings { PanelColor = "#00000000", CornerRadius = 0 });
        Assert.Equal(0, bmp.GetPixel(1, 1).A);
    }

    [Fact]
    public void Key_caps_use_the_key_color()
    {
        var s = new AppSettings
        {
            KeyColor = "#FFFF0000", PanelColor = "#00000000", BorderWidth = 0, KeyDepth = 0,
            PanelPadding = 10, KeyPaddingX = 30, KeyCornerRadius = 0,
        };
        using var bmp = Render(s);
        // Just inside the first cap's top-left corner, clear of the label.
        Assert.Equal(Color.Red.ToArgb(), bmp.GetPixel(12, 12).ToArgb());
    }
}

public class KeyNamesTests
{
    [Theory]
    [InlineData(0x41u, "A")]
    [InlineData(0x5Au, "Z")]
    [InlineData(0x30u, "0")]
    [InlineData(0x70u, "F1")]
    [InlineData(0x7Bu, "F12")]
    [InlineData(0x87u, "F24")]
    [InlineData(0x1Bu, "Esc")]
    [InlineData(0x0Du, "Enter")]
    [InlineData(0x20u, "Space")]
    [InlineData(0x2Eu, "Del")]
    [InlineData(0x25u, "←")]
    [InlineData(0x26u, "↑")]
    [InlineData(0x27u, "→")]
    [InlineData(0x28u, "↓")]
    [InlineData(0x2Cu, "PrtSc")]
    [InlineData(0x63u, "Num 3")]
    [InlineData(0x6Bu, "Num +")]
    public void Friendly_key_names(uint vk, string expected)
    {
        Assert.Equal(expected, KeyNames.Get(vk, 0, false));
    }
}
