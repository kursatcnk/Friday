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

    private sealed record Item(ShareKind Kind, string Value, string Label, DateTime Expires, int Left, long BytesLeft = 0, long MaxFile = 0);

    private readonly Dictionary<string, Item> _items = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _connections = new(6, 6);
    private readonly Func<DateTime> _clock;
    private readonly int _port;
    private readonly IPAddress _bind;
    private readonly long _maxUpload;
    private TcpListener? _listener;
    private CancellationTokenSource? _stop;
    private Timer? _sweep;

    /// <param name="bind">Varsayılan bütün ağ kartları; testlerde yalnızca 127.0.0.1.</param>
    /// <param name="maxUpload">Telefondan gelen tek dosyanın üst sınırı (testlerde küçük).</param>
    public PhoneShare(int port = DefaultPort, IPAddress? bind = null, Func<DateTime>? clock = null, long maxUpload = PhoneShareText.MaxUploadBytes)
    {
        _port = port;
        _maxUpload = maxUpload;
        _bind = bind ?? IPAddress.Any;
        _clock = clock ?? (() => DateTime.Now);
    }

    /// <summary>Bir şey indirildi ya da açıldı (etiket); App bildirimi için.</summary>
    public event EventHandler<string>? Delivered;

    /// <summary>Telefondan bir dosya geldi ve diske yazıldı.</summary>
    public event EventHandler<PhoneUpload>? Received;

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
    public PhoneShareOffer? Share(ShareKind kind, string value, string label, IPAddress? address = null, TimeSpan? life = null, long? maxFile = null)
    {
        var host = address ?? (LocalAddresses() is { Count: > 0 } found ? found[0] : null);
        if (host is null)
        {
            return null;
        }

        var token = PhoneShareText.NewToken();
        var expires = _clock() + (life ?? PhoneShareText.Life);
        lock (_gate)
        {
            _items[token] = kind switch
            {
                ShareKind.File => new Item(kind, value, label, expires, PhoneShareText.FileDownloads),
                ShareKind.Upload => new Item(kind, value, label, expires, PhoneShareText.MaxUploadFiles, PhoneShareText.MaxUploadTotal, maxFile ?? _maxUpload),
                _ => new Item(kind, value, label, expires, PhoneShareText.PageViews)
            };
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

            // Yükleme sayfasını açmak hak yemez; haklar gelen dosyalarla düşer.
            if (item.Kind != ShareKind.Upload)
            {
                _items[token] = item with { Left = item.Left - 1 };
            }

            return (item.Kind, item.Value, item.Label);
        }
    }

    /// <summary>
    /// Gelecek dosya için yer ayırır: anahtar geçerliyse ve sınırlar elveriyorsa hedef klasör, yoksa HTTP durumu (404 süresi
    /// geçmiş, 413 çok büyük ya da sınır doldu). Bir dosya hakkı ve boyutu kadar bayt düşer; olmazsa Refund geri verir.
    /// </summary>
    internal (string? Folder, string Status) ReserveUpload(string path, IPAddress client, long size)
    {
        if (!PhoneShareText.IsPrivate(client) || PhoneShareText.UploadTokenOf(path) is not { } token)
        {
            return (null, "404 Not Found");
        }

        lock (_gate)
        {
            if (!_items.TryGetValue(token, out var item) || item.Kind != ShareKind.Upload || item.Expires <= _clock())
            {
                return (null, "404 Not Found");
            }

            if (size <= 0 || size > (item.MaxFile > 0 ? item.MaxFile : _maxUpload) || item.Left <= 0 || size > item.BytesLeft)
            {
                return (null, "413 Content Too Large");
            }

            _items[token] = item with { Left = item.Left - 1, BytesLeft = item.BytesLeft - size };
            return (item.Value, "200 OK");
        }
    }

    private void Refund(string path, long size)
    {
        if (PhoneShareText.UploadTokenOf(path) is not { } token)
        {
            return;
        }

        lock (_gate)
        {
            if (_items.TryGetValue(token, out var item))
            {
                _items[token] = item with { Left = item.Left + 1, BytesLeft = item.BytesLeft + size };
            }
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
        _sweep ??= new Timer(_ => FridayLog.Guard("Telefon paylaşımı", Sweep), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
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
                var head = await ReadHeadAsync(stream, reading.Token).ConfigureAwait(false);
                var (method, path) = (head.Method, head.Path);
                if (method == "POST" && PhoneShareText.UploadTokenOf(path) is not null)
                {
                    await ReceiveAsync(stream, head, remote, cancellationToken).ConfigureAwait(false);
                    return;
                }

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
                    case ShareKind.Upload:
                        await WriteAsync(stream, "200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(PhoneShareText.UploadPage), cancellationToken).ConfigureAwait(false);
                        return;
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

    /// <summary>İsteğin başı: yöntem, yol, başlıklar ve başlıklarla birlikte okunmuş gövde baytları.</summary>
    private sealed record Head(string Method, string Path, Dictionary<string, string> Headers, byte[] Buffer, int BodyStart, int Filled);

    private static async Task<Head> ReadHeadAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[16384];
        var filled = 0;
        int end;
        while ((end = buffer.AsSpan(0, filled).IndexOf("\r\n\r\n"u8)) < 0)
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

        var lines = Encoding.ASCII.GetString(buffer, 0, end).Split("\r\n");
        var first = lines[0].Split(' ');
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon > 0)
            {
                headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
            }
        }

        return new Head(first[0], first.Length > 1 ? first[1].Split('?')[0] : "/", headers, buffer, end + 4, filled);
    }

    /// <summary>
    /// Telefondan gelen dosyayı doğrudan diske yazar: önce gizli bir ".part" dosyasına, tamamı gelince güvenli ve benzersiz
    /// bir ada taşınır, "internetten geldi" işareti konur. Yarıda kalırsa yarım dosya silinir, hak geri verilir.
    /// </summary>
    private async Task ReceiveAsync(NetworkStream stream, Head head, IPAddress remote, CancellationToken cancellationToken)
    {
        if (!head.Headers.TryGetValue("content-length", out var lengthText) || !long.TryParse(lengthText, out var size) || size <= 0)
        {
            await WriteAsync(stream, "411 Length Required", "text/plain", [], cancellationToken).ConfigureAwait(false);
            return;
        }

        var (folder, status) = ReserveUpload(head.Path, remote, size);
        if (folder is null)
        {
            // Gelen gövdenin bir kısmı okunmadan bağlantı kapanırsa telefon cevabı değil "bağlantı koptu"yu görür.
            await DrainAsync(stream, Math.Min(size, 256 * 1024) - (head.Filled - head.BodyStart), cancellationToken).ConfigureAwait(false);
            await WriteAsync(stream, status, "text/plain", [], cancellationToken).ConfigureAwait(false);
            return;
        }

        var said = head.Headers.TryGetValue("x-dosya-adi", out var encoded) ? Uri.UnescapeDataString(encoded) : "";
        var name = PhoneShareText.SafeFileName(said, _clock());
        string? part = null;
        try
        {
            Directory.CreateDirectory(folder);
            part = Path.Combine(folder, $".{Guid.NewGuid():N}.part");
            await using (var file = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                File.SetAttributes(part, FileAttributes.Hidden);
                var received = (long)Math.Min(size, head.Filled - head.BodyStart);
                await file.WriteAsync(head.Buffer.AsMemory(head.BodyStart, (int)received), cancellationToken).ConfigureAwait(false);
                var buffer = new byte[81920];
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                while (received < size)
                {
                    // Wi-Fi'da büyük bir video dakikalar sürebilir; yalnızca 30 saniye hiç veri gelmezse vazgeçilir.
                    idle.CancelAfter(TimeSpan.FromSeconds(30));
                    var read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, size - received)), idle.Token).ConfigureAwait(false);
                    if (read == 0)
                    {
                        throw new IOException("Telefon gönderimi yarıda kesti.");
                    }

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    received += read;
                }
            }

            File.SetAttributes(part, FileAttributes.Normal);
            var target = MoveToUniqueName(part, folder, name);
            part = null;
            MarkFromInternet(target);
            await WriteAsync(stream, "200 OK", "application/json; charset=utf-8", "{\"ok\":true}"u8.ToArray(), cancellationToken).ConfigureAwait(false);
            Received?.Invoke(this, new PhoneUpload(target, size));
        }
        catch
        {
            Refund(head.Path, size);
            throw;
        }
        finally
        {
            if (part is not null)
            {
                try
                {
                    File.Delete(part);
                }
                catch (IOException)
                {
                }
            }
        }
    }

    private static async Task DrainAsync(NetworkStream stream, long bytes, CancellationToken cancellationToken)
    {
        using var quick = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        quick.CancelAfter(TimeSpan.FromSeconds(2));
        var buffer = new byte[16384];
        try
        {
            while (bytes > 0)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, bytes)), quick.Token).ConfigureAwait(false);
                if (read == 0)
                {
                    return;
                }

                bytes -= read;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
    }

    /// <summary>"foto.jpg" varsa "foto (2).jpg", "foto (3).jpg"…; hiçbir dosyanın üzerine yazılmaz.</summary>
    private static string MoveToUniqueName(string part, string folder, string name)
    {
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        for (var index = 1; ; index++)
        {
            var target = Path.Combine(folder, index == 1 ? name : $"{stem} ({index}){extension}");
            if (File.Exists(target))
            {
                continue;
            }

            try
            {
                File.Move(part, target, overwrite: false);
                return target;
            }
            catch (IOException) when (File.Exists(target) && index < 10_000)
            {
                // Aynı anda aynı adla başka bir dosya geldi; sıradaki ad denenir.
            }
        }
    }

    /// <summary>Windows'un "bu dosya başka bir bilgisayardan geldi" işareti (Zone.Identifier); açarken uyarı çıkarır.</summary>
    private static void MarkFromInternet(string path)
    {
        try
        {
            File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // FAT32 ya da exFAT diskte ek akış yok; dosya yine de kullanılabilir.
        }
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
