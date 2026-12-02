using System.IO;
using VinsorIsland.Core.Abstractions;
using VinsorIsland.Core.Diagnostics;
using VinsorIsland.Core.Models;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace VinsorIsland.Services.Media;

/// <summary>
/// Real Windows media integration through Global System Media Transport Controls (GSMTC).
/// Works with Spotify, browsers (Chrome, Edge, Firefox), Windows Media Player and any
/// app that publishes a system media session.
/// </summary>
public sealed class MediaService : IMediaService
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private MediaInfo? _current;
    private IReadOnlyList<MediaInfo> _sessions = Array.Empty<MediaInfo>();
    private CancellationTokenSource? _cts;
    private bool _disposed;
    private bool _initialized;
    private string _artworkCacheKey = "";
    private byte[]? _artworkCache;

    public bool IsAvailable { get; private set; }
    public string PreferredAppId { get; set; } = "";

    public MediaInfo? Current
    {
        get { lock (_gate) return _current; }
    }

    public IReadOnlyList<MediaInfo> Sessions
    {
        get { lock (_gate) return _sessions; }
    }

    public event EventHandler<MediaInfo?>? MediaChanged;
    public event EventHandler? SessionsChanged;

    public async Task InitializeAsync()
    {
        if (_disposed || _initialized) return;
        _initialized = true;
        _cts = new CancellationTokenSource();

        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.SessionsChanged += OnSessionsChanged;
            IsAvailable = true;
            AppLog.Info("GSMTC media session manager initialized.");
            await SelectDefaultSessionAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            AppLog.Warn($"GSMTC unavailable: {ex.Message}");
        }
    }

    private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, object args)
    {
        _ = SafeRebuildAsync();
    }

    private async Task SafeRebuildAsync()
    {
        try
        {
            await RebuildSessionsAsync(true).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Media sessions refresh failed: {ex.Message}");
        }
    }

    private async Task SelectDefaultSessionAsync()
    {
        await RebuildSessionsAsync(true).ConfigureAwait(false);
    }

    private async Task RebuildSessionsAsync(bool pickSession)
    {
        if (_disposed || _manager == null) return;

        GlobalSystemMediaTransportControlsSession? chosen = null;
        var infos = new List<MediaInfo>();
        var sessions = _manager.GetSessions();

        var preferred = PreferredAppId;
        var currentSession = _manager.GetCurrentSession();

        GlobalSystemMediaTransportControlsSession? preferredMatch = null;
        foreach (var s in sessions)
        {
            try
            {
                var info = await BuildInfoAsync(s, loadArtwork: false).ConfigureAwait(false);
                if (info != null) infos.Add(info);
                if (!string.IsNullOrEmpty(preferred) &&
                    string.Equals(GetAppId(s), preferred, StringComparison.OrdinalIgnoreCase))
                {
                    preferredMatch = s;
                }
            }
            catch
            {
                // A session can disappear while enumerating.
            }
        }

        chosen = preferredMatch
                 ?? currentSession
                 ?? sessions.FirstOrDefault(s => IsPlayingSafe(s))
                 ?? sessions.FirstOrDefault();

        lock (_gate)
        {
            _sessions = infos;
        }
        SessionsChanged?.Invoke(this, EventArgs.Empty);

        if (!pickSession) return;
        if (chosen == null)
        {
            DetachSession();
            Publish(null);
            return;
        }

        if (!ReferenceEquals(chosen, _session))
        {
            AttachSession(chosen);
        }

        await RefreshCurrentAsync().ConfigureAwait(false);
    }

    private static bool IsPlayingSafe(GlobalSystemMediaTransportControlsSession session)
    {
        try
        {
            return session.GetPlaybackInfo().PlaybackStatus ==
                   GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }
        catch
        {
            return false;
        }
    }

    private static string GetAppId(GlobalSystemMediaTransportControlsSession session)
    {
        try { return session.SourceAppUserModelId ?? ""; }
        catch { return ""; }
    }

    private void AttachSession(GlobalSystemMediaTransportControlsSession session)
    {
        DetachSession();
        _session = session;
        try
        {
            _session.MediaPropertiesChanged += OnSessionChanged;
            _session.PlaybackInfoChanged += OnSessionChanged;
            _session.TimelinePropertiesChanged += OnSessionChanged;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Could not subscribe to media session: {ex.Message}");
        }
    }

    private void DetachSession()
    {
        if (_session == null) return;
        try
        {
            _session.MediaPropertiesChanged -= OnSessionChanged;
            _session.PlaybackInfoChanged -= OnSessionChanged;
            _session.TimelinePropertiesChanged -= OnSessionChanged;
        }
        catch
        {
        }
        _session = null;
    }

    private void OnSessionChanged(GlobalSystemMediaTransportControlsSession sender, object args)
    {
        _ = RefreshCurrentAsync();
    }

    private async Task RefreshCurrentAsync()
    {
        var session = _session;
        if (session == null || _disposed)
        {
            Publish(null);
            return;
        }

        await _refreshLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!ReferenceEquals(session, _session) || _disposed) return;
            var info = await BuildInfoAsync(session, loadArtwork: true).ConfigureAwait(false);
            if (info != null) Publish(info);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Media refresh failed: {ex.Message}");
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task<MediaInfo?> BuildInfoAsync(GlobalSystemMediaTransportControlsSession session, bool loadArtwork)
    {
        GlobalSystemMediaTransportControlsSessionMediaProperties? props = null;
        try
        {
            props = await session.TryGetMediaPropertiesAsync().AsTask().ConfigureAwait(false);
        }
        catch
        {
        }

        var playback = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
        var canPlay = true;
        var canNext = true;
        var canPrev = true;
        try
        {
            var pb = session.GetPlaybackInfo();
            playback = pb.PlaybackStatus;
            canPlay = pb.Controls.IsPlayPauseToggleEnabled || pb.Controls.IsPlayEnabled || pb.Controls.IsPauseEnabled;
            canNext = pb.Controls.IsNextEnabled;
            canPrev = pb.Controls.IsPreviousEnabled;
        }
        catch
        {
        }

        var position = TimeSpan.Zero;
        var duration = TimeSpan.Zero;
        try
        {
            var timeline = session.GetTimelineProperties();
            position = timeline.Position;
            duration = timeline.EndTime - timeline.StartTime;
        }
        catch
        {
        }

        var appId = GetAppId(session);
        var title = props?.Title ?? "";
        var trackKey = $"{appId}|{title}|{props?.Artist}";

        byte[]? artwork = null;
        if (loadArtwork)
        {
            lock (_gate)
            {
                if (trackKey == _artworkCacheKey) artwork = _artworkCache;
            }

            if (artwork == null && props?.Thumbnail != null)
            {
                artwork = await TryReadThumbnailAsync(props.Thumbnail).ConfigureAwait(false);
                lock (_gate)
                {
                    _artworkCacheKey = trackKey;
                    _artworkCache = artwork;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(title) && session == null) return null;

        return new MediaInfo
        {
            Title = string.IsNullOrWhiteSpace(title) ? "Unknown track" : title,
            Artist = props?.Artist ?? "",
            Album = props?.AlbumTitle ?? "",
            AppName = FriendlyAppName(appId),
            AppId = appId,
            IsPlaying = playback == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
            CanPlayPause = canPlay,
            CanNext = canNext,
            CanPrevious = canPrev,
            Artwork = artwork,
            Position = position,
            Duration = duration
        };
    }

    private static async Task<byte[]?> TryReadThumbnailAsync(IRandomAccessStreamReference reference)
    {
        try
        {
            using var stream = await reference.OpenReadAsync().AsTask().ConfigureAwait(false);
            var size = stream.Size;
            if (size is 0 or > 8_000_000) return null;

            using var reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync((uint)size).AsTask().ConfigureAwait(false);
            var bytes = new byte[(int)size];
            reader.ReadBytes(bytes);
            return bytes;
        }
        catch
        {
            return null;
        }
    }

    private void Publish(MediaInfo? info)
    {
        lock (_gate)
        {
            if (Equals(_current, info)) return;
            _current = info;
        }
        MediaChanged?.Invoke(this, info);
    }

    public async Task PlayPauseAsync()
    {
        try
        {
            var session = _session;
            if (session == null) return;
            await session.TryTogglePlayPauseAsync().AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Play/pause failed: {ex.Message}");
        }
    }

    public async Task NextAsync()
    {
        try
        {
            var session = _session;
            if (session == null) return;
            await session.TrySkipNextAsync().AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Skip next failed: {ex.Message}");
        }
    }

    public async Task PreviousAsync()
    {
        try
        {
            var session = _session;
            if (session == null) return;
            await session.TrySkipPreviousAsync().AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Skip previous failed: {ex.Message}");
        }
    }

    public async Task CycleSessionAsync()
    {
        if (_manager == null) return;
        try
        {
            var sessions = _manager.GetSessions();
            if (sessions.Count <= 1) return;

            var current = _session;
            var index = -1;
            for (var i = 0; i < sessions.Count; i++)
            {
                if (ReferenceEquals(sessions[i], current))
                {
                    index = i;
                    break;
                }
            }

            var next = sessions[(index + 1) % sessions.Count];
            var appId = GetAppId(next);
            if (!string.IsNullOrEmpty(appId)) PreferredAppId = appId;
            AttachSession(next);
            await RefreshCurrentAsync().ConfigureAwait(false);
            await RebuildSessionsAsync(false).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Media session switch failed: {ex.Message}");
        }
    }

    public static string FriendlyAppName(string appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return "Media";
        var id = appId.ToLowerInvariant();
        if (id.Contains("spotify")) return "Spotify";
        if (id.Contains("chrome")) return "Chrome";
        if (id.Contains("msedge") || id.Contains("edge")) return "Edge";
        if (id.Contains("firefox")) return "Firefox";
        if (id.Contains("wmplayer") || id.Contains("windows media")) return "Media Player";
        if (id.Contains("zune") || id.Contains("music.ui")) return "Groove";
        if (id.Contains("vlc")) return "VLC";
        if (id.Contains("foobar")) return "foobar2000";
        if (id.Contains("tidal")) return "TIDAL";
        if (id.Contains("deezer")) return "Deezer";
        if (id.Contains("amazon")) return "Amazon Music";
        if (id.Contains("spotify")) return "Spotify";

        try
        {
            var name = appId.Split('!').LastOrDefault() ?? appId;
            if (name.Contains('\\')) name = name[(name.LastIndexOf('\\') + 1)..];
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
            return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name[1..] : "Media";
        }
        catch
        {
            return "Media";
        }
    }

    public void Dispose()
    {
        _disposed = true;
        try
        {
            _cts?.Cancel();
            _cts?.Dispose();
            if (_manager != null) _manager.SessionsChanged -= OnSessionsChanged;
            DetachSession();
        }
        catch
        {
        }
        _refreshLock.Dispose();
    }
}
