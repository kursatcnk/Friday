using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// "Telefona gönder": bir dosya, bağlantı ya da metin için ev ağında tek kullanımlık bir adres açar
/// (http://192.168.1.20:8766/al/&lt;anahtar&gt;). Adres 10 dakika geçerlidir, birkaç kez açılabilir, yalnızca ev ağındaki
/// cihazlara cevap verir. Bulut yoktur: telefon dosyayı doğrudan bu bilgisayardan indirir. Açık paylaşım kalmayınca
/// dinleyici kapanır.
/// </summary>
public sealed class PhoneShare : IDisposable
{
    public const int DefaultPort = 8766;

    private sealed record Item(ShareKind Kind, string Value, string Label, DateTime Expires, int Left);

    private readonly Dictionary<string, Item> _items = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _connections = new(6, 6);
    private readonly Func<DateTime> _clock;
    private readonly int _port;
    private readonly IPAddress _bind;
    private TcpListener? _listener;
    private CancellationTokenSource? _stop;
    private Timer? _sweep;

    /// <param name="bind">Varsayılan bütün ağ kartları; testlerde yalnızca 127.0.0.1.</param>
    public PhoneShare(int port = DefaultPort, IPAddress? bind = null, Func<DateTime>? clock = null)
    {
        _port = port;
        _bind = bind ?? IPAddress.Any;
        _clock = clock ?? (() => DateTime.Now);
    }

    /// <summary>Bir şey indirildi ya da açıldı (etiket); App bildirimi için.</summary>
    public event EventHandler<string>? Delivered;

    public int Port => _listener?.LocalEndpoint is IPEndPoint endpoint ? endpoint.Port : _port;

    public bool IsListening => _listener is not null;

    /// <summary>Bu bilgisayarın ev ağındaki IPv4 adresleri (Wi-Fi ya da kablo).</summary>
    public static IReadOnlyList<IPAddress> LocalAddresses() =>
    [
        .. NetworkInterface.GetAllNetworkInterfaces()
            .Where(card => card.OperationalStatus == OperationalStatus.Up && card.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .OrderBy(card => card.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1)
            .SelectMany(card => card.GetIPProperties().UnicastAddresses)
            .Select(address => address.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork && PhoneShareText.IsPrivate(address) && !IPAddress.IsLoopback(address)
                              && address.GetAddressBytes()[0] != 169)
            .Distinct()
    ];

    /// <summary>
    /// Paylaşımı kaydeder ve (kapalıysa) dinleyiciyi açar. Telefonun açacağı adresi döndürür; bilgisayar bir ev ağına bağlı
    /// değilse null.
    /// </summary>
    public PhoneShareOffer? Share(ShareKind kind, string value, string label, IPAddress? address = null)
    {
        var host = address ?? (LocalAddresses() is { Count: > 0 } found ? found[0] : null);
        if (host is null)
        {
            return null;
        }

        var token = PhoneShareText.NewToken();
        var expires = _clock() + PhoneShareText.Life;
        lock (_gate)
        {
            _items[token] = new Item(kind, value, label, expires, kind == ShareKind.File ? PhoneShareText.FileDownloads : PhoneShareText.PageViews);
        }

        StartListening();
        return new PhoneShareOffer(PhoneShareText.Url(host.ToString(), Port, token), kind, label, expires);
    }

    /// <summary>Bütün paylaşımları iptal eder, dinleyiciyi kapatır.</summary>
    public void CancelAll()
    {
        lock (_gate)
        {
            _items.Clear();
        }

        StopListening();
    }

    public int Active
    {
        get
        {
            lock (_gate)
            {
                var now = _clock();
                return _items.Values.Count(item => item.Expires > now && item.Left > 0);
            }
        }
    }

    /// <summary>Gelen isteğe karşılık gelen paylaşım; anahtar yanlışsa, süresi geçmişse ya da hakkı bittiyse null. Bir hakkı düşer.</summary>
    internal (ShareKind Kind, string Value, string Label)? Take(string path, IPAddress client)
    {
        if (!PhoneShareText.IsPrivate(client) || PhoneShareText.TokenOf(path) is not { } token)
        {
            return null;
        }

        lock (_gate)
        {
            if (!_items.TryGetValue(token, out var item) || item.Expires <= _clock() || item.Left <= 0)
            {
                _items.Remove(token);
                return null;
            }

            _items[token] = item with { Left = item.Left - 1 };
            return (item.Kind, item.Value, item.Label);
        }
    }

    private void StartListening()
    {
        if (_listener is not null)
        {
            return;
        }

        _stop = new CancellationTokenSource();
        var listener = new TcpListener(_bind, _port);
        listener.Start();
        _listener = listener;
        _ = AcceptAsync(listener, _stop.Token);
        _sweep ??= new Timer(_ => Sweep(), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
        FridayLog.Info($"Telefona gönder: port {Port} açıldı");
    }

    /// <summary>Süresi geçenler silinir; hiç paylaşım kalmadıysa dinleyici kapanır.</summary>
    internal void Sweep()
    {
        bool empty;
        lock (_gate)
        {
            var now = _clock();
            foreach (var token in _items.Where(pair => pair.Value.Expires <= now || pair.Value.Left <= 0).Select(pair => pair.Key).ToList())
            {
                _items.Remove(token);
            }

            empty = _items.Count == 0;
        }

        if (empty)
        {
            StopListening();
        }
    }

    private void StopListening()
    {
        _sweep?.Dispose();
        _sweep = null;
        _stop?.Cancel();
        _listener?.Stop();
        if (_listener is not null)
        {
            FridayLog.Info("Telefona gönder: port kapandı");
        }

        _listener = null;
        _stop?.Dispose();
        _stop = null;
    }

    private async Task AcceptAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            if (!_connections.Wait(0, CancellationToken.None))
            {
                client.Dispose();
                continue;
            }

            _ = ServeAsync(client, cancellationToken);
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            try
            {
                if (client.Client.RemoteEndPoint is not IPEndPoint { Address: var remote } || !PhoneShareText.IsPrivate(remote))
                {
                    return;
                }

                var stream = client.GetStream();
                using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                reading.CancelAfter(TimeSpan.FromSeconds(10));
                var (method, path) = await ReadRequestLineAsync(stream, reading.Token).ConfigureAwait(false);
                if (method is not ("GET" or "HEAD"))
                {
                    await WriteAsync(stream, "405 Method Not Allowed", "text/plain", [], cancellationToken).ConfigureAwait(false);
                    return;
                }

                // Telefon tarayıcısının simge isteği bir hakkı yemesin.
                if (path is "/favicon.ico" or "/robots.txt" || method == "HEAD")
                {
                    await WriteAsync(stream, "404 Not Found", "text/plain", [], cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (Take(path, remote) is not { } item)
                {
                    await WriteAsync(stream, "404 Not Found", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(PhoneShareText.GonePage), cancellationToken).ConfigureAwait(false);
                    return;
                }

                switch (item.Kind)
                {
                    case ShareKind.Link:
                        var header = $"HTTP/1.1 302 Found\r\nLocation: {item.Value}\r\nContent-Length: 0\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n";
                        await stream.WriteAsync(Encoding.ASCII.GetBytes(header), cancellationToken).ConfigureAwait(false);
                        break;
                    case ShareKind.Text:
                        await WriteAsync(stream, "200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(PhoneShareText.TextPage(item.Value)), cancellationToken).ConfigureAwait(false);
                        break;
                    default:
                        await SendFileAsync(stream, item.Value, cancellationToken).ConfigureAwait(false);
                        break;
                }

                Delivered?.Invoke(this, item.Label);
            }
            catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException or UnauthorizedAccessException)
            {
                FridayLog.Warn($"Telefona gönderme isteği yarıda kaldı: {exception.Message}");
            }
            finally
            {
                _connections.Release();
            }
        }
    }

    private static async Task SendFileAsync(NetworkStream stream, string path, CancellationToken cancellationToken)
    {
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 81920, useAsync: true);
        var name = Path.GetFileName(path);
        var header = $"HTTP/1.1 200 OK\r\nContent-Type: {PhoneShareText.ContentType(name)}\r\nContent-Length: {file.Length}\r\n" +
                     $"Content-Disposition: {PhoneShareText.ContentDisposition(name)}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(header), cancellationToken).ConfigureAwait(false);
        await file.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(string Method, string Path)> ReadRequestLineAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        var filled = 0;
        while (buffer.AsSpan(0, filled).IndexOf("\r\n\r\n"u8) < 0)
        {
            if (filled == buffer.Length)
            {
                throw new IOException("İstek çok büyük.");
            }

            var read = await stream.ReadAsync(buffer.AsMemory(filled), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new IOException("Bağlantı kapandı.");
            }

            filled += read;
        }

        var first = Encoding.ASCII.GetString(buffer, 0, buffer.AsSpan(0, filled).IndexOf("\r\n"u8)).Split(' ');
        return (first[0], first.Length > 1 ? first[1].Split('?')[0] : "/");
    }

    private static async Task WriteAsync(NetworkStream stream, string status, string type, byte[] body, CancellationToken cancellationToken)
    {
        var header = $"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(header), cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        StopListening();
        _connections.Dispose();
    }
}
