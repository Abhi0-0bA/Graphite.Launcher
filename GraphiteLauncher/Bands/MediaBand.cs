using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.Media.Control;
using static GraphiteLauncher.Bands.BandCommand;

namespace GraphiteLauncher.Bands;

internal sealed partial class MediaBand : IDisposable
{
    private readonly ListItem _toggle;
    private readonly ListItem _track;
    private readonly Timer _timer;
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private int _busy;
    private bool? _playing;
    internal WrappedDockItem Band { get; }

    internal MediaBand()
    {
        _toggle = Button("media.toggle", "Play or pause", "\uE768", () => Press(0xB3));
        _track = Button("media.track", "Now playing", "\uE8D6", () => { }, "No media");
        ((BandCommand)_track.Command!).Message = () => _track.Subtitle;
        Band = new WrappedDockItem([
            Button("media.previous", "Previous track", "\uE892", () => Press(0xB1)),
            _toggle,
            Button("media.next", "Next track", "\uE893", () => Press(0xB0)),
            Button("media.quieter", "Volume down", "\uE738", () => Press(0xAE)),
            Button("media.mute", "Mute or unmute", "\uE767", () => Press(0xAD)),
            Button("media.louder", "Volume up", "\uE710", () => Press(0xAF)),
            _track
        ], "org.graphite.launcher.media", "Graphite Launcher: Media player controls")
        { Icon = new IconInfo("\uE8D6") };
        _timer = new Timer(state => _ = RefreshAsync(), null, 0, 3000);
    }



    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0) return;
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager.GetCurrentSession();
            var playing = session?.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if (_playing != playing)
            {
                _toggle.Icon = new IconInfo(playing ? "\uE769" : "\uE768");
                _playing = playing;
            }
            var metadata = session is null ? null : await session.TryGetMediaPropertiesAsync();
            var title = string.IsNullOrWhiteSpace(metadata?.Title) ? "No media" : metadata.Title;
            _track.Subtitle = string.IsNullOrWhiteSpace(metadata?.Artist) ? title : $"{title} — {metadata.Artist}";
            var indices = System.Globalization.StringInfo.ParseCombiningCharacters(title);
            _track.Title = indices.Length > 24 ? title[..indices[23]] + "…" : title;
        }
        catch (Exception) { _manager = null; _track.Title = _track.Subtitle = "Media unavailable"; }
        finally { Volatile.Write(ref _busy, 0); }
    }

    public void Dispose() => _timer.Dispose();
}
