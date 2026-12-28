// Publisher: Abhiraj Singh
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Editor;
using GraphiteLauncher.Services;
using GraphiteLauncher.Models;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.Media.Control;
using PlaybackStatus = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
using static GraphiteLauncher.Bands.BandCommand;

namespace GraphiteLauncher.Bands;

internal sealed partial class MediaBand : IDisposable
{
    private readonly BandLayout _layout;
    private readonly ListItem _previous = Button("media.previous", "Previous track", "previous", () => Press(0xB1));
    private readonly ListItem _next = Button("media.next", "Next track", "next", () => Press(0xB0));
    private readonly ListItem _toggle;
    private readonly ListItem _track;
    private readonly ListItem _volume;
    private readonly Timer _timer;
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _observed;
    private readonly object _playbackLock = new();
    private bool _disposed;
    private readonly object _audioLock = new();
    private int _busy, _toggling, _pendingRefresh, _metadataDirty = 1;
    private long _nextMetadata;
    private readonly Timer _recheck;
    private int _rechecks;
    private bool? _playing;
    private (string Id, string Mark, bool Colour)? _source;
    private (string Id, string Title, string? Artist, string? Album, int Limit)? _lastMetadata;
    private long _nextVolume;
    private MediaSource? _playback;
    private string _volumeIcon = "volume";
    internal WrappedDockItem Band { get; }

    internal MediaBand()
    {
        _toggle = Button("media.toggle", "Play or pause", "play", () => _ = ToggleAsync());
        _track = Button("media.track", "Now playing", "music",
            () => MediaApp.Open(Volatile.Read(ref _playback)), "No media");
        _volume = Button("media.mute", "Graphite volume", "volume", () => QuickPanelWindow.Open(PanelKind.Audio, this));
        _volume.Subtitle = DockInteraction.VolumeHint;
        Band = new WrappedDockItem([_previous, _toggle, _next, _volume, _track], "org.graphite.launcher.media", "Graphite Launcher: Media player controls")
        { Icon = GraphiteIcons.For("graphite:music") };
        _layout = new BandLayout(Band, "media");
        _recheck = new Timer(_ => Recheck());
        _timer = new Timer(state => _ = RefreshAsync(), null, 300, 1250);
    }

    private bool? _colourMode;
    private bool _large;
    internal void Configure(ConfigurationStore store)
    {
        _layout.Apply(store.Media, store, target => target switch
        {
            "media.previous" => _previous, "media.next" => _next, "media.mute" => _volume,
            "media.track" => _track, "media.toggle" => _toggle, _ => throw new ArgumentException(target),
        });
        if (_colourMode == GraphiteIcons.Coloured && _large == DockPresentation.Current.DefaultSize) return;
        _large = DockPresentation.Current.DefaultSize;
        _colourMode = GraphiteIcons.Coloured;
        lock (_playbackLock)
        {
            _source = null;
            _lastMetadata = null;
        }
        _layout.Icon(_volume, GraphiteIcons.Control(_volumeIcon));
        _layout.Icon(_toggle, GraphiteIcons.Control(_playing == true ? "pause" : "play"));
        Volatile.Write(ref _metadataDirty, 1);
    }

    internal AudioEndpoint Adjust(bool toggle = false, int delta = 0)
    {
        lock (_audioLock)
        {
            var audio = AudioEndpoint.Read(toggle, delta);
            if (_volumeIcon != audio.Glyph)
            {
                _layout.Icon(_volume, GraphiteIcons.Control(audio.Glyph));
                _volumeIcon = audio.Glyph;
            }
            var subtitle = $"{DockInteraction.VolumeHint} · {(audio.Muted ? "Muted" : audio.Percent + "%")}";
            if (_volume.Subtitle != subtitle) _volume.Subtitle = subtitle;
            return audio;
        }
    }

    private async Task ToggleAsync()
    {
        if (Interlocked.Exchange(ref _toggling, 1) != 0) return;
        try
        {
            var session = _manager?.GetCurrentSession();
            if (session is null) { Press(0xB3); return; }
            var info = session.GetPlaybackInfo();
            // Ask for the intended state where possible. Never retry an
            // ambiguous transport failure with a second global toggle.
            if (info.PlaybackStatus == PlaybackStatus.Playing && info.Controls.IsPauseEnabled)
                await session.TryPauseAsync();
            else if (info.PlaybackStatus == PlaybackStatus.Paused && info.Controls.IsPlayEnabled)
                await session.TryPlayAsync();
            else if (!await session.TryTogglePlayPauseAsync() && _manager?.GetCurrentSession() == session)
                Press(0xB3);
        }
        catch (Exception) { /* A closing app can invalidate its session mid-request. */ }
        finally
        {
            Volatile.Write(ref _toggling, 0);
            ScheduleRecheck();
        }
    }

    // Some browser sessions notify just before the new playback state is
    // readable. Resample for a short burst independently of artwork and audio.
    private void ScheduleRecheck()
    {
        lock (_playbackLock)
        {
            if (_disposed) return;
            _rechecks = 4;
            _recheck.Change(35, Timeout.Infinite);
        }
    }

    private void Recheck()
    {
        lock (_playbackLock)
        {
            if (_disposed) return;
            try { Observe(_manager?.GetCurrentSession()); }
            catch (Exception) { /* Retry transient browser session changes. */ }
            if (--_rechecks > 0) _recheck.Change(100 * (4 - _rechecks), Timeout.Infinite);
        }
    }

    private void CurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        lock (_playbackLock)
        {
            if (_disposed || sender != _manager) return;
            try { Observe(sender.GetCurrentSession()); } catch (Exception) { }
        }
        ScheduleRecheck();
        _ = RefreshAsync();
    }

    private void PlaybackChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        try { UpdatePlayback(sender); } catch (Exception) { }
        ScheduleRecheck();
    }

    private void MetadataChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
    {
        lock (_playbackLock)
        {
            if (_disposed || sender != _observed) return;
            Volatile.Write(ref _metadataDirty, 1);
        }
        _ = Task.Run(RefreshAsync);
    }

    private void Observe(GlobalSystemMediaTransportControlsSession? session)
    {
        lock (_playbackLock)
        {
            if (_disposed) return;
            if (_observed != session)
            {
                if (_observed is not null)
                {
                    _observed.PlaybackInfoChanged -= PlaybackChanged;
                    _observed.MediaPropertiesChanged -= MetadataChanged;
                }
                _observed = session;
                _lastMetadata = null;
                Volatile.Write(ref _metadataDirty, 1);
                if (_observed is not null)
                {
                    _observed.PlaybackInfoChanged += PlaybackChanged;
                    _observed.MediaPropertiesChanged += MetadataChanged;
                }
            }
            UpdatePlayback(session);
        }
    }

    internal static bool IsPlaying(PlaybackStatus? status, bool? previous) => status switch
    {
        PlaybackStatus.Playing => true,
        PlaybackStatus.Changing or PlaybackStatus.Opened => previous ?? false,
        _ => false,
    };

    private void UpdatePlayback(GlobalSystemMediaTransportControlsSession? session)
    {
        lock (_playbackLock)
        {
            if (_disposed || session != _observed) return;
            var playing = IsPlaying(session?.GetPlaybackInfo()?.PlaybackStatus, _playing);
            if (_playing == playing) return;
            _layout.Icon(_toggle, GraphiteIcons.Control(playing ? "pause" : "play"));
            _playing = playing;
        }
    }

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            Volatile.Write(ref _pendingRefresh, 1);
            return;
        }
        try
        {
            // Metadata bursts should not reopen the Core Audio endpoint.
            if (Environment.TickCount64 >= _nextVolume)
            {
                _nextVolume = Environment.TickCount64 + 1000;
                try { Adjust(); }
                catch (Exception) { _volume.Subtitle = $"{DockInteraction.VolumeHint} \u00b7 No output"; }
            }
            if (_manager is null)
            {
                var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                lock (_playbackLock)
                {
                    if (_disposed) return;
                    _manager = manager;
                    manager.CurrentSessionChanged += CurrentSessionChanged;
                }
            }
            GlobalSystemMediaTransportControlsSession? session;
            lock (_playbackLock)
            {
                if (_disposed) return;
                session = _manager.GetCurrentSession();
                Observe(session);
            }
            // A failed title lookup must not tear down transport subscriptions.
            // Prefer media-change events; keep a slower fallback for providers
            // that omit them. Audio and playback still refresh independently.
            if (Interlocked.Exchange(ref _metadataDirty, 0) == 0 && Environment.TickCount64 < _nextMetadata) return;
            _nextMetadata = Environment.TickCount64 + 5000;
            GlobalSystemMediaTransportControlsSessionMediaProperties? metadata;
            try { metadata = session is null ? null : await session.TryGetMediaPropertiesAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3)); }
            catch (Exception) { _nextMetadata = Environment.TickCount64 + 1500; return; }
            lock (_playbackLock) { if (_disposed || session != _observed) return; }
            var title = string.IsNullOrWhiteSpace(metadata?.Title) ? "No media" : metadata.Title;
            var id = session?.SourceAppUserModelId ?? "";
            var limit = DockPresentation.Current.TrackLimit;
            var key = (id, title, metadata?.Artist, metadata?.AlbumTitle, limit);
            lock (_playbackLock)
            {
                if (_lastMetadata == key && _source?.Colour == GraphiteIcons.Coloured) return;
            }
            var source = MediaApp.Resolve(id, metadata?.Title ?? "", metadata?.Artist);
            var mark = Indicators.Media(source.Id, title, metadata?.AlbumTitle);
            var artKey = (source.Id, mark, GraphiteIcons.Coloured);
            lock (_playbackLock)
            {
                if (_disposed || session != _observed) return;
                var subtitle = string.IsNullOrWhiteSpace(metadata?.Artist) ? title : $"{title} - {metadata.Artist}";
                if (_track.Subtitle != subtitle) _track.Subtitle = subtitle;
                var display = title;
                if (title.Length > limit)
                {
                    var indices = StringInfo.ParseCombiningCharacters(title);
                    if (indices.Length > limit) display = title[..indices[limit - 1]] + "\u2026";
                }
                _layout.Value(_track, display);
                Volatile.Write(ref _playback, source.Id.Length == 0 ? null : source);
                _lastMetadata = key;
                if (_source == artKey) return;
            }
            var artwork = await MediaApp.IconAsync(source, mark);
            lock (_playbackLock)
            {
                if (_disposed || session != _observed || _lastMetadata != key || artKey.Coloured != GraphiteIcons.Coloured) return;
                _source = artKey;
            }
            _layout.Icon(_track, artwork);
        }
        catch (Exception)
        {
            lock (_playbackLock)
            {
                if (_manager is not null) _manager.CurrentSessionChanged -= CurrentSessionChanged;
                if (_observed is not null)
                {
                    _observed.PlaybackInfoChanged -= PlaybackChanged;
                    _observed.MediaPropertiesChanged -= MetadataChanged;
                }
                _manager = null;
                _observed = null;
                _lastMetadata = null;
                _source = null;
                Volatile.Write(ref _metadataDirty, 1);
                UpdatePlayback(null);
            }
            Volatile.Write(ref _playback, null);
            _track.Subtitle = "Media unavailable";
            _layout.Value(_track, _track.Subtitle);
            _layout.Icon(_track, GraphiteIcons.For("graphite:music"));
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
            if (!_disposed && Interlocked.Exchange(ref _pendingRefresh, 0) != 0) _ = Task.Run(RefreshAsync);
        }
    }

    public void Dispose()
    {
        _timer.Dispose();
        lock (_playbackLock)
        {
            _disposed = true;
            _recheck.Dispose();
            if (_manager is not null) _manager.CurrentSessionChanged -= CurrentSessionChanged;
            if (_observed is not null)
            {
                _observed.PlaybackInfoChanged -= PlaybackChanged;
                _observed.MediaPropertiesChanged -= MetadataChanged;
            }
        }
    }
}

