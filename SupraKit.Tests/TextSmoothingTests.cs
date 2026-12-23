using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class TextSmoothingTests
{
    [STATestMethod]
    public void FolderFilters_KeepClearTypeAndFitBesidePathAndSort()
    {
        foreach (var withSort in new[] { true, false })
        foreach (var scale in new[] { 1f, 1.25f, 1.5f })
        {
            using var row = new Panel { Size = new Size(620, withSort ? 36 : 28) };
            using var body = UiTypography.Body();
            using var font = new Font(body.FontFamily, body.Size * scale, body.Style);
            row.Font = font;
            NativeTextSmoothing.AttachTree(row);
            var path = new SmoothLabel { Dock = DockStyle.Fill, AutoEllipsis = true };
            var filter = MainForm.CreateFolderFilter();
            row.Controls.AddRange([path, filter]);
            if (withSort) row.Controls.Add(new ComboBox { Dock = DockStyle.Right, Width = 196 });
            row.CreateControl();
            var layoutScale = scale * row.DeviceDpi / 96f;
            row.Scale(new SizeF(layoutScale, layoutScale));
            row.PerformLayout();
            AssertSmooth(filter);
            Assert.IsTrue(row.ClientRectangle.Contains(filter.Bounds), $"{row.DeviceDpi} DPI x {scale}: {row.ClientRectangle}, {filter.Bounds}");
            Assert.IsTrue(path.Width > 0);
            foreach (Control other in row.Controls)
                if (other != filter) Assert.IsFalse(filter.Bounds.IntersectsWith(other.Bounds));
            Assert.IsTrue(TextRenderer.MeasureText(filter.PlaceholderText, filter.Font).Width <= filter.ClientSize.Width);
        }
    }

    [STATestMethod]
    public void TicketCard_KeepsHintClearOfTitleAndInputAtLargerFontSizes()
    {
        foreach (var factor in new[] { 1f, 1.25f, 1.5f })
        {
            using var card = new Panel { Width = 440 };
            using var titleFont = UiTypography.BodySemibold(12 * factor);
            using var hintFont = UiTypography.Body(9 * factor);
            var title = new SmoothLabel { Text = "Buscar chamado", Font = titleFont, AutoSize = true, Location = new Point(16, 12) };
            var hint = new SmoothLabel { Text = "Digite o número do chamado para buscar.", Font = hintFont, Location = new Point(16, 32) };
            var input = new TextBox { Location = new Point(16, 68) };
            var button = new RoundedButton { Text = "Buscar", Location = new Point(230, 68) };
            card.Controls.AddRange([title, hint, input, button]);
            TextLayout.TicketCard(card, title, hint, input, button);
            Assert.IsTrue(hint.Top > title.Bottom);
            Assert.IsTrue(input.Top > hint.Bottom);
            Assert.AreEqual(input.Top, button.Top);
            Assert.IsTrue(card.Height > button.Bottom);
        }
    }

    [STATestMethod]
    public void Lists_RenderSmoothTextInListAndDetailsViews()
    {
        foreach (var view in new[] { View.List, View.Details })
        {
            using var list = new ThemedListView { View = view, Size = new Size(700, 180),
                BackColor = Color.FromArgb(34, 42, 55), ForeColor = Color.White, FullRowSelect = true, HideSelection = false };
            using var font = UiTypography.Body(11);
            list.Font = font;
            list.Columns.Add("Nome", 230);
            list.Columns.Add("Caminho", 430);
            list.Items.Add(new ListViewItem(["ARACATUBA_34959", @"C:\Projetos\SIC\Desenvolvimento"]));
            list.Items.Add(new ListViewItem(["Configuração e ação", "SELECT * FROM ARQCAD"]));
            _ = list.Handle;
            using var image = new Bitmap(list.Width, list.Height);
            list.DrawToBitmap(image, list.ClientRectangle);
            Assert.IsTrue(list.OwnerDraw);
            Assert.IsTrue(list.Items[0].Bounds.Height >= font.Height);
            var output = Environment.GetEnvironmentVariable("SUPRAKIT_TEXT_PREVIEW");
            if (!string.IsNullOrEmpty(output)) image.Save(Path.Combine(output, $"list-{view}.png"));
        }
    }

    [STATestMethod]
    public void WrappedLabels_FitTheirTextAndLeaveSpaceForFields()
    {
        foreach (var size in new[] { 9f, 11.25f, 13.5f })
        {
            using var font = UiTypography.Body(size);
            using var label = new SmoothLabel { Text = "Script ao conectar (.bat/.cmd)", Font = font, Width = 205, AutoSize = false };
            TextLayout.FitHeight(label);
            Assert.IsTrue(label.Height >= label.GetPreferredSize(new Size(label.Width, 0)).Height);
            using var field = new TextBox();
            TextLayout.Below(field, label);
            Assert.IsTrue(field.Top > label.Bottom);
        }
    }

    [STATestMethod]
    public void Components_RenderAtCommonScales()
    {
        foreach (var scale in new[] { 1f, 1.25f, 1.5f })
        {
            using var panel = new Panel { Size = new Size(600, 330), BackColor = Color.FromArgb(34, 42, 55), ForeColor = Color.White };
            using var font = UiTypography.Body(10f);
            panel.Font = font;
            panel.Controls.Add(new SmoothLabel { Text = "Trocar base — Ação e configuração", AutoSize = true, Location = new Point(16, 12) });
            panel.Controls.Add(new PlainNavigationButton { Text = "Atualização de executáveis", Location = new Point(16, 50), Size = new Size(280, 36), BackColor = panel.BackColor, ForeColor = panel.ForeColor });
            panel.Controls.Add(new RoundedButton { Text = "Adicionar / atualizar", Location = new Point(310, 50), Size = new Size(230, 36), BackColor = Color.RoyalBlue, ForeColor = Color.White });
            panel.Controls.Add(new TextBox { Text = @"C:\Projetos\SIC\Desenvolvimento", Location = new Point(16, 105), Width = 524 });
            panel.Controls.Add(new ThemedCheckBox { Text = "Renomear com a versão", Location = new Point(16, 150), AutoSize = true });
            panel.Controls.Add(new ComboBox { Text = "Data de modificação", Location = new Point(310, 150), Width = 230 });
            var grid = new SmoothDataGridView { Location = new Point(16, 195), Size = new Size(524, 110), AllowUserToAddRows = false, RowHeadersVisible = false };
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Caminho de sincronização", Width = 300 });
            grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Ação", Text = "Procurar", UseColumnTextForButtonValue = true });
            grid.Rows.Add(@"C:\Bases\ARACATUBA_34959", "Procurar");
            panel.Controls.Add(grid);
            NativeTextSmoothing.AttachTree(panel);
            panel.Scale(new SizeF(scale, scale));
            using var image = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(image, panel.ClientRectangle);
            foreach (Control child in panel.Controls)
                Assert.IsTrue(panel.ClientRectangle.Contains(child.Bounds), child.GetType().Name);
            var output = Environment.GetEnvironmentVariable("SUPRAKIT_TEXT_PREVIEW");
            if (!string.IsNullOrEmpty(output)) image.Save(Path.Combine(output, $"text-{(int)(scale * 100)}.png"));
        }
    }

    [STATestMethod]
    public void NativeComponents_UseClearType()
    {
        Control[] components = [new TextBox(), new ListView(), new ListBox(), new ComboBox(), new CheckedListBox()];
        foreach (var component in components)
        {
            using (component)
            {
                NativeTextSmoothing.AttachTree(component);
                AssertSmooth(component);
            }
        }
    }

    [STATestMethod]
    public void RichEditor_PreservesFormattingAndUnicode()
    {
        using var editor = new RichTextBox { Size = new Size(400, 150), Text = "SELECT 'Ação, ç, ã' FROM EMPRESA" };
        editor.Select(0, 6);
        editor.SelectionColor = Color.Blue;
        var rtf = editor.Rtf;
        NativeTextSmoothing.AttachTree(editor);
        using var bitmap = new Bitmap(editor.Width, editor.Height);
        editor.DrawToBitmap(bitmap, editor.ClientRectangle);
        Assert.AreEqual(rtf, editor.Rtf);
        Assert.AreEqual("SELECT 'Ação, ç, ã' FROM EMPRESA", editor.Text);
    }

    [STATestMethod]
    public void Grid_RendersHeadersCellsAndButtons()
    {
        using var grid = new SmoothDataGridView { Size = new Size(500, 200), AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Caminho de sincronização", Width = 250 });
        grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Ação", Text = "Procurar", UseColumnTextForButtonValue = true });
        grid.Rows.Add(@"C:\Bases", "Procurar");
        grid.Columns[0].HeaderCell.SortGlyphDirection = SortOrder.Ascending;
        using var bitmap = new Bitmap(grid.Width, grid.Height);
        grid.DrawToBitmap(bitmap, grid.ClientRectangle);
        Assert.AreEqual(1, grid.Rows.Count);
        Assert.AreEqual(@"C:\Bases", grid.Rows[0].Cells[0].Value);
    }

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

    [STATestMethod]
    public void ThemedRichEditor_KeepsTypographyAndSyntaxColorsAfterHandleRecreation()
    {
        using var editor = new ThemedRichTextBox { Text = "SELECT 'ação'" };
        NativeTextSmoothing.AttachTree(editor);
        editor.Select(0, 6);
        editor.SelectionColor = Color.CornflowerBlue;
        var text = editor.Text;
        var font = editor.Font;
        for (var iteration = 0; iteration < 2; iteration++)
        {
            Assert.AreEqual(5L, SendMessage(editor.Handle, 0x0400 + 203, IntPtr.Zero, IntPtr.Zero).ToInt64() & 5);
            Assert.AreEqual(text, editor.Text);
            Assert.AreEqual(font, editor.Font);
            editor.Select(0, 6);
            Assert.AreEqual(Color.CornflowerBlue.ToArgb(), editor.SelectionColor.ToArgb());
            if (iteration == 0) editor.RefreshNativeTheme();
        }
    }

    [STATestMethod]
    public void SmoothSqlEditor_PreservesTypographyAndFormattingAfterThemeChange()
    {
        using var editor = new ThemedRichTextBox
        {
            SmoothTextRendering = true,
            Font = new Font("Consolas", 11f),
            Text = "SELECT 'ação' FROM EMPRESA; -- comentário"
        };
        NativeTextSmoothing.AttachTree(editor);
        editor.Select(0, 6);
        editor.SelectionColor = Color.CornflowerBlue;
        var rtf = editor.Rtf;
        for (var iteration = 0; iteration < 2; iteration++)
        {
            Assert.AreEqual(1L, SendMessage(editor.Handle, 0x0400 + 203, IntPtr.Zero, IntPtr.Zero).ToInt64() & 5);
            Assert.AreEqual(rtf, editor.Rtf);
            if (iteration == 0) editor.RefreshNativeTheme();
        }
    }

    internal static NativeTextSmoothing.LogFont AssertSmooth(Control control)
    {
        var font = SendMessage(control.Handle, 0x0031, IntPtr.Zero, IntPtr.Zero);
        Assert.AreNotEqual(IntPtr.Zero, font, control.GetType().Name);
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
