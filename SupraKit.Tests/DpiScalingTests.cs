using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class DpiScalingTests
{
    [STATestMethod]
    public void CenteredHomeControls_KeepSizeAfterInitiallyNarrowLayout()
    {
        using var page = new TableLayoutPanel { Size = new Size(200, 100), ColumnCount = 1, RowCount = 2 };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 420));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var logo = new PictureBox { Size = new Size(600, 400), MinimumSize = new Size(600, 400), Anchor = AnchorStyles.None };
        var card = new Panel { Size = new Size(440, 116), MinimumSize = new Size(440, 116), Anchor = AnchorStyles.None };
        page.Controls.Add(logo, 0, 0);
        page.Controls.Add(card, 0, 1);
        page.PerformLayout();
        page.Size = new Size(1030, 800);
        page.PerformLayout();
        Assert.AreEqual(new Size(600, 400), logo.Size);
        Assert.AreEqual(440, card.Width);
        Assert.AreEqual((page.ClientSize.Width - card.Width) / 2, card.Left, 1);
    }

    [STATestMethod]
    public void MonitorChanges_ScaleControlsAndRestoreOriginalSizes()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var previousContext = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try
        {
            using var form = new DpiScaledForm { ClientSize = new Size(1000, 700), StartPosition = FormStartPosition.Manual };
            using var font = new Font("Segoe UI", 10f);
            var label = new SmoothLabel { Text = "Cópia, extração e configuração Firebird", Font = font, AutoSize = true, Location = new Point(20, 20) };
            var button = new RoundedButton { Text = "Trazer e preparar base", Font = font, Bounds = new Rectangle(20, 70, 220, 36) };
            form.Controls.AddRange([label, button]);
            _ = form.Handle;
            _ = label.Handle;
            _ = button.Handle;
            form.PerformAutoScale();
            var originalDpi = form.DeviceDpi;
            var originalBounds = button.Bounds;
            foreach (var dpi in new[] { 120, 144, 96, 120, originalDpi })
            {
                var rectangle = form.Bounds;
                var suggested = new NativeRectangle { Left = rectangle.Left, Top = rectangle.Top, Right = rectangle.Right, Bottom = rectangle.Bottom };
                var memory = Marshal.AllocHGlobal(Marshal.SizeOf<NativeRectangle>());
                try
                {
                    Marshal.StructureToPtr(suggested, memory, false);
                    SendMessage(form.Handle, 0x02E0, new IntPtr(dpi | (dpi << 16)), memory);
                }
                finally { Marshal.FreeHGlobal(memory); }
                form.PerformLayout();
                Assert.AreEqual(dpi, form.DeviceDpi);
                Assert.AreEqual((int)Math.Round(originalBounds.Width * dpi / (double)originalDpi), button.Width, 2);
                Assert.IsGreaterThanOrEqualTo(label.GetPreferredSize(Size.Empty).Height, label.Height);
                Assert.IsGreaterThan(label.Bottom, button.Top);
                Assert.IsGreaterThan(button.Font.Height, button.Height);
            }
            Assert.AreEqual(originalBounds.Width, button.Width, 2);
            Assert.AreEqual(originalBounds.Height, button.Height, 2);
        }
        finally { SetThreadDpiAwarenessContext(previousContext); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
