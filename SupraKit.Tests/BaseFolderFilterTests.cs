using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class BaseFolderFilterTests
{
    [TestMethod]
    public void FilterMatchesOnlyFolderNameAndPreservesOrder()
    {
        string[] paths = [@"C:\Bases\Loja_34442", @"C:\Bases\34442", @"C:\Bases\Teste"];
        CollectionAssert.AreEqual(paths[..2], MainForm.FilterFolders(paths, " 444 ").ToArray());
        CollectionAssert.AreEqual(paths[..1], MainForm.FilterFolders(paths, "OJA").ToArray());
        CollectionAssert.AreEqual(paths, MainForm.FilterFolders(paths, "").ToArray());
        Assert.IsFalse(MainForm.FilterFolders(paths, "Bases").Any());
    }

    [TestMethod]
    public void RegistryRequiresExactPath()
    {
        const string active = @"C:\Bases\34442";
        Assert.IsTrue(MainForm.BaseMatchesRegistry(@"c:\bases\34442\", active));
        Assert.IsFalse(MainForm.BaseMatchesRegistry(@"C:\Bases\Loja_34442", active));
        Assert.IsFalse(MainForm.BaseMatchesRegistry(@"C:\Outra\34442", active));
    }
}
