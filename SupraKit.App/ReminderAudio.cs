using Windows.Media.Core;
using Windows.Media.Playback;

namespace SupraKit.App;

internal sealed class ReminderAudio : IDisposable
{
    private MediaPlayer? _player;
    private MediaSource? _source;

    public static bool Available(string? path) =>
        !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path)
        && !path.StartsWith(@"\\") && File.Exists(path)
        && Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".wav" or ".m4a" or ".flac";

    public void Play(string path, bool loop, Action failed, Action? ended = null)
    {
        Dispose();
        try
        {
            var player = _player = new MediaPlayer { IsLoopingEnabled = loop };
            player.CommandManager.IsEnabled = false;
            if (!loop && ended != null) player.MediaEnded += (_, _) => ended();
            player.MediaFailed += (sender, _) =>
            {
                if (sender == _player) failed();
            };
            _source = MediaSource.CreateFromUri(new Uri(path));
            player.Source = _source;
            player.Play();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Lembrete", ex.Message, ex);
            Dispose();
            failed();
        }
    }

    public void Dispose()
    {
        var player = _player;
        _player = null;
        player?.Dispose();
        _source?.Dispose();
        _source = null;
    }
}
