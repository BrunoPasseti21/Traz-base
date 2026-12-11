using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class TextSmoothingTests
{
    [STATestMethod]
    public void NativeField_PreservesMetricsAndClearTypeAfterFontAndHandleChanges()
    {
        using var field = new RecreatedTextBox();
        NativeTextSmoothing.AttachTree(field);
        AssertSmooth(field);
        using var larger = new Font(field.Font.FontFamily, 14f);
        field.Font = larger;
        var before = AssertSmooth(field);
        field.Recreate();
        var after = AssertSmooth(field);
        Assert.AreEqual(before.Height, after.Height);
        Assert.AreEqual(before.FaceName, after.FaceName);
    }

    [STATestMethod]
    public void NativeField_AddedLaterReceivesSmoothing()
    {
        using var panel = new Panel();
        NativeTextSmoothing.AttachTree(panel);
        using var field = new TextBox();
        panel.Controls.Add(field);
        AssertSmooth(field);
    }

    private static NativeTextSmoothing.LogFont AssertSmooth(Control control)
    {
        var font = SendMessage(control.Handle, 0x0031, IntPtr.Zero, IntPtr.Zero);
        var definition = new NativeTextSmoothing.LogFont();
        Assert.AreEqual(Marshal.SizeOf<NativeTextSmoothing.LogFont>(),
            NativeTextSmoothing.GetObject(font, Marshal.SizeOf<NativeTextSmoothing.LogFont>(), definition));
        Assert.AreEqual((byte)5, definition.Quality);
        using var original = Graphics.FromHwnd(control.Handle);
        var expected = new NativeTextSmoothing.LogFont();
        control.Font.ToLogFont(expected, original);
        Assert.AreEqual(expected.Height, definition.Height);
        Assert.AreEqual(expected.Weight, definition.Weight);
        return definition;
    }

    private sealed class RecreatedTextBox : TextBox
    {
        public void Recreate() => RecreateHandle();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
