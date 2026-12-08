using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace WinIsland.UI.Services;

public enum PlaybackState { None, Playing, Paused, Stopped }

public class MediaInfo
{
    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Album { get; set; } = "";
    public PlaybackState State { get; set; } = PlaybackState.None;
    public byte[]? ThumbnailBytes { get; set; }
    public string SourceApp { get; set; } = "";
    public bool IsSpotify { get; set; }
    public bool IsYouTube { get; set; }
}

/// <summary>
/// Wraps Windows SMTC (System Media Transport Controls) for detecting
/// currently playing media, extracting thumbnails, detecting source (Spotify/YouTube),
/// and controlling playback.
/// </summary>
public class MediaService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;

    public event Action<MediaInfo>? OnMediaChanged;

    public async Task<bool> InitializeAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;
            AttachSession(_manager.GetCurrentSession());
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void OnCurrentSessionChanged(
        GlobalSystemMediaTransportControlsSessionManager sender,
        CurrentSessionChangedEventArgs args)
    {
        AttachSession(sender.GetCurrentSession());
    }

    private void AttachSession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_session != null)
        {
            _session.MediaPropertiesChanged -= OnPropsChanged;
            _session.PlaybackInfoChanged -= OnPlaybackChanged;
        }

        _session = session;

        if (_session != null)
        {
            _session.MediaPropertiesChanged += OnPropsChanged;
            _session.PlaybackInfoChanged += OnPlaybackChanged;
            _ = PushUpdate();
        }
        else
        {
            OnMediaChanged?.Invoke(new MediaInfo());
        }
    }

    private async void OnPropsChanged(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs a)
        => await PushUpdate();

    private async void OnPlaybackChanged(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs a)
        => await PushUpdate();

    private async Task PushUpdate()
    {
        if (_session == null) return;
        try
        {
            var props = await _session.TryGetMediaPropertiesAsync();
            var pb = _session.GetPlaybackInfo();

            var state = pb.PlaybackStatus switch
            {
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => PlaybackState.Playing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => PlaybackState.Paused,
                _ => PlaybackState.Stopped,
            };

            string sourceApp = _session.SourceAppUserModelId ?? "";
            string title = props.Title ?? "";
            string artist = props.Artist ?? "";

            bool isSpotify = sourceApp.Contains("Spotify", StringComparison.OrdinalIgnoreCase);
            bool isYouTube = sourceApp.Contains("Chrome", StringComparison.OrdinalIgnoreCase) ||
                             sourceApp.Contains("Edge", StringComparison.OrdinalIgnoreCase) ||
                             sourceApp.Contains("Brave", StringComparison.OrdinalIgnoreCase) ||
                             title.Contains("YouTube", StringComparison.OrdinalIgnoreCase) ||
                             artist.Contains("YouTube", StringComparison.OrdinalIgnoreCase);

            // Default to Spotify if neither is explicitly matched but media is playing
            if (!isSpotify && !isYouTube && !string.IsNullOrEmpty(title))
            {
                isSpotify = true;
            }

            byte[]? thumbBytes = null;
            if (props.Thumbnail != null)
            {
                try
                {
                    using var stream = await props.Thumbnail.OpenReadAsync();
                    if (stream.Size > 0)
                    {
                        using var reader = new DataReader(stream.GetInputStreamAt(0));
                        await reader.LoadAsync((uint)stream.Size);
                        thumbBytes = new byte[stream.Size];
                        reader.ReadBytes(thumbBytes);
                    }
                }
                catch { }
            }

            OnMediaChanged?.Invoke(new MediaInfo
            {
                Title = title,
                Artist = artist,
                Album = props.AlbumTitle ?? "",
                State = state,
                ThumbnailBytes = thumbBytes,
                SourceApp = sourceApp,
                IsSpotify = isSpotify,
                IsYouTube = isYouTube
            });
        }
        catch { }
    }

    public async Task PlayPauseAsync()
    {
        if (_session != null) await _session.TryTogglePlayPauseAsync();
    }

    public async Task NextAsync()
    {
        if (_session != null) await _session.TrySkipNextAsync();
    }

    public async Task PreviousAsync()
    {
        if (_session != null) await _session.TrySkipPreviousAsync();
    }

    public void FocusOrLaunchPlayer(bool isYouTube)
    {
        try
        {
            if (isYouTube)
            {
                Process.Start(new ProcessStartInfo("https://music.youtube.com") { UseShellExecute = true });
            }
            else
            {
                Process.Start(new ProcessStartInfo("spotify:") { UseShellExecute = true });
            }
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo(isYouTube ? "https://youtube.com" : "https://open.spotify.com") { UseShellExecute = true });
            }
            catch { }
        }
    }

    public void Dispose()
    {
        if (_session != null)
        {
            _session.MediaPropertiesChanged -= OnPropsChanged;
            _session.PlaybackInfoChanged -= OnPlaybackChanged;
        }
    }
}
