namespace SupraKit.App;

internal sealed class SmoothDataGridView : DataGridView
{
    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e);
        if (e.Handled || e.ColumnIndex < 0 || e.Graphics is null || e.CellStyle is null
            || (e.RowIndex >= 0 && Columns[e.ColumnIndex] is not DataGridViewTextBoxColumn)) return;

        e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
        var bounds = Rectangle.Inflate(e.CellBounds, -4, -2);
        var padding = e.CellStyle.Padding;
        bounds = new Rectangle(bounds.X + padding.Left, bounds.Y + padding.Top,
            Math.Max(0, bounds.Width - padding.Horizontal), Math.Max(0, bounds.Height - padding.Vertical));
        var selected = (e.State & DataGridViewElementStates.Selected) != 0;
        var color = selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        var alignment = e.CellStyle.Alignment;
        flags |= alignment is DataGridViewContentAlignment.TopCenter or DataGridViewContentAlignment.MiddleCenter or DataGridViewContentAlignment.BottomCenter
            ? TextFormatFlags.HorizontalCenter : alignment is DataGridViewContentAlignment.TopRight or DataGridViewContentAlignment.MiddleRight or DataGridViewContentAlignment.BottomRight
            ? TextFormatFlags.Right : TextFormatFlags.Left;
        flags |= alignment is DataGridViewContentAlignment.TopLeft or DataGridViewContentAlignment.TopCenter or DataGridViewContentAlignment.TopRight
            ? TextFormatFlags.Top : alignment is DataGridViewContentAlignment.BottomLeft or DataGridViewContentAlignment.BottomCenter or DataGridViewContentAlignment.BottomRight
            ? TextFormatFlags.Bottom : TextFormatFlags.VerticalCenter;
        if (e.CellStyle.WrapMode == DataGridViewTriState.True) flags |= TextFormatFlags.WordBreak;
        if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
        var sort = Columns[e.ColumnIndex].HeaderCell.SortGlyphDirection;
        if (!string.IsNullOrEmpty(e.ErrorText)) bounds.Width = Math.Max(0, bounds.Width - 18);
        if (e.RowIndex == -1 && sort != SortOrder.None)
        {
            bounds.Width = Math.Max(0, bounds.Width - 14);
            var x = e.CellBounds.Right - 12;
            var y = e.CellBounds.Top + e.CellBounds.Height / 2;
            var direction = sort == SortOrder.Ascending ? 1 : -1;
            using var brush = new SolidBrush(color);
            e.Graphics.FillPolygon(brush, [new Point(x, y - 3 * direction), new Point(x - 4, y + 3 * direction), new Point(x + 4, y + 3 * direction)]);
        }
        SmoothText.DrawText(e.Graphics, Convert.ToString(e.FormattedValue), e.CellStyle.Font ?? Font, bounds, color, flags);
        e.Handled = true;
    }
}
