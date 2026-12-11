using System.Text.Json;
using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class FolderShortcutTests
{
    [TestMethod]
    [DataRow(@"C:\Program Files\App\app.EXE", true)]
    [DataRow("  \"C:\\App\\app.exe\"  ", true)]
    [DataRow(@"C:\App\app.exe\data", false)]
    [DataRow(@"C:\App\start.bat", false)]
    [DataRow("", false)]
    public void ExecutablePaths_AreRecognized(string path, bool expected)
    {
        Assert.AreEqual(expected, FolderShortcut.IsExecutablePath(path));
    }

    [TestMethod]
    public void ExecutableShortcut_RoundtripsWithExistingSettingsFormat()
    {
        var shortcut = new FolderShortcut { Name = "Aplicativo", Path = @"C:\App\app.exe" };
        var restored = JsonSerializer.Deserialize<FolderShortcut>(JsonSerializer.Serialize(shortcut))!;

        Assert.IsTrue(restored.IsExecutable);
        Assert.AreEqual("Executável", restored.FilterLabel);
        Assert.AreEqual(shortcut.Path, restored.Path);
    }

    [TestMethod]
    public void FolderShortcut_PreservesFileFilter()
    {
        var shortcut = new FolderShortcut { Path = @"C:\App", ShowAllFiles = false, ShowExeFiles = true };

        Assert.IsFalse(shortcut.IsExecutable);
        Assert.AreEqual("Apenas .exe", shortcut.FilterLabel);
        Assert.IsTrue(shortcut.MatchesFile("app.exe"));
        Assert.IsFalse(shortcut.MatchesFile("data.txt"));
    }
}
