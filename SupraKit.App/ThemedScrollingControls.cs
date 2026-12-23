namespace SupraKit.App;

internal sealed class ThemedProgressBar : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };
    private int _value;
    private int _marqueeOffset;
    private bool _isMarquee;

    internal Color TrackColor = Color.FromArgb(38, 47, 62);
    internal Color FillColor = Color.FromArgb(31, 111, 235);
    internal Color BorderColor = Color.FromArgb(57, 68, 84);

    internal void SetValue(int value)
    {
        var next = Math.Clamp(value, 0, 100);
        if (_value == next) return;
        _value = next;
        Invalidate();
    }

    internal void SetMarquee(bool value)
    {
        if (_isMarquee == value) return;
        _isMarquee = value;
        if (value) _timer.Start();
        else _timer.Stop();
        Invalidate();
    }

    public ThemedProgressBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 16;
        _timer.Tick += (_, _) =>
        {
            _marqueeOffset = (_marqueeOffset + Math.Max(2, ClientSize.Width / 35)) % Math.Max(1, ClientSize.Width);
            Invalidate();
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var bounds = ClientRectangle;
        if (bounds.Width < 3 || bounds.Height < 3) return;
        bounds.Inflate(-1, -1);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var track = new SolidBrush(TrackColor);
        using var border = new Pen(BorderColor);
        e.Graphics.FillRectangle(track, bounds);

        var fillWidth = _isMarquee ? Math.Max(20, bounds.Width / 3) : (int)(bounds.Width * _value / 100.0);
        var fillX = _isMarquee ? bounds.Left + _marqueeOffset - fillWidth : bounds.Left;
        var fillBounds = Rectangle.Intersect(bounds, new Rectangle(fillX, bounds.Top, fillWidth, bounds.Height));
        if (fillBounds.Width > 0)
        {
            using var fill = new SolidBrush(FillColor);
            e.Graphics.FillRectangle(fill, fillBounds);
        }
        e.Graphics.DrawRectangle(border, bounds);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}

internal interface IThemedScrollingControl
{
    void RefreshNativeTheme();
}

/// <summary>Painel com rolagem cuja barra nativa acompanha o tema claro/escuro.</summary>
internal sealed class ThemedPanel : Panel, IThemedScrollingControl
{
    public void RefreshNativeTheme()
    {
        if (!IsHandleCreated) return;
        var scroll = AutoScrollPosition;
        RecreateHandle();
        try { AutoScrollPosition = new Point(-scroll.X, -scroll.Y); }
        catch { /* painel sem conteúdo rolável neste momento */ }
    }
}

/// <summary>Estado global de tema: permite que os controles customizados pintem sem depender do tema nativo.</summary>
internal static class ThemeState
{
    public static bool IsDark { get; set; }
}

/// <summary>
/// Caixa de seleção desenhada manualmente, no padrão visual do app (não usa o glyph nativo
/// do Windows, que permaneceu com cores incoerentes quando o app força o tema claro).
/// </summary>
internal sealed class ThemedCheckBox : Control
{
    private bool _checked;
    private bool _pointerOver;

    public event EventHandler? CheckedChanged;

    [System.ComponentModel.DefaultValue(false)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ThemedCheckBox()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        TabStop = true;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var textSize = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, 0), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        return new Size(26 + 8 + textSize.Width, Math.Max(26, textSize.Height + 10));
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Invalidate(); }

    protected override void OnMouseEnter(EventArgs e) { _pointerOver = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _pointerOver = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var dark = ThemeState.IsDark;
        var surface = dark ? Color.FromArgb(34, 42, 55) : Color.White;
        var text = Enabled ? (dark ? Color.FromArgb(232, 237, 245) : Color.FromArgb(29, 42, 61)) : (dark ? Color.FromArgb(120, 130, 148) : Color.FromArgb(160, 168, 181));
        if (BackColor != Color.Transparent) e.Graphics.Clear(surface);

        var boxTop = (Height - 16) / 2;
        var box = new Rectangle(1, boxTop, 16, 16);
        var radius = 3;
        using var boxPath = RoundedPath(box, radius);

        var boxBack = _checked ? Color.FromArgb(31, 111, 235)
            : dark ? Color.FromArgb(43, 53, 69)
            : Color.FromArgb(249, 251, 254);
        if (_pointerOver && !_checked) boxBack = dark ? Color.FromArgb(57, 68, 84) : Color.FromArgb(231, 240, 255);
        else if (_pointerOver && _checked) boxBack = Color.FromArgb(45, 125, 245);
        using var back = new SolidBrush(boxBack);
        e.Graphics.FillPath(back, boxPath);

        var borderColor = _checked ? Color.FromArgb(31, 111, 235)
            : _pointerOver ? Color.FromArgb(31, 111, 235)
            : dark ? Color.FromArgb(83, 98, 119) : Color.FromArgb(187, 197, 214);
        using var borderPen = new Pen(borderColor, 1.2f) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset };
        e.Graphics.DrawPath(borderPen, boxPath);

        if (_checked)
        {
            using var checkPen = new Pen(Color.White, 1.8f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
            e.Graphics.DrawLines(checkPen, new[] {
                new PointF(box.Left + 3.7f, boxTop + 8.5f),
                new PointF(box.Left + 6.9f, boxTop + 11.3f),
                new PointF(box.Left + 12.3f, boxTop + 5.2f)
            });
        }

        if (Focused)
        {
            var focusBounds = new Rectangle(0, heightFocusPadding, 25, Height - 2 * heightFocusPadding);
            ControlPaint.DrawFocusRectangle(e.Graphics, focusBounds);
        }

        var textLeft = 26;
        var textRect = new Rectangle(textLeft, 0, Width - textLeft, Height);
        SmoothText.DrawText(e.Graphics, Text, Font, textRect, text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    private int heightFocusPadding => 2;

    private static System.Drawing.Drawing2D.GraphicsPath RoundedPath(Rectangle bounds, int radius)
    {
        if (radius <= 0)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            p.AddRectangle(bounds);
            return p;
        }
        var d = radius * 2;
        var arc = new Rectangle(bounds.Left, bounds.Top, d, d);
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - d;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - d;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>
/// Botão de ação/fluxo com cantos realmente arredondados (desenho próprio).
/// O nativo do Windows 11 desenha uma moldura retangular plana que vaza
/// sobre o preenchimento do botão; aqui o caminho é recortado tanto na
/// pintura quanto na área de clique (Region), evitando o sangramento nos cantos.
/// </summary>
internal class RoundedButton : Button
{
    private bool _pointerOver;
    private bool _pressed;

    /// <summary>Raio dos cantos em pixels. 0 deixa o botão retangular (usado no botão de fechar).</summary>
    [System.ComponentModel.DefaultValue(8)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int CornerRadius { get; set; } = 8;

    public RoundedButton()
    {
        FlatStyle = FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            SetStyle(ControlStyles.ApplyThemingImplicitly, false);
            return cp;
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateRegion();
    }

    private void UpdateRegion()
    {
        using var path = CreateRoundRect(ClientRectangle, Math.Max(0, CornerRadius));
        Region = path is null ? null : new Region(path);
    }

    private static System.Drawing.Drawing2D.GraphicsPath? CreateRoundRect(Rectangle bounds, int radius)
    {
        if (bounds.Width < 1 || bounds.Height < 1) return null;
        if (radius <= 0)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            p.AddRectangle(bounds);
            return p;
        }

        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var arc = new Rectangle(bounds.Left, bounds.Top, diameter, diameter);
        var path2 = new System.Drawing.Drawing2D.GraphicsPath();
        path2.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path2.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path2.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path2.AddArc(arc, 90, 90);
        path2.CloseFigure();
        return path2;
    }

    protected override void OnMouseEnter(EventArgs e) { _pointerOver = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _pointerOver = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

    private static Color Blend(Color baseColor, Color target, float amount)
    {
        var r = (int)Math.Round(baseColor.R + (target.R - baseColor.R) * amount);
        var g = (int)Math.Round(baseColor.G + (target.G - baseColor.G) * amount);
        var b = (int)Math.Round(baseColor.B + (target.B - baseColor.B) * amount);
        return Color.FromArgb(baseColor.A, r, g, b);
    }

    private static float Luminance(Color color) =>
        (0.2126f * color.R + 0.7152f * color.G + 0.0722f * color.B) / 255f;

    private Color HoverColor()
    {
        if (FlatAppearance.MouseOverBackColor != Color.Empty) return FlatAppearance.MouseOverBackColor;
        return Blend(BackColor, Luminance(BackColor) < 0.5f ? Color.White : Color.Black,
            Luminance(BackColor) < 0.5f ? 0.16f : 0.12f);
    }

    private Color PressedColor()
    {
        if (FlatAppearance.MouseDownBackColor != Color.Empty) return FlatAppearance.MouseDownBackColor;
        return Blend(BackColor, Luminance(BackColor) < 0.5f ? Color.White : Color.Black,
            Luminance(BackColor) < 0.5f ? 0.28f : 0.22f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var fill = _pressed ? PressedColor()
            : _pointerOver ? HoverColor()
            : BackColor;
        var bounds = ClientRectangle;
        if (bounds.Width < 2 || bounds.Height < 2) { base.OnPaint(e); return; }
        var drawBounds = Rectangle.Inflate(bounds, -1, -1);

        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? Color.FromArgb(24, 30, 40));

        var radius = CornerRadius <= 0 ? 0 : Math.Min(CornerRadius, Math.Min(drawBounds.Width, drawBounds.Height) / 2);
        using var path = CreateRoundRect(drawBounds, radius);
        if (path is not null)
        {
            using var fillBrush = new SolidBrush(fill);
            e.Graphics.FillPath(fillBrush, path);
            if (FlatAppearance.BorderSize > 0 && FlatAppearance.BorderColor != Color.Empty)
            {
                using var borderPen = new Pen(FlatAppearance.BorderColor, Math.Max(1, FlatAppearance.BorderSize))
                {
                    Alignment = System.Drawing.Drawing2D.PenAlignment.Inset
                };
                e.Graphics.DrawPath(borderPen, path);
            }
        }

        if (!Enabled)
        {
            using var disabledFill = new SolidBrush(Color.FromArgb(80, 120, 128, 143));
            if (path is not null) e.Graphics.FillPath(disabledFill, path);
        }

        var textColor = Enabled ? ForeColor : SystemColors.GrayText;
        var textBounds = Rectangle.Inflate(bounds, -Padding.Horizontal, -Padding.Vertical);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        flags |= TextAlign switch
        {
            ContentAlignment.MiddleCenter or ContentAlignment.TopCenter or ContentAlignment.BottomCenter => TextFormatFlags.HorizontalCenter,
            ContentAlignment.MiddleRight or ContentAlignment.TopRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
            _ => TextFormatFlags.Left
        };
        if (_pressed && FlatAppearance.BorderSize == 0)
            textBounds.Offset(0, 1);

        // Desenha o ícone, pois o desenho próprio não chama o Paint nativo do Button.
        var image = Image;
        if (image is not null)
        {
            var textWidth = Text.Length == 0
                ? 0
                : TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis).Width;
            var gap = 6;
            var totalWidth = image.Width + (Text.Length > 0 ? gap + textWidth : 0);
            var startX = Text.Length == 0
                ? (Width - image.Width) / 2
                : Math.Max(Padding.Left, (Width - totalWidth) / 2);
            var imageY = (Height - image.Height) / 2;
            e.Graphics.DrawImage(image, startX, imageY, image.Width, image.Height);
            if (Text.Length > 0)
            {
                var textX = startX + image.Width + gap;
                var textRect2 = new Rectangle(textX, 0, Math.Max(0, Width - textX - Padding.Right), Height);
                flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
                flags |= TextAlign switch
                {
                    ContentAlignment.MiddleRight or ContentAlignment.TopRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
                    _ => TextFormatFlags.Left
                };
                SmoothText.DrawText(e.Graphics, Text, Font, textRect2, textColor, flags);
                return;
            }
        }
        SmoothText.DrawText(e.Graphics, Text, Font, textBounds, textColor, flags);
    }
}

/// <summary>TextBox sem theming implícito do Windows: a moldura/cores são sempre as controladas pelo aplicativo.</summary>
internal sealed class UnthemedTextBox : TextBox
{
    protected override CreateParams CreateParams
    {
        get
        {
            SetStyle(ControlStyles.ApplyThemingImplicitly, false);
            return base.CreateParams;
        }
    }
}

internal sealed class PlainNavigationButton : Button
{
    private bool _pointerOver;
    private bool _pressed;

    protected override CreateParams CreateParams
    {
        get
        {
            SetStyle(ControlStyles.ApplyThemingImplicitly, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            return base.CreateParams;
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _pointerOver = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _pointerOver = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _pressed = e.Button == MouseButtons.Left;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var color = _pressed && FlatAppearance.MouseDownBackColor != Color.Empty
            ? FlatAppearance.MouseDownBackColor
            : _pointerOver && FlatAppearance.MouseOverBackColor != Color.Empty
                ? FlatAppearance.MouseOverBackColor
                : BackColor;
        using (var background = new SolidBrush(color)) e.Graphics.FillRectangle(background, ClientRectangle);

        var image = Image;
        if (image is not null)
        {
            var imageX = ImageAlign == ContentAlignment.MiddleCenter
                ? (ClientSize.Width - image.Width) / 2
                : Padding.Left;
            var imageY = (ClientSize.Height - image.Height) / 2;
            e.Graphics.DrawImage(image, imageX, imageY, image.Width, image.Height);
        }

        if (string.IsNullOrEmpty(Text)) return;
        var textLeft = Padding.Left;
        var textWidth = Math.Max(0, ClientSize.Width - Padding.Horizontal);
        if (image is not null && ImageAlign != ContentAlignment.MiddleCenter)
        {
            textLeft += image.Width + 10;
            textWidth = Math.Max(0, ClientSize.Width - textLeft - Padding.Right);
        }
        var textBounds = new Rectangle(textLeft, Padding.Top, textWidth, Math.Max(0, ClientSize.Height - Padding.Vertical));
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        flags |= TextAlign switch
        {
            ContentAlignment.MiddleCenter or ContentAlignment.TopCenter or ContentAlignment.BottomCenter => TextFormatFlags.HorizontalCenter,
            ContentAlignment.MiddleRight or ContentAlignment.TopRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
            _ => TextFormatFlags.Left
        };
        SmoothText.DrawText(e.Graphics, Text, Font, textBounds, Enabled ? ForeColor : SystemColors.GrayText, flags);
    }
}

internal sealed class ThemedListView : ListView, IThemedScrollingControl
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal ListViewItem? HighlightedItem { get; set; }

    public ThemedListView()
    {
        OwnerDraw = true;
        DoubleBuffered = true;
    }

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        e.DrawDefault = !ThemeState.IsDark;
        if (ThemeState.IsDark)
        {
            DrawSmoothItem(e.Graphics, e.Bounds, e.Header?.Text ?? string.Empty, Font,
                false, ForeColor, Color.FromArgb(25, 25, 25),
                e.Header?.TextAlign ?? HorizontalAlignment.Left);
            using var border = new Pen(Color.FromArgb(65, 79, 98));
            e.Graphics.DrawLine(border, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom - 1);
        }
        base.OnDrawColumnHeader(e);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e)
    {
        if (View == View.Details) return; // cada coluna é pintada em OnDrawSubItem
        if (e.Item == HighlightedItem)
        {
            var dark = ThemeState.IsDark;
            var fill = e.Item.Selected
                ? (dark ? Color.FromArgb(18, 107, 78) : Color.FromArgb(137, 222, 178))
                : (dark ? Color.FromArgb(24, 71, 58) : Color.FromArgb(209, 250, 229));
            DrawSmoothItem(e.Graphics, e.Bounds, e.Item.Text, e.Item.Font, false,
                dark ? Color.White : Color.FromArgb(6, 78, 59), fill);
        }
        else
            DrawSmoothItem(e.Graphics, e.Bounds, e.Item.Text, e.Item.Font, e.Item.Selected, e.Item.ForeColor, e.Item.BackColor);
        if (e.Item.Focused && Focused) e.DrawFocusRectangle();
    }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        if (e.Item is null || e.SubItem is null) return;
        var style = e.Item.UseItemStyleForSubItems ? e.Item : null;
        DrawSmoothItem(e.Graphics, e.Bounds, e.SubItem.Text, style?.Font ?? e.SubItem.Font,
            e.Item.Selected && (FullRowSelect || e.ColumnIndex == 0),
            style?.ForeColor ?? e.SubItem.ForeColor, style?.BackColor ?? e.SubItem.BackColor,
            e.Header?.TextAlign ?? HorizontalAlignment.Left);
        if (e.ColumnIndex == 0 && e.Item.Focused && Focused)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.Bounds, -1, -1));
    }

    private void DrawSmoothItem(Graphics graphics, Rectangle bounds, string text, Font font,
        bool selected, Color foreground, Color background, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        var highlight = selected && (Focused || !HideSelection);
        var fill = highlight ? TrayMenuTheme.Selected : background;
        using (var brush = new SolidBrush(fill)) graphics.FillRectangle(brush, bounds);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        flags |= alignment == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter
            : alignment == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
        if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
        var textBounds = Rectangle.Inflate(bounds, -4, 0);
        SmoothText.DrawText(graphics, text, font, textBounds,
            !Enabled ? SystemColors.GrayText : highlight ? TrayMenuTheme.Text : foreground, flags);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            SetStyle(ControlStyles.ApplyThemingImplicitly, true);
            return base.CreateParams;
        }
    }

    public void RefreshNativeTheme() => RecreateHandle();
}

internal sealed class ThemedTextBox : TextBox, IThemedScrollingControl
{
    protected override CreateParams CreateParams
    {
        get
        {
            SetStyle(ControlStyles.ApplyThemingImplicitly, true);
            return base.CreateParams;
        }
    }

    public void RefreshNativeTheme() => RecreateHandle();
}

internal sealed class ThemedRichTextBox : RichTextBox, IThemedScrollingControl
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool SmoothTextRendering { get; init; }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        const int emSetTypographyOptions = 0x0400 + 202;
        const int advancedTypography = 1;
        const int disableCustomTextOutput = 4;
        var options = new IntPtr(advancedTypography | disableCustomTextOutput);
        var enabled = SmoothTextRendering ? new IntPtr(advancedTypography) : options;
        SendTypographyMessage(Handle, emSetTypographyOptions, enabled, options);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendTypographyMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    protected override CreateParams CreateParams
    {
        get
        {
            SetStyle(ControlStyles.ApplyThemingImplicitly, true);
            return base.CreateParams;
        }
    }

    public void RefreshNativeTheme() => RecreateHandle();
}

/// <summary>
/// Alternância de tema claro/escuro no formato de pílula (track arredondado + botão deslizante),
/// desenhada com os ícones Claro.svg (sol) e Escuro.svg (lua), no estilo dos previews aprovados.
/// No tema escuro a pílula mostra a lua visível à direita e o botão deslizante à esquerda;
/// no tema claro, mostra o sol à esquerda e o botão deslizante à direita.
/// </summary>
internal sealed class ThemeToggle : Control
{
    private bool _pointerOver;
    private bool _pressed;
    private bool _dark = true;
    private Bitmap? _sun;
    private Bitmap? _moon;

    public ThemeToggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.ApplyThemingImplicitly, false);
        Size = new Size(48, 28);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleName = "Alternar tema claro/escuro";
    }

    /// <summary>Verdadeiro quando o modo escuro está ativo.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool DarkMode
    {
        get => _dark;
        set
        {
            if (_dark == value) return;
            _dark = value;
            Invalidate();
        }
    }

    public event EventHandler? Toggled;

    private void Toggle()
    {
        _dark = !_dark;
        Invalidate();
        Toggled?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnClick(EventArgs e)
    {
        Toggle();
        base.OnClick(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Space or Keys.Enter || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            Toggle();
            e.SuppressKeyPress = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _pointerOver = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _pointerOver = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _pressed = e.Button == MouseButtons.Left;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        // Fundo igual à barra lateral, nos cantos da pílula.
        var sidebarBack = ThemeState.IsDark ? Color.FromArgb(28, 35, 47) : Color.White;
        using (var background = new SolidBrush(sidebarBack))
            graphics.FillRectangle(background, ClientRectangle);

        _sun ??= SvgIconLoader.Load("Claro.svg", 15, Color.White);
        _moon ??= SvgIconLoader.Load("Escuro.svg", 15, Color.White);

        var track = new Rectangle(0, 2, Width - 1, Height - 5);
        var radius = track.Height / 2f;
        using var trackPath = CreateRoundedPath(track, radius);
        var trackColor = _pressed
            ? Color.FromArgb(28, 56, 96)
            : _pointerOver ? Color.FromArgb(43, 80, 128) : Color.FromArgb(36, 65, 114);
        using (var brush = new SolidBrush(trackColor))
            graphics.FillPath(brush, trackPath);

        var iconY = track.Top + (track.Height - 15) / 2;
        graphics.DrawImage(_sun, track.Left + 6, iconY, 15, 15);
        graphics.DrawImage(_moon, track.Right - 6 - 15, iconY, 15, 15);

        const int knobDiameter = 18;
        var knobX = _dark ? track.Left + 3 : track.Right - 3 - knobDiameter;
        var knobY = track.Top + (track.Height - knobDiameter) / 2;
        using (var knobBrush = new SolidBrush(Color.FromArgb(226, 232, 240)))
            graphics.FillEllipse(knobBrush, knobX, knobY, knobDiameter, knobDiameter);
    }

    private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedPath(Rectangle bounds, float radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sun?.Dispose();
            _moon?.Dispose();
        }
        base.Dispose(disposing);
    }
}
