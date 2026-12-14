using SupraKit.App;

namespace SupraKit.Tests;

[TestClass]
public sealed class ResumableBaseCopyTests
{
    [TestMethod]
    public async Task InterruptedCopyResumesAndPreservesContent()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(folder);
        try
        {
            var source = Path.Combine(folder, "source");
            var destination = Path.Combine(folder, "destination");
            var content = new byte[3 * 1024 * 1024 + 17];
            new Random(42).NextBytes(content);
            await File.WriteAllBytesAsync(source, content);
            var transfer = new ResumableBaseCopy();
            await Assert.ThrowsAsync<IOException>(() => transfer.CopyAsync(source, destination, CancellationToken.None,
                _ => throw new IOException("Connection lost")));
            Assert.AreEqual(1024 * 1024, new FileInfo(destination).Length);
            long reported = 0;
            await transfer.CopyAsync(source, destination, CancellationToken.None, bytes => reported += bytes);
            Assert.AreEqual(content.LongLength, reported);
            CollectionAssert.AreEqual(content, await File.ReadAllBytesAsync(destination));
            File.SetAttributes(destination, FileAttributes.ReadOnly);
            await transfer.CopyAsync(source, destination, CancellationToken.None, _ => { });
            File.SetAttributes(destination, FileAttributes.Normal);
        }
        finally
        {
            foreach (var file in Directory.GetFiles(folder)) File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(folder, true);
        }
    }
}
