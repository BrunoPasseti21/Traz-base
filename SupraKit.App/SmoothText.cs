using System.Drawing.Text;

namespace SupraKit.App;

internal static class SmoothText
{
    public static void DrawText(Graphics graphics, string? text, Font font, Rectangle bounds, Color color, TextFormatFlags flags)
    {
        if (string.IsNullOrEmpty(text) || bounds.Width <= 0 || bounds.Height <= 0) return;
        using var format = new StringFormat(StringFormat.GenericTypographic);
        format.FormatFlags &= ~StringFormatFlags.NoClip;
        if (!flags.HasFlag(TextFormatFlags.WordBreak)) format.FormatFlags |= StringFormatFlags.NoWrap;
        format.Trimming = flags.HasFlag(TextFormatFlags.EndEllipsis) ? StringTrimming.EllipsisCharacter : StringTrimming.None;
        format.Alignment = flags.HasFlag(TextFormatFlags.HorizontalCenter) ? StringAlignment.Center
            : flags.HasFlag(TextFormatFlags.Right) ? StringAlignment.Far : StringAlignment.Near;
        format.LineAlignment = flags.HasFlag(TextFormatFlags.VerticalCenter) ? StringAlignment.Center
            : flags.HasFlag(TextFormatFlags.Bottom) ? StringAlignment.Far : StringAlignment.Near;
        format.HotkeyPrefix = flags.HasFlag(TextFormatFlags.NoPrefix) ? HotkeyPrefix.None
            : flags.HasFlag(TextFormatFlags.HidePrefix) ? HotkeyPrefix.Hide : HotkeyPrefix.Show;
        if (flags.HasFlag(TextFormatFlags.RightToLeft)) format.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
        var previous = graphics.TextRenderingHint;
        try
        {
            graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using var brush = new SolidBrush(color);
            graphics.DrawString(text, font, brush, bounds, format);
        }
        finally { graphics.TextRenderingHint = previous; }
    }
}
