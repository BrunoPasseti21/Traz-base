using System.Drawing.Text;

namespace SupraKit.App;

/// <summary>Suaviza os rótulos sem depender da suavização de fontes nativas do Windows.</summary>
internal sealed class SmoothLabel : Label
{
    public SmoothLabel()
    {
        UseCompatibleTextRendering = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var previous = e.Graphics.TextRenderingHint;
        try
        {
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            base.OnPaint(e);
        }
        finally
        {
            e.Graphics.TextRenderingHint = previous;
        }
    }
}
