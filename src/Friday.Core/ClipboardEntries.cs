using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Kopyalanan bir metnin türü (pano geçmişi sayfasında rozet, "kopyaladığım linki yapıştır" araması).</summary>
public enum ClipKind
{
    Text,
    Link,
    Email,
    Phone,
    Number,
    Code
}

/// <summary>Pano geçmişinde bir kayıt: metin ve kopyalandığı an.</summary>
public sealed record ClipEntry(string Text, DateTime At)
{
    public ClipKind Kind => ClipKinds.Of(Text);
}

/// <summary>Pano kayıtlarının türü, içinden bağlantı/e-posta/telefon çıkarma ve saklanmaması gereken metinler.</summary>
public static partial class ClipKinds
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static ClipKind Of(string text)
    {
        var clean = text.Trim();
        if (clean.Length == 0)
        {
            return ClipKind.Text;
        }

        if (!clean.Any(char.IsWhiteSpace))
        {
            if (Url().IsMatch(clean) && Url().Match(clean).Length == clean.Length)
            {
                return ClipKind.Link;
            }

            if (Email().Match(clean) is { Success: true } email && email.Length == clean.Length)
            {
                return ClipKind.Email;
            }
        }

        if (Phone().Match(clean) is { Success: true } phone && phone.Length == clean.Length)
        {
            return ClipKind.Phone;
        }

        if (Number().IsMatch(clean))
        {
            return ClipKind.Number;
        }

        return CodeHint().Count(clean) >= 2 && clean.Contains('\n', StringComparison.Ordinal) ? ClipKind.Code : ClipKind.Text;
    }

    public static string Label(ClipKind kind) => kind switch
    {
        ClipKind.Link => "Bağlantı",
        ClipKind.Email => "E-posta",
        ClipKind.Phone => "Telefon",
        ClipKind.Number => "Sayı",
        ClipKind.Code => "Kod",
        _ => "Metin"
    };

    /// <summary>"link", "eposta", "telefon", "metin" → tür; bilinmiyorsa Text.</summary>
    public static ClipKind Parse(string word) => word.Trim().ToLowerInvariant() switch
    {
        "link" or "baglanti" or "adres" => ClipKind.Link,
        "eposta" or "mail" => ClipKind.Email,
        "telefon" or "numara" => ClipKind.Phone,
        _ => ClipKind.Text
    };

    /// <summary>Metnin içindeki ilk bağlantı / e-posta / telefon; istenen tür metinde yoksa null. Text için metnin kendisi.</summary>
    public static string? Extract(string text, ClipKind kind) => kind switch
    {
        ClipKind.Link => Url().Match(text) is { Success: true } url ? url.Value.TrimEnd('.', ',', ')', ';', '!', '?') : null,
        ClipKind.Email => Email().Match(text) is { Success: true } email ? email.Value : null,
        ClipKind.Phone => Phone().Match(text) is { Success: true } phone && phone.Value.Count(char.IsAsciiDigit) >= 10 ? phone.Value.Trim() : null,
        _ => text.Trim().Length > 0 ? text : null
    };

    /// <summary>İstenen türden en yeni kayıt ve içinden çıkarılan değer; yoksa null.</summary>
    public static (ClipEntry Entry, string Value)? Newest(IEnumerable<ClipEntry> entries, ClipKind kind)
    {
        foreach (var entry in entries)
        {
            if (Extract(entry.Text, kind) is { } value)
            {
                return (entry, value);
            }
        }

        return null;
    }

    /// <summary>
    /// Saklanmaması gereken metin: parola ya da anahtar gibi görünen tek parça (bkz. <see cref="PrivacyShield"/>), kart numarası,
    /// "şifre: …" satırı, giriş/sıfırlama bağlantısı (token, code, key… parametreli), JWT, özel anahtar bloğu ve tek başına
    /// 6 haneli doğrulama kodu.
    /// </summary>
    public static bool Sensitive(string text)
    {
        var clean = text.Trim();
        return PrivacyShield.LooksLikeCredential(clean)
               || PrivacyShield.Secret(clean) is not null
               || SecretLink().IsMatch(clean)
               || Jwt().IsMatch(clean)
               || clean.Contains("PRIVATE KEY-----", StringComparison.Ordinal)
               || OneTimeCode().IsMatch(clean);
    }

    /// <summary>Kaydın ne zaman kopyalandığı: "az önce", "5 dk önce", "14:05", "dün 14:05", "28 Kasım".</summary>
    public static string Ago(DateTime at, DateTime now)
    {
        var span = now - at;
        return span.TotalMinutes < 1 ? "az önce"
            : span.TotalMinutes < 60 ? $"{(int)span.TotalMinutes} dk önce"
            : at.Date == now.Date ? at.ToString("HH:mm", Turkish)
            : at.Date == now.Date.AddDays(-1) ? "dün " + at.ToString("HH:mm", Turkish)
            : at.ToString("d MMMM", Turkish);
    }

    /// <summary>Listede gösterilecek tek satırlık önizleme.</summary>
    public static string Preview(string text, int maxCharacters = 140)
    {
        var flat = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return flat.Length > maxCharacters ? flat[..maxCharacters] + "…" : flat;
    }

    /// <summary>Arama: büyük/küçük harf ve Türkçe harf farkı gözetmeden metinde ya da tür adında geçiyor mu?</summary>
    public static bool Matches(ClipEntry entry, string query)
    {
        var wanted = query.Trim();
        return wanted.Length == 0
               || Turkish.CompareInfo.IndexOf(entry.Text, wanted, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0
               || Turkish.CompareInfo.IndexOf(Label(entry.Kind), wanted, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }

    [GeneratedRegex(@"(?:https?://|www\.)[^\s<>""']+", RegexOptions.IgnoreCase)]
    private static partial Regex Url();

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex Email();

    [GeneratedRegex(@"(?:\+?\d{1,3}[\s-]?)?\(?0?\d{3}\)?[\s-]?\d{3}[\s-]?\d{2}[\s-]?\d{2}")]
    private static partial Regex Phone();

    [GeneratedRegex(@"^[-+]?\d{1,3}(?:[.,\s]?\d{3})*(?:[.,]\d+)?\s?(?:₺|tl|TL|\$|€|%)?$")]
    private static partial Regex Number();

    [GeneratedRegex(@"[;{}]\s*$|^\s*(?:using|import|def|class|function|var|let|const|public|private|return|if|for)\b|=>|\)\s*\{", RegexOptions.Multiline)]
    private static partial Regex CodeHint();

    [GeneratedRegex(@"(?:https?://|www\.)\S*[?&#](?:access_token|token|id_token|code|key|apikey|api_key|password|pwd|pass|secret|sig|signature|otp|auth|session|sid)=[^&\s]{6,}", RegexOptions.IgnoreCase)]
    private static partial Regex SecretLink();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}")]
    private static partial Regex Jwt();

    [GeneratedRegex(@"^\d{6}$|^\d{3} \d{3}$")]
    private static partial Regex OneTimeCode();
}
