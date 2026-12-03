using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Telefona gönderilen şey: dosya, bağlantı ya da metin.</summary>
public enum ShareKind
{
    File,
    Link,
    Text,

    /// <summary>Tersi: telefon bu bilgisayara dosya gönderir (Value hedef klasör).</summary>
    Upload
}

/// <summary>Telefona gönderme için ekranda gösterilecek kart: QR'daki adres, ne gönderildiği ve son geçerlilik anı.</summary>
public sealed record PhoneShareOffer(string Url, ShareKind Kind, string Label, DateTime Expires);

/// <summary>Telefondan gelen bir dosya: diskteki yeri ve boyutu.</summary>
public sealed record PhoneUpload(string Path, long Size);

/// <summary>
/// "Telefona gönder" yardımcıları: anahtar, adres, metin sayfası, dosya indirme başlığı ve sesli komut sonuçları.
/// </summary>
public static partial class PhoneShareText
{
    /// <summary>Bağlantının geçerlilik süresi.</summary>
    public static readonly TimeSpan Life = TimeSpan.FromMinutes(10);

    /// <summary>Bir dosya en çok bu kadar indirilebilir; bağlantı ve metin en çok bu kadar açılabilir.</summary>
    public const int FileDownloads = 3;

    public const int PageViews = 5;

    /// <summary>Tahmin edilemez, adreste görünen anahtar (32 onaltılık karakter).</summary>
    public static string NewToken() => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    public static string Url(string address, int port, string token) => $"http://{address}:{port}/al/{token}";

    /// <summary>"/al/3f9a…" → "3f9a…"; başka bir yol ya da biçimsiz anahtar null.</summary>
    public static string? TokenOf(string path)
    {
        var match = TokenPath().Match(path);
        return match.Success ? match.Groups["t"].Value : null;
    }

    /// <summary>Ev ağı adresleri: 10.x, 172.16-31.x, 192.168.x, 169.254.x ve bu bilgisayar.</summary>
    public static bool IsPrivate(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 && (bytes[0] == 10 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) || (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254));
    }

    /// <summary>İndirme başlığı: ASCII yedek ad ve Türkçe harfli asıl ad (RFC 6266 / 5987).</summary>
    public static string ContentDisposition(string fileName)
    {
        var ascii = new StringBuilder();
        foreach (var character in fileName.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var plain = character switch { 'ı' => 'i', 'İ' => 'I', _ => character };
            ascii.Append(plain is >= ' ' and < (char)127 && plain is not ('"' or '\\' or '%' or ';') ? plain : '_');
        }

        var encoded = Uri.EscapeDataString(fileName);
        return $"attachment; filename=\"{ascii}\"; filename*=UTF-8''{encoded}";
    }

    /// <summary>Uzantıya göre içerik türü; bilinmiyorsa ikili.</summary>
    public static string ContentType(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".heic" => "image/heic",
        ".mp4" => "video/mp4",
        ".mp3" => "audio/mpeg",
        ".m4a" => "audio/mp4",
        ".txt" => "text/plain; charset=utf-8",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        ".zip" => "application/zip",
        ".apk" => "application/vnd.android.package-archive",
        _ => "application/octet-stream"
    };

    /// <summary>Metin için telefonda açılan sayfa: metin ve "Kopyala" düğmesi. Metin HTML olarak kaçırılır.</summary>
    public static string TextPage(string text) =>
        $$"""
        <!doctype html>
        <html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Friday</title>
        <style>:root{color-scheme:dark}body{margin:0;font-family:system-ui,Segoe UI,sans-serif;background:#0e0e10;color:#ece8e1;padding:18px}
        pre{white-space:pre-wrap;word-break:break-word;background:#18181b;border:1px solid #2b2b30;border-radius:12px;padding:14px;font:inherit;line-height:1.45}
        button{font:inherit;font-weight:600;color:#1a120d;background:#ff8a5b;border:0;border-radius:20px;padding:10px 18px}small{color:#a8a29a}</style></head>
        <body><small>Friday'den gelen metin</small><pre id="t">{{WebUtility.HtmlEncode(text)}}</pre>
        <button id="c">Kopyala</button>
        <script>document.getElementById('c').onclick=async()=>{const t=document.getElementById('t').textContent;try{await navigator.clipboard.writeText(t);}catch(e){const r=document.createRange();r.selectNodeContents(document.getElementById('t'));const s=getSelection();s.removeAllRanges();s.addRange(r);document.execCommand('copy');}document.getElementById('c').textContent='Kopyalandı';};</script>
        </body></html>
        """;

    /// <summary>Süresi geçmiş ya da hiç olmayan bağlantı için kısa sayfa.</summary>
    public const string GonePage = """
        <!doctype html><html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Friday</title>
        <style>:root{color-scheme:dark}body{margin:0;font-family:system-ui,sans-serif;background:#0e0e10;color:#ece8e1;padding:24px}</style></head>
        <body><p>Bu bağlantının süresi dolmuş ya da kullanılmış. Bilgisayarda Friday'e yeniden "telefona gönder" de.</p></body></html>
        """;

    /// <summary>Ekranda ve sesli cevapta ne gönderildiği: "rapor.pdf (2,4 MB)", "example.com bağlantısı", "metin (120 karakter)".</summary>
    public static string Label(ShareKind kind, string value, long size = 0) => kind switch
    {
        ShareKind.File => $"{Path.GetFileName(value)}{(size > 0 ? $" ({FileHistory.Size(size)})" : "")}",
        ShareKind.Link => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? $"{uri.Host.Replace("www.", "", StringComparison.Ordinal)} bağlantısı" : "bağlantı",
        ShareKind.Upload => "Telefondan bilgisayara",
        _ => $"metin ({value.Length} karakter)"
    };

    // ---------- Telefondan bilgisayara ----------

    /// <summary>Telefondan gelen tek dosyanın üst sınırı.</summary>
    public const long MaxUploadBytes = 4L << 30;

    /// <summary>Bir yükleme bağlantısıyla en çok bu kadar dosya ve toplam bu kadar bayt gelir.</summary>
    public const int MaxUploadFiles = 100;

    public const long MaxUploadTotal = 10L << 30;

    /// <summary>"/yukle/3f9a…" → "3f9a…"; başka bir yol null.</summary>
    public static string? UploadTokenOf(string path)
    {
        var match = UploadPath().Match(path);
        return match.Success ? match.Groups["t"].Value : null;
    }

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    /// <summary>
    /// Telefonun söylediği dosya adını güvenli hâle getirir: klasör kısmı ("../", "C:\") atılır, Windows'un kabul etmediği
    /// karakterler "_" olur, ayrılmış adlara ("CON", "NUL") "_" eklenir, ad 120 karakteri geçmez. Boş kalırsa
    /// "telefondan-20261203-201500".
    /// </summary>
    public static string SafeFileName(string raw, DateTime now)
    {
        var name = raw.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new StringBuilder();
        foreach (var character in name)
        {
            clean.Append(invalid.Contains(character) || char.IsControl(character) || character is ':' or '*' or '?' or '"' or '<' or '>' or '|' ? '_' : character);
        }

        name = clean.ToString().Trim().TrimEnd('.', ' ').TrimStart('.');
        var extension = Path.GetExtension(name);
        var stem = extension.Length > 0 ? name[..^extension.Length] : name;
        if (extension.Length > 16)
        {
            (stem, extension) = (name, "");
        }

        if (ReservedNames.Contains(stem.Split('.')[0]))
        {
            stem = "_" + stem;
        }

        if (stem.Trim('_', ' ').Length == 0)
        {
            stem = "telefondan-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        }

        if (stem.Length + extension.Length > 120)
        {
            stem = stem[..(120 - extension.Length)].TrimEnd('.', ' ');
        }

        return stem + extension;
    }

    /// <summary>
    /// Telefonda açılan yükleme sayfası: dosya seç (galeri, kamera, belgeler), her dosya sırayla ve ayrı istekle gönderilir,
    /// ilerleme çubuğu ve sonuç görünür. Adres <c>/al/&lt;anahtar&gt;</c>, gönderim <c>/yukle/&lt;anahtar&gt;</c>.
    /// </summary>
    public const string UploadPage = """
        <!doctype html>
        <html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Friday'e gönder</title>
        <style>:root{color-scheme:dark}*{box-sizing:border-box}body{margin:0;font-family:system-ui,Segoe UI,sans-serif;background:#0e0e10;color:#ece8e1;padding:18px}
        h1{font-size:19px;margin:0 0 4px}small{color:#a8a29a}label.pick{display:block;margin:18px 0;padding:22px;text-align:center;border:2px dashed #3a3a40;border-radius:14px;font-weight:600}
        input{display:none}.row{background:#18181b;border:1px solid #2b2b30;border-radius:10px;padding:10px 12px;margin:8px 0}.name{word-break:break-all}
        .bar{height:5px;background:#2b2b30;border-radius:3px;margin-top:8px;overflow:hidden}.bar i{display:block;height:100%;width:0;background:#ff8a5b}
        .ok{color:#8fd19e}.err{color:#ff8a8a}</style></head>
        <body><h1>Bilgisayara gönder</h1><small>Dosyalar Friday'in bilgisayarındaki İndirilenler › Telefondan klasörüne iner; buluta gitmez.</small>
        <label class="pick" for="f">Fotoğraf ya da dosya seç</label><input id="f" type="file" multiple>
        <div id="list"></div>
        <script>
        const token=location.pathname.split('/').filter(Boolean).pop();const list=document.getElementById('list');let queue=Promise.resolve();
        function row(file){const d=document.createElement('div');d.className='row';d.innerHTML='<div class="name"></div><small></small><div class="bar"><i></i></div>';d.querySelector('.name').textContent=file.name;list.prepend(d);return d;}
        function send(file){return new Promise(done=>{const d=row(file);const note=d.querySelector('small');const bar=d.querySelector('i');const x=new XMLHttpRequest();
        x.open('POST','/yukle/'+token);x.setRequestHeader('Content-Type','application/octet-stream');x.setRequestHeader('X-Dosya-Adi',encodeURIComponent(file.name));
        x.upload.onprogress=e=>{if(e.lengthComputable){bar.style.width=(100*e.loaded/e.total)+'%';note.textContent=Math.round(100*e.loaded/e.total)+'%';}};
        x.onload=()=>{if(x.status===200){bar.style.width='100%';note.textContent='Gönderildi ✓';note.className='ok';}else{note.textContent=x.status===413?'Çok büyük ya da sınır doldu':x.status===404?'Bağlantının süresi doldu':'Gönderilemedi';note.className='err';}done();};
        x.onerror=()=>{note.textContent='Bağlantı koptu';note.className='err';done();};x.send(file);});}
        document.getElementById('f').onchange=e=>{for(const file of e.target.files){queue=queue.then(()=>send(file));}e.target.value='';};
        </script></body></html>
        """;

    [GeneratedRegex(@"^/al/(?<t>[0-9a-f]{32})/?$")]
    private static partial Regex TokenPath();

    [GeneratedRegex(@"^/yukle/(?<t>[0-9a-f]{32})/?$")]
    private static partial Regex UploadPath();
}
