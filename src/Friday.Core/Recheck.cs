using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Kullanıcı son cevaptan şüphe ediyor: "Emin misin?", "Tekrar bak, eksik söyledin", "Yanlış, tekrar kontrol et", "Şu an
/// aynı pencerede değil". Bu sözler yeni bir istek değildir; son soru güncel bilgiyle yeniden cevaplanır. Ölçümde dil modeli
/// notları sorduktan sonra gelen "tekrar bak"a saati, odak süresinden sonrakine hatırlatmaları söyledi; "Emin misin?" hızlı
/// yolda "Emin misin" adlı bir liste sanılıp "listen boş" dendi; yapılacaklarda 18 sn bekleyip "sistemde hata oluştu" dedi.
/// </summary>
public static partial class Recheck
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Sözün bütün parçaları yeniden bakma isteği mi? Başka bir istek içeren söz ("tekrar bak şu dosyaya") sayılmaz.</summary>
    public static bool Asks(string text)
    {
        var lower = text.Trim().ToLower(Turkish);
        if (lower.Length is 0 or > 90)
        {
            return false;
        }

        var clauses = Separator().Split(lower).Select(clause => Spaces().Replace(clause, " ").Trim()).Where(clause => clause.Length > 0).ToList();
        return clauses.Any(clause => Clause().IsMatch(clause)) && clauses.All(clause => Clause().IsMatch(clause) || Lead().IsMatch(clause));
    }

    [GeneratedRegex(@"[,.!?;:…]+|\s+ve\s+")]
    private static partial Regex Separator();

    [GeneratedRegex(@"^(?:hayır|yok|ya|peki|ama|friday|patron)$")]
    private static partial Regex Lead();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?:(?:hayır|yok|ya|ama|bence|peki|friday|patron|bir|bi)\s)*(?:emin misin(?:iz)?|eminsin(?: mi| değil mi)?|emin değilim|doğru mu(?: bu| o)?|gerçekten mi|(?:bu|o)? ?doğru değil|(?:tekrar|bir daha|bi daha|yeniden|bir kez daha) (?:bir |bi )?(?:bak|baksana|bakar mısın|bakabilir misin|kontrol et|kontrol eder misin|kontrol etsene|kontrol edebilir misin|dön|dene)|kontrol eder misin|(?:bir |bi )?kontrol et(?:sene)?|yanlış(?: söyledin| söylüyorsun| biliyorsun| cevap verdin| oldu| bu)?|eksik(?: söyledin| saydın| var)?|(?:bir tanesini|birini|bir tane|bir şeyi?) unuttun|unuttun|olmadı|(?:şu an |şimdi |artık )?(?:aynı|o) (?:pencerede|sayfada|videoda|yerde|ekranda) değil(?:im|sin)?)$")]
    private static partial Regex Clause();
}
