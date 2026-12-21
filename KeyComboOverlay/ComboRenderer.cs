using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace KeyComboOverlay;

/// <summary>Draws a key combination into a 32-bit ARGB bitmap (per-pixel alpha).</summary>
internal static class ComboRenderer
{
    public static Bitmap Render(IReadOnlyList<string> keys, int count, AppSettings s, float scale)
    {
        using var font = new Font(s.FontFamily, s.FontSize * scale, s.Bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        using var measureFmt = (StringFormat)StringFormat.GenericTypographic.Clone();
        measureFmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
        using var centerFmt = (StringFormat)measureFmt.Clone();
        centerFmt.Alignment = StringAlignment.Center;
        centerFmt.LineAlignment = StringAlignment.Center;

        float pad = s.PanelPadding * scale, spacing = s.KeySpacing * scale;
        float kpx = s.KeyPaddingX * scale, kpy = s.KeyPaddingY * scale;
        float border = s.BorderWidth * scale, depth = s.KeyDepth * scale;
        string sep = s.Separator ?? "";
        string? countText = count > 1 ? "×" + count : null;

        using var probe = new Bitmap(1, 1);
        using var mg = Graphics.FromImage(probe);
        mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float lineH = font.GetHeight(mg);
        SizeF Measure(string t) => t.Length == 0 ? SizeF.Empty : mg.MeasureString(t, font, PointF.Empty, measureFmt);

        Color textC = s.TextColorValue, keyC = s.KeyColorValue, borderC = s.KeyBorderColorValue,
              sepC = s.SeparatorColorValue, panelC = s.PanelColorValue;

        if (s.Style == DisplayStyle.Text)
        {
            var joiner = sep.Length > 0 ? $" {sep} " : " ";
            var text = string.Join(joiner, keys) + (countText != null ? "  " + countText : "");
            var sz = Measure(text);
            int w = (int)Math.Ceiling(sz.Width + 2 * pad + 2 * kpx), h = (int)Math.Ceiling(lineH + 2 * pad + 2 * kpy);
            var bmp = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppArgb);
            using var g = NewGraphics(bmp);
            if (panelC.A > 0)
                using (var b = new SolidBrush(panelC)) using (var p = RoundRect(new RectangleF(0, 0, w, h), s.CornerRadius * scale)) g.FillPath(b, p);
            using (var tb = new SolidBrush(textC)) g.DrawString(text, font, tb, new RectangleF(0, 0, w, h), centerFmt);
            return bmp;
        }

        // Keycaps layout
        float capFaceH = lineH + 2 * kpy;
        float capH = capFaceH + depth;
        var capWidths = keys.Select(k => Math.Max(Measure(k).Width + 2 * kpx, capFaceH)).ToArray();
        float sepW = Measure(sep).Width;
        float countW = countText != null ? Measure(countText).Width : 0;

        float contentW = capWidths.Sum();
        if (keys.Count > 1) contentW += (keys.Count - 1) * (sepW > 0 ? sepW + 2 * spacing : spacing);
        if (countText != null) contentW += 2 * spacing + countW;

        int width = (int)Math.Ceiling(contentW + 2 * pad);
        int height = (int)Math.Ceiling(capH + 2 * pad);
        var bitmap = new Bitmap(Math.Max(1, width), Math.Max(1, height), PixelFormat.Format32bppArgb);
        using var gr = NewGraphics(bitmap);

        if (panelC.A > 0)
            using (var b = new SolidBrush(panelC)) using (var p = RoundRect(new RectangleF(0, 0, width, height), s.CornerRadius * scale)) gr.FillPath(b, p);

        using var keyBrush = new SolidBrush(keyC);
        using var sideBrush = new SolidBrush(borderC);
        using var textBrush = new SolidBrush(textC);
        using var sepBrush = new SolidBrush(sepC);
        using var pen = new Pen(borderC, Math.Max(border, 0.01f));
        float kr = s.KeyCornerRadius * scale;

        float x = pad, y = pad;
        for (int i = 0; i < keys.Count; i++)
        {
            var face = new RectangleF(x, y, capWidths[i], capFaceH);
            if (depth > 0 && borderC.A > 0)
                using (var side = RoundRect(new RectangleF(x, y + depth, capWidths[i], capFaceH), kr)) gr.FillPath(sideBrush, side);
            using (var facePath = RoundRect(face, kr))
            {
                if (keyC.A > 0) gr.FillPath(keyBrush, facePath);
                if (border > 0 && borderC.A > 0)
                {
                    var inset = RectangleF.Inflate(face, -border / 2, -border / 2);
                    using var bp = RoundRect(inset, Math.Max(0, kr - border / 2));
                    gr.DrawPath(pen, bp);
                }
            }
            gr.DrawString(keys[i], font, textBrush, face, centerFmt);
            x += capWidths[i];

            if (i < keys.Count - 1)
            {
                if (sepW > 0)
                {
                    x += spacing;
                    gr.DrawString(sep, font, sepBrush, new RectangleF(x, y, sepW, capFaceH), centerFmt);
                    x += sepW + spacing;
                }
                else x += spacing;
            }
        }

        if (countText != null)
        {
            x += 2 * spacing;
            gr.DrawString(countText, font, sepBrush, new RectangleF(x, y, countW, capFaceH), centerFmt);
        }

        return bitmap;
    }

    private static Graphics NewGraphics(Bitmap bmp)
    {
        var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; // ClearType doesn't work on transparent surfaces
        return g;
    }

    private static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            p.AddRectangle(r);
            return p;
        }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
