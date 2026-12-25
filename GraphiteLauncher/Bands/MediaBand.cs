using System;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Threading.Tasks;
using GraphiteLauncher.Artwork;
using GraphiteLauncher.Services;
using GraphiteLauncher.Models;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.ApplicationModel;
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
    private readonly object _audioLock = new();
    private int _busy;
    private bool? _playing;
    private string _source = "";
    private string _volumeIcon = "volume";
    internal WrappedDockItem Band { get; }

    internal MediaBand()
    {
        _toggle = Button("media.toggle", "Play or pause", "play", () => Press(0xB3));
        _track = Button("media.track", "Now playing", "music", () => { }, "No media");
        ((BandCommand)_track.Command!).Message = () => _track.Subtitle;
        _volume = Button("media.mute", "Graphite volume", "volume", () => Adjust(toggle: true));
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

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) return;
        try
        {
            try { Adjust(); }
            catch (Exception) { _volume.Subtitle = $"{DockInteraction.VolumeHint} · No output"; }
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager.GetCurrentSession();
            var playing = session?.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if (_playing != playing)
            {
                _layout.Icon(_toggle, GraphiteIcons.For(playing ? "graphite:pause" : "graphite:play"));
                _playing = playing;
            }
            var metadata = session is null ? null : await session.TryGetMediaPropertiesAsync();
            var title = string.IsNullOrWhiteSpace(metadata?.Title) ? "No media" : metadata.Title;
            var id = session?.SourceAppUserModelId ?? "";
            var mark = Indicators.Media(id, title, metadata?.AlbumTitle);
            if (_source != id + "|" + mark)
            {
                _layout.Icon(_track, await SourceIconAsync(id, mark));
                _source = id + "|" + mark;
            }
            _track.Subtitle = string.IsNullOrWhiteSpace(metadata?.Artist) ? title : $"{title} — {metadata.Artist}";
            var indices = StringInfo.ParseCombiningCharacters(title);
            _layout.Value(_track, indices.Length > 24 ? title[..indices[23]] + "…" : title);
        }
        catch (Exception)
        {
            _manager = null;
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

    private static async Task<IconInfo> SourceIconAsync(string id, string mark)
    {
        if (mark.Length > 0) return GraphiteIcons.For("graphite:" + mark);
        if (id.Length > 0)
        {
            try
            {
                var app = AppInfo.GetFromAppUserModelId(id);
                var logo = app.DisplayInfo.GetLogo(new Windows.Foundation.Size(64, 64));
                using var raw = await logo.OpenReadAsync();
                using var data = raw.AsStreamForRead();
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = data;
                image.DecodePixelWidth = 96;
                image.DecodePixelHeight = 96;
                image.EndInit();
                image.Freeze();
                return DockIconFile.Create(image, "\uE8D6");
            }
            catch (Exception) { /* Desktop players can report an unregistered source ID. */ }
        }
        return GraphiteIcons.For("graphite:music");
    }

    public void Dispose() => _timer.Dispose();
}
