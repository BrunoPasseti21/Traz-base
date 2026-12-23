using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SupraKit.App;

/// <summary>Mantém as métricas nativas e solicita ClearType no HFONT dos campos e listas.</summary>
internal sealed class NativeTextSmoothing : NativeWindow
{
    private static readonly ConditionalWeakTable<Control, NativeTextSmoothing> Hooks = new();
    private IntPtr _font;

    internal static void AttachTree(Control control)
    {
        if (Hooks.TryGetValue(control, out _)) return;
        var hook = new NativeTextSmoothing();
        Hooks.Add(control, hook);
        control.ControlAdded += (_, e) => { if (e.Control is not null) AttachTree(e.Control); };
        if (control is TextBoxBase or ListView or ListBox or ComboBox or DateTimePicker)
        {
            void AttachHandle()
            {
                hook.AssignHandle(control.Handle);
                var font = SendMessage(control.Handle, 0x0031, IntPtr.Zero, IntPtr.Zero); // WM_GETFONT
                if (font != IntPtr.Zero) SendMessage(control.Handle, 0x0030, font, new IntPtr(1));
            }
            control.HandleCreated += (_, _) => AttachHandle();
            if (control.IsHandleCreated) AttachHandle();
        }
        foreach (Control child in control.Controls) AttachTree(child);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0030 && m.WParam != IntPtr.Zero) // WM_SETFONT
        {
            var definition = new LogFont();
            if (GetObject(m.WParam, Marshal.SizeOf<LogFont>(), definition) != 0)
            {
                definition.Quality = 5; // CLEARTYPE_QUALITY
                var replacement = CreateFontIndirect(definition);
                if (replacement != IntPtr.Zero)
                {
                    var old = _font;
                    _font = replacement;
                    m.WParam = replacement;
                    base.WndProc(ref m);
                    if (old != IntPtr.Zero) DeleteObject(old);
                    return;
                }
            }
        }
        if (m.Msg == 0x0082) // WM_NCDESTROY: o HWND não usa mais a fonte.
        {
            base.WndProc(ref m);
            if (_font != IntPtr.Zero) DeleteObject(_font);
            _font = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal sealed class LogFont
    {
        public int Height, Width, Escapement, Orientation, Weight;
        public byte Italic, Underline, StrikeOut, CharacterSet, OutPrecision, ClipPrecision, Quality, PitchAndFamily;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string FaceName = "";
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")]
    internal static extern int GetObject(IntPtr handle, int size, [Out] LogFont definition);
    [DllImport("gdi32.dll", EntryPoint = "CreateFontIndirectW")]
    private static extern IntPtr CreateFontIndirect([In] LogFont definition);
    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);
}
