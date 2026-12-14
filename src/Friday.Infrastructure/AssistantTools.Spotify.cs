using Microsoft.Win32;

namespace Friday.Infrastructure;

/// <summary>"Spotify'da X çal": Spotify uygulamasında aramayı açar; ad yoksa Spotify'ı açıp kaldığı yerden çalar.</summary>
public sealed partial class AssistantTools
{
    private static async Task<string> PlaySpotifyAsync(string query, CancellationToken cancellationToken)
    {
        var song = query.Trim().Trim('"', '\'', '“', '”');
        bool installed;
        using (var key = Registry.ClassesRoot.OpenSubKey("spotify"))
        {
            installed = key is not null;
        }

        if (!installed)
        {
            // Uygulama yoksa bilinmeyen adres Windows'un "uygulama seç" penceresini açardı; tarayıcıdaki Spotify açılır.
            Launch(song.Length == 0 ? "https://open.spotify.com/" : "https://open.spotify.com/search/" + Uri.EscapeDataString(song));
            return song.Length == 0
                ? "Spotify uygulaması kurulu değil; Spotify'ı tarayıcıda açtım."
                : $"Spotify uygulaması kurulu değil; \"{song}\" için Spotify'ı tarayıcıda açtım.";
        }

        if (song.Length > 0)
        {
            Launch("spotify:search:" + Uri.EscapeDataString(song));
            return $"Spotify'da \"{song}\" aramasını açtım; çalmak için en üstteki sonuca basman yeterli.";
        }

        Launch("spotify:");
        var playing = false;
        try
        {
            playing = await NowPlaying.ResumeAppAsync("spotify", TimeSpan.FromSeconds(6), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.COMException or InvalidOperationException
            or UnauthorizedAccessException or TimeoutException)
        {
            playing = false;
        }

        return playing ? "Spotify'ı açtım, kaldığın yerden çalıyor." : "Spotify'ı açtım.";
    }
}
