namespace SupraKit.App;

/// <summary>Paleta do menu de contexto da bandeja, acompanhando o tema do aplicativo.</summary>
internal static class TrayMenuTheme
{
    public static Color Background => ThemeState.IsDark ? Color.FromArgb(34, 42, 55) : Color.White;
    public static Color Text => ThemeState.IsDark ? Color.FromArgb(232, 237, 245) : Color.FromArgb(29, 42, 61);
    public static Color Border => ThemeState.IsDark ? Color.FromArgb(57, 68, 84) : Color.FromArgb(208, 217, 230);
    public static Color Selected => ThemeState.IsDark ? Color.FromArgb(48, 67, 94) : Color.FromArgb(231, 240, 255);
    public static Color InputBackground => ThemeState.IsDark ? Color.FromArgb(43, 53, 69) : Color.FromArgb(249, 251, 254);
    public static Color InputForeground => ThemeState.IsDark ? Color.FromArgb(220, 229, 242) : Color.FromArgb(29, 42, 61);
}

/// <summary>Renderer do menu da bandeja: além da paleta do aplicativo, garante que a seta de submenu seja desenhada sempre com a mesma cor do texto do item (e não com SystemColors.ControlText, que fica invisível no tema escuro).</summary>
internal sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
{
    public TrayMenuRenderer() : base(new TrayMenuColorTable())
    {
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        // O menu principal da bandeja (sem margem de ícones) desenha os ícones à esquerda,
        // na mesma grade das linhas de entrada. Os submenus usam ShowImageMargin=true — aí o
        // próprio Windows Forms pinta o ícone, e este override não desenha de novo.
        var item = e.Item;
        var menuPaintsImage = item?.Owner is ToolStripDropDownMenu dropDown && dropDown.ShowImageMargin;
        if (item is { Image: not null } && e.TextDirection == ToolStripTextDirection.Horizontal && !menuPaintsImage)
        {
            var previousMode = e.Graphics.InterpolationMode;
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            // 258 (host item?) vs 250 (itens de texto): grade única em x absoluto 260/288
            e.Graphics.DrawImage(item.Image, new Rectangle(10, (item.Height - 16) / 2, 16, 16));
            e.Graphics.InterpolationMode = previousMode;

            var rect = e.TextRectangle;
            e = new ToolStripItemTextRenderEventArgs(e.Graphics, item, e.Text,
                new Rectangle(rect.X + 30, rect.Y, Math.Max(0, rect.Width - 30), rect.Height),
                e.TextColor, e.TextFont, e.TextFormat);
        }
        if (e.TextDirection == ToolStripTextDirection.Horizontal && e.TextFont is not null)
            SmoothText.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.TextColor, e.TextFormat);
        else
            base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        if (e.Item is not null)
            e.ArrowColor = e.Item.Enabled
                ? e.Item.ForeColor
                : Color.FromArgb(128, e.Item.ForeColor);
        base.OnRenderArrow(e);
    }
}

/// <summary>Item de submenu do menu da bandeja: sempre reconhecido como submenu para pintar a seta "›", mesmo antes de o DropDown ser populado (o Windows Forms só pinta a seta quando HasDropDownItems é verdadeiro — ou seja, após a primeira abertura, quando os itens já existem).</summary>
internal sealed class SubmenuMenuItem : ToolStripMenuItem
{
    public SubmenuMenuItem(string text) : base(text)
    {
    }

    public override bool HasDropDownItems => true;
}

/// <summary>Submenu da bandeja com margem de ícones ligada (o ToolStripDropDown automático não pinta imagens; o ContextMenuStrip, que é um ToolStripDropDownMenu, pinta). Altura limitada a ~20 itens; o excedente usa a rolagem nativa do Windows Forms (setas do topo/rodapé ou roda do mouse).</summary>
internal sealed class TrayDropDownMenu : ContextMenuStrip
{
    private const int MaxVisibleItems = 20;

    public TrayDropDownMenu()
    {
        ShowImageMargin = true;
        ShowCheckMargin = false;
        Renderer = new TrayMenuRenderer();
        ImageScalingSize = new Size(16, 16); // nunca esticar acima de 16x16, mesmo em telas com escala (DPI)
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var size = base.GetPreferredSize(proposedSize);
        var itemHeight = Items.Count > 0 ? Items[0].GetPreferredSize(Size.Empty).Height : 22;
        var cap = Math.Max(140, itemHeight * MaxVisibleItems + 3);
        if (size.Height > cap) size = new Size(size.Width, cap);
        return size;
    }
}

/// <summary>Tabela de cores do ProfessionalColorTable limitada à paleta do aplicativo (claro/escuro).</summary>
internal sealed class TrayMenuColorTable : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => TrayMenuTheme.Background;
    public override Color ToolStripBorder => TrayMenuTheme.Border;
    public override Color MenuBorder => TrayMenuTheme.Border;
    public override Color MenuItemBorder => TrayMenuTheme.Border;
    public override Color MenuItemSelected => TrayMenuTheme.Selected;
    public override Color MenuItemSelectedGradientBegin => TrayMenuTheme.Selected;
    public override Color MenuItemSelectedGradientEnd => TrayMenuTheme.Selected;
    public override Color MenuItemPressedGradientBegin => TrayMenuTheme.Selected;
    public override Color MenuItemPressedGradientMiddle => TrayMenuTheme.Selected;
    public override Color MenuItemPressedGradientEnd => TrayMenuTheme.Selected;
    public override Color CheckBackground => TrayMenuTheme.Selected;
    public override Color CheckSelectedBackground => TrayMenuTheme.Selected;
    public override Color CheckPressedBackground => TrayMenuTheme.Selected;
    public override Color SeparatorDark => TrayMenuTheme.Border;
    public override Color SeparatorLight => TrayMenuTheme.Border;
    public override Color ImageMarginGradientBegin => TrayMenuTheme.Background;
    public override Color ImageMarginGradientMiddle => TrayMenuTheme.Background;
    public override Color ImageMarginGradientEnd => TrayMenuTheme.Background;
    public override Color ImageMarginRevealedGradientBegin => TrayMenuTheme.Background;
    public override Color ImageMarginRevealedGradientEnd => TrayMenuTheme.Background;
    public override Color OverflowButtonGradientBegin => TrayMenuTheme.Background;
    public override Color OverflowButtonGradientMiddle => TrayMenuTheme.Background;
    public override Color OverflowButtonGradientEnd => TrayMenuTheme.Background;
    public override Color StatusStripGradientBegin => TrayMenuTheme.Background;
    public override Color StatusStripGradientEnd => TrayMenuTheme.Background;
    public override Color ToolStripPanelGradientBegin => TrayMenuTheme.Background;
    public override Color ToolStripPanelGradientEnd => TrayMenuTheme.Background;
    public override Color GripDark => TrayMenuTheme.Background;
    public override Color GripLight => TrayMenuTheme.Background;
}
