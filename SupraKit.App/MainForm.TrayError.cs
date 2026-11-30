using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace SupraKit.App;

internal sealed partial class MainForm
{
    private bool _searchBaseActive;
    private bool _searchBaseError;
    private Icon? _searchBaseErrorIcon;

    private void SetSearchBaseError(bool error)
    {
        _searchBaseError = error;
        if (error)
        {
            EnsureTrayIcon();
            if (_searchBaseErrorIcon is null)
            {
                _searchBaseErrorIcon = CreateSearchBaseErrorIcon();
                FormClosed += (_, _) => _searchBaseErrorIcon?.Dispose();
            }
        }
        if (_notifyIcon is not null)
            _notifyIcon.Icon = error ? _searchBaseErrorIcon : Icon;
        RefreshTrayTooltip();
    }

    private Icon CreateSearchBaseErrorIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);
            if (Icon is not null) graphics.DrawIcon(Icon, new Rectangle(4, 0, 24, 23));
            using var outline = new Pen(Color.White, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var cross = new Pen(Color.FromArgb(220, 38, 38), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            foreach (var pen in new[] { outline, cross })
            {
                graphics.DrawLine(pen, 12, 24, 20, 30);
                graphics.DrawLine(pen, 20, 24, 12, 30);
            }
        }
        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally { DestroyTrayErrorIcon(handle); }
    }

    [DllImport("user32.dll", EntryPoint = "DestroyIcon")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyTrayErrorIcon(IntPtr handle);
}
