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
    private int _busy;
    private bool? _playing;
    private string _source = "";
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
        _timer = new Timer(state => _ = RefreshAsync(), null, 0, 1500);
    }

    internal void Configure(ConfigurationStore store) => _layout.Apply(store.Media, store, target => target switch
    {
        "media.previous" => _previous, "media.next" => _next, "media.mute" => _volume,
        "media.track" => _track, "media.toggle" => _toggle, _ => throw new ArgumentException(target),
    });

    internal AudioEndpoint Adjust(bool toggle = false, int delta = 0)
    {
        lock (_audioLock)
        {
            var audio = AudioEndpoint.Read(toggle, delta);
            if (_volumeIcon != audio.Glyph)
            {
                _layout.Icon(_volume, GraphiteIcons.For("graphite:" + audio.Glyph));
                _volumeIcon = audio.Glyph;
            }
            _volume.Subtitle = $"{DockInteraction.VolumeHint} · {(audio.Muted ? "Muted" : audio.Percent + "%")}";
            return audio;
        }
    }

    private async Task ToggleAsync()
    {
        try
        {
            var session = _manager?.GetCurrentSession();
            if (session is null || !await session.TryTogglePlayPauseAsync()) Press(0xB3);
            UpdatePlayback(session);
        }
        catch (Exception) { try { Press(0xB3); } catch (Exception) { } }
    }

    private void CurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        try { Observe(sender.GetCurrentSession()); } catch (Exception) { }
        _ = RefreshAsync();
    }

    private void PlaybackChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        try { UpdatePlayback(sender); } catch (Exception) { }
    }

    private void Observe(GlobalSystemMediaTransportControlsSession? session)
    {
        lock (_playbackLock)
        {
            if (_disposed) return;
            if (_observed != session)
            {
                if (_observed is not null) _observed.PlaybackInfoChanged -= PlaybackChanged;
                _observed = session;
                if (_observed is not null) _observed.PlaybackInfoChanged += PlaybackChanged;
            }
            UpdatePlayback(session);
        }
    }

    private void UpdatePlayback(GlobalSystemMediaTransportControlsSession? session)
    {
        lock (_playbackLock)
        {
            if (_disposed || session != _observed) return;
            var playing = session?.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if (_playing == playing) return;
            _layout.Icon(_toggle, GraphiteIcons.For(playing ? "graphite:pause" : "graphite:play"));
            _playing = playing;
        }
    }

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) return;
        try
        {
            try { Adjust(); }
            catch (Exception) { _volume.Subtitle = $"{DockInteraction.VolumeHint} · No output"; }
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
            var session = _manager.GetCurrentSession();
            Observe(session);
            var metadata = session is null ? null : await session.TryGetMediaPropertiesAsync();
            var title = string.IsNullOrWhiteSpace(metadata?.Title) ? "No media" : metadata.Title;
            var id = session?.SourceAppUserModelId ?? "";
            var source = new MediaSource(id, metadata?.Title ?? "");
            var mark = Indicators.Media(id, title, metadata?.AlbumTitle);
            if (_source != id + "|" + mark)
            {
                _layout.Icon(_track, await MediaApp.IconAsync(source, mark));
                _source = id + "|" + mark;
            }
            _track.Subtitle = string.IsNullOrWhiteSpace(metadata?.Artist) ? title : $"{title} — {metadata.Artist}";
            var indices = StringInfo.ParseCombiningCharacters(title);
            _layout.Value(_track, indices.Length > 24 ? title[..indices[23]] + "…" : title);
            Volatile.Write(ref _playback, id.Length == 0 ? null : source);
        }
        catch (Exception)
        {
            lock (_playbackLock)
            {
                if (_manager is not null) _manager.CurrentSessionChanged -= CurrentSessionChanged;
                if (_observed is not null) _observed.PlaybackInfoChanged -= PlaybackChanged;
                _manager = null;
                _observed = null;
            }
            Volatile.Write(ref _playback, null);
            _track.Subtitle = "Media unavailable";
            _layout.Value(_track, _track.Subtitle);
            if (_source.Length != 0)
            {
                _layout.Icon(_track, GraphiteIcons.For("graphite:music"));
                _source = "";
            }
        }
        finally { Volatile.Write(ref _busy, 0); }
    }

    public void Dispose()
    {
        _timer.Dispose();
        lock (_playbackLock)
        {
            _disposed = true;
            if (_manager is not null) _manager.CurrentSessionChanged -= CurrentSessionChanged;
            if (_observed is not null) _observed.PlaybackInfoChanged -= PlaybackChanged;
        }
    }
}

