namespace SupraKit.App;

internal static class TextLayout
{
    internal static int Gap(Control control, int pixels) => Math.Max(1, (int)Math.Round(pixels * control.DeviceDpi / 96f));

    internal static void FitHeight(Label label)
    {
        label.Height = label.GetPreferredSize(new Size(Math.Max(1, label.Width), 0)).Height + Gap(label, 4);
    }

    internal static void Below(Control control, Control previous, int gap = 6)
    {
        control.Top = previous.Bottom + Gap(control, gap);
    }

    internal static void TicketCard(Panel card, Label title, Label hint, Control input, Control button)
    {
        var inset = Gap(card, 16);
        hint.Width = Math.Max(100, card.ClientSize.Width - inset * 2);
        Below(hint, title);
        FitHeight(hint);
        Below(input, hint, 10);
        button.Top = input.Top;
        card.Height = Math.Max(input.Bottom, button.Bottom) + inset;
    }
}
