using Windows.Media.Control;

namespace OverPane;

/// <summary>Wraps the Windows system media transport controls (SMTC).</summary>
public sealed class MediaService
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;

    public async Task InitializeAsync()
    {
        try { _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); }
        catch { }
    }

    private GlobalSystemMediaTransportControlsSession? Session
    {
        get
        {
            try { return _manager?.GetCurrentSession(); }
            catch { return null; }
        }
    }

    public async Task<string> GetNowPlayingAsync()
    {
        try
        {
            var s = Session;
            if (s is null) return "Nothing is playing";
            var p = await s.TryGetMediaPropertiesAsync();
            var artist = string.IsNullOrWhiteSpace(p.Artist) ? s.SourceAppUserModelId : p.Artist;
            return string.IsNullOrWhiteSpace(p.Title) ? artist : $"{p.Title}  —  {artist}";
        }
        catch { return "Nothing is playing"; }
    }

    public async Task TogglePlayAsync()
    {
        try { var s = Session; if (s is not null) await s.TryTogglePlayPauseAsync(); } catch { }
    }

    public async Task NextAsync()
    {
        try { var s = Session; if (s is not null) await s.TrySkipNextAsync(); } catch { }
    }

    public async Task PrevAsync()
    {
        try { var s = Session; if (s is not null) await s.TrySkipPreviousAsync(); } catch { }
    }
}
