namespace SupraKit.App;

internal static class DialogPositioning
{
    internal static void UseMouseMonitor(Form dialog)
    {
        dialog.StartPosition = FormStartPosition.Manual;
        CenterOnMouseMonitor(dialog);
        // Recalcula depois do layout e da escala de DPI, no momento de abrir.
        dialog.Load += (_, _) => CenterOnMouseMonitor(dialog);
    }

    private static void CenterOnMouseMonitor(Form dialog)
    {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        dialog.Location = new Point(
            area.Left + Math.Max(0, (area.Width - dialog.Width) / 2),
            area.Top + Math.Max(0, (area.Height - dialog.Height) / 2));
    }
}
