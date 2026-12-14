namespace SupraKit.App;

internal sealed class ResumableBaseCopy
{
    private readonly Dictionary<string, (long Length, DateTime Modified, long Offset)> _progress = new(StringComparer.OrdinalIgnoreCase);

    internal async Task CopyAsync(string source, string destination, CancellationToken token, Action<int> copied)
    {
        token.ThrowIfCancellationRequested();
        const int bufferSize = 1024 * 1024;
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var modified = File.GetLastWriteTimeUtc(source);
        var canResume = _progress.TryGetValue(source, out var previous)
            && previous.Length == input.Length && previous.Modified == modified
            && File.Exists(destination) && new FileInfo(destination).Length == previous.Offset;
        var offset = canResume ? previous.Offset : 0;
        if (canResume && offset == input.Length)
        {
            ReportExisting(offset, copied);
            return;
        }

        await using var output = new FileStream(destination, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, bufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        output.SetLength(offset);
        input.Position = output.Position = offset;
        _progress[source] = (input.Length, modified, offset);
        ReportExisting(offset, copied);
        var buffer = new byte[bufferSize];
        int read;
        while ((read = await input.ReadAsync(buffer, token)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), token);
            await output.FlushAsync(token);
            offset += read;
            _progress[source] = (input.Length, modified, offset);
            copied(read);
        }
    }

    private static void ReportExisting(long bytes, Action<int> copied)
    {
        while (bytes > 0)
        {
            var chunk = (int)Math.Min(bytes, int.MaxValue);
            copied(chunk);
            bytes -= chunk;
        }
    }
}
