namespace SupraKit.App;

internal sealed class SmoothToolTip : ToolTip
{
    public SmoothToolTip()
    {
        OwnerDraw = true;
        Draw += (_, e) =>
        {
            e.DrawBackground();
            e.DrawBorder();
            var bounds = Rectangle.Inflate(e.Bounds, -2, -2);
            SmoothText.DrawText(e.Graphics, e.ToolTipText, e.Font ?? SystemFonts.DefaultFont, bounds, ForeColor,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        };
    }
}
