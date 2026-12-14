using Windows.Media.Control;

namespace Friday.Infrastructure;

/// <summary>Windows'un medya oturumlarından (Spotify, tarayıcıdaki YouTube…) o an çalanı okur.</summary>
public static class NowPlaying
{
    /// <summary>Çalan parçanın adı ve sanatçısı; çalan bir şey yoksa null.</summary>
    public static async Task<(string Title, string Artist)?> CurrentAsync()
    {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        if (manager.GetCurrentSession() is not { } session)
        {
            return null;
        }

        var properties = await session.TryGetMediaPropertiesAsync();
        return string.IsNullOrWhiteSpace(properties.Title) ? null : (properties.Title.Trim(), properties.Artist?.Trim() ?? "");
    }

    /// <summary>
    /// Çalan şarkıyı ya da videoyu istenen saniyeye sarar: önce şu anki medya oturumu (Spotify, tarayıcı…; "bu şarkıyı"
    /// denince kastedilen o), yoksa çalan ya da açık bir tarayıcı oturumu. Sarılamadıysa (açık medya yok, uygulama sarmayı
    /// desteklemiyor) false.
    /// </summary>
    public static async Task<bool> SeekBrowserAsync(TimeSpan position)
    {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        var sessions = manager.GetSessions().Where(session => IsBrowser(session.SourceAppUserModelId)).ToList();
        var current = manager.GetCurrentSession();
        var session = (current is not null && current.GetPlaybackInfo().Controls.IsPlaybackPositionEnabled ? current : null)
            ?? sessions.FirstOrDefault(candidate => candidate.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            ?? sessions.FirstOrDefault();
        if (session is null || !session.GetPlaybackInfo().Controls.IsPlaybackPositionEnabled)
        {
            return false;
        }

        if (!await session.TryChangePlaybackPositionAsync(position.Ticks).AsTask().WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false))
        {
            return false;
        }

        if (session.GetPlaybackInfo().PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
        {
            await session.TryPlayAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>
    /// Bir uygulamanın (Spotify…) medya oturumu belirene kadar bekler ve çalmıyorsa çalmaya başlatır. Oturum süre içinde
    /// belirmezse ya da çalma reddedilirse false.
    /// </summary>
    public static async Task<bool> ResumeAppAsync(string app, TimeSpan wait, CancellationToken cancellationToken)
    {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false);
        var deadline = DateTime.UtcNow + wait;
        while (true)
        {
            var session = manager.GetSessions().FirstOrDefault(candidate => candidate.SourceAppUserModelId.Contains(app, StringComparison.OrdinalIgnoreCase));
            if (session is not null)
            {
                if (session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    return true;
                }

                return await session.TryPlayAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false);
            }

            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            await Task.Delay(400, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Medya oturumu bir tarayıcıya mı ait (Chrome, Edge, Firefox, Brave, Opera, Vivaldi).</summary>
    public static bool IsBrowser(string? appId)
    {
        var id = (appId ?? "").Split('!')[0].Split('\\').Last().Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
        return id.Length > 0 && (Browsers.Any(name => id.Contains(name, StringComparison.OrdinalIgnoreCase))
            || id.Equals("308046B0AF4A39CB", StringComparison.OrdinalIgnoreCase));
    }

    private static readonly string[] Browsers = ["chrome", "msedge", "firefox", "brave", "opera", "vivaldi"];

    public static async Task<string> DescribeAsync()
    {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var session = manager.GetCurrentSession();
        if (session is null)
        {
            return "Şu an çalan bir şey yok.";
        }

        var properties = await session.TryGetMediaPropertiesAsync();
        var playback = session.GetPlaybackInfo();
        var state = playback.PlaybackStatus switch
        {
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => "çalıyor",
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => "duraklatılmış",
            _ => "durmuş"
        };
        var source = session.SourceAppUserModelId.Split('!')[0].Split('\\').Last().Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
        var artist = string.IsNullOrWhiteSpace(properties.Artist) ? "" : $", sanatçı: {properties.Artist}";
        var album = string.IsNullOrWhiteSpace(properties.AlbumTitle) ? "" : $", albüm: {properties.AlbumTitle}";
        return $"{source} üzerinde {state}: \"{properties.Title}\"{artist}{album}.";
    }
}
