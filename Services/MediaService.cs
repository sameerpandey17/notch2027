using System.IO;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace Notch2027.Services;

public record MediaState(
    bool HasSession,
    bool IsPlaying,
    string Title,
    string Artist,
    string SourceApp,
    BitmapImage? Thumbnail);

public class MediaService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _currentSession;

    public MediaState CurrentState { get; private set; } =
        new(false, false, "Nothing playing", "Play music or video on your PC", "", null);

    public event Action<MediaState>? StateChanged;

    public async Task InitializeAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;
            AttachSession(_manager.GetCurrentSession());
            await RefreshAsync();
        }
        catch
        {
            // Media session API unavailable
        }
    }

    private void OnCurrentSessionChanged(
        GlobalSystemMediaTransportControlsSessionManager sender,
        CurrentSessionChangedEventArgs args)
    {
        AttachSession(sender.GetCurrentSession());
        _ = RefreshAsync();
    }

    private void AttachSession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_currentSession != null)
        {
            _currentSession.MediaPropertiesChanged -= OnSessionChanged;
            _currentSession.PlaybackInfoChanged -= OnPlaybackChanged;
        }

        _currentSession = session;

        if (_currentSession != null)
        {
            _currentSession.MediaPropertiesChanged += OnSessionChanged;
            _currentSession.PlaybackInfoChanged += OnPlaybackChanged;
        }
    }

    private void OnSessionChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
        => _ = RefreshAsync();

    private void OnPlaybackChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
        => _ = RefreshAsync();

    public async Task RefreshAsync()
    {
        if (_currentSession == null)
        {
            UpdateState(new MediaState(false, false, "Nothing playing", "Spotify, YouTube, or any media app", "", null));
            return;
        }

        try
        {
            var props = await _currentSession.TryGetMediaPropertiesAsync();
            var playback = _currentSession.GetPlaybackInfo();
            bool isPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            BitmapImage? thumb = null;
            if (props.Thumbnail != null)
            {
                try
                {
                    using var winrtStream = await props.Thumbnail.OpenReadAsync();
                    using var mem = new MemoryStream();
                    await winrtStream.AsStreamForRead().CopyToAsync(mem);
                    mem.Position = 0;

                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 96; // Keep RAM tiny!
                    bmp.StreamSource = mem;
                    bmp.EndInit();
                    bmp.Freeze();
                    thumb = bmp;
                }
                catch
                {
                    // Ignore thumbnail decode issues
                }
            }

            var source = FormatAppName(_currentSession.SourceAppUserModelId);
            var title = string.IsNullOrWhiteSpace(props.Title) ? "Unknown Track" : props.Title;
            var artist = string.IsNullOrWhiteSpace(props.Artist) ? source : props.Artist;

            UpdateState(new MediaState(true, isPlaying, title, artist, source, thumb));
        }
        catch
        {
            UpdateState(new MediaState(false, false, "Nothing playing", "Spotify, YouTube, or any media app", "", null));
        }
    }

    private static string FormatAppName(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return "Media";
        var lower = appId.ToLowerInvariant();
        if (lower.Contains("spotify")) return "Spotify";
        if (lower.Contains("chrome")) return "Chrome";
        if (lower.Contains("msedge") || lower.Contains("edge")) return "Edge";
        if (lower.Contains("firefox")) return "Firefox";
        if (lower.Contains("vlc")) return "VLC";
        if (lower.Contains("applemusic")) return "Apple Music";
        var exe = Path.GetFileNameWithoutExtension(appId);
        return string.IsNullOrWhiteSpace(exe) ? "Media" : exe;
    }

    private void UpdateState(MediaState state)
    {
        CurrentState = state;
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => StateChanged?.Invoke(state));
    }

    public async Task TogglePlayPauseAsync()
    {
        if (_currentSession != null)
            await _currentSession.TryTogglePlayPauseAsync();
    }

    public async Task NextAsync()
    {
        if (_currentSession != null)
            await _currentSession.TrySkipNextAsync();
    }

    public async Task PreviousAsync()
    {
        if (_currentSession != null)
            await _currentSession.TrySkipPreviousAsync();
    }

    public void Dispose()
    {
        if (_manager != null)
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
        AttachSession(null);
    }
}
