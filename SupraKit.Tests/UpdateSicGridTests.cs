using System.Windows.Forms;
using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class UpdateSicGridTests
{
    [STATestMethod]
    public void SelectedCellCopiesOnlyItsValueAndKeepsChangesPendingUntilConfirmed()
    {
        using var grid = MainForm.CreateUpdateSicGrid();
        grid.CreateControl();
        grid.Rows.Add("origem", "", "1.0");
        grid.CurrentCell = grid.Rows[0].Cells["Version"];
        Assert.AreEqual("1.0", grid.GetClipboardContent()!.GetText());
        Assert.AreEqual(DataGridViewEditMode.EditOnKeystrokeOrF2, grid.EditMode);

        Assert.IsTrue(grid.BeginEdit(true));
        ((TextBox)grid.EditingControl!).Text = "2.0";
        Assert.IsTrue(grid.CancelEdit());
        Assert.AreEqual("1.0", grid.CurrentCell.Value);

        Assert.IsTrue(grid.BeginEdit(true));
        ((TextBox)grid.EditingControl!).Text = "3.0";
        Assert.IsTrue(grid.EndEdit());
        Assert.AreEqual("3.0", grid.CurrentCell.Value);
    }
}
