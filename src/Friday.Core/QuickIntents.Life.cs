using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Alışkanlık takipçisi ve harcama kaydı.</summary>
public static partial class QuickIntents
{
    /// <summary>"80", "seksen", "1.250,5", "15 bin", "iki buçuk bin" → tutar; anlaşılmazsa null.</summary>
    public static double? ParseMoney(string text)
    {
        var clean = text.Trim().ToLower(Turkish);
        var mixed = MixedAmount().Match(clean);
        if (mixed.Success && ParseAmount(mixed.Groups["n"].Value) is { } head)
        {
            var scale = mixed.Groups["u"].Value == "bin" ? 1000 : 100;
            var rest = mixed.Groups["r"].Value.Trim();
            if (rest.Length == 0)
            {
                return head * scale;
            }

            return ParseAmount(rest) is { } tail ? (head * scale) + tail : null;
        }

        return ParseAmount(clean);
    }

    /// <summary>"kahveye 80 lira harcadım" → (80, "kahveye"); harcama cümlesi değilse null.</summary>
    public static (double Amount, string Note)? ParseExpense(string sentence)
    {
        if (SpentOn().Match(sentence) is { Success: true } spent)
        {
            // "market alışverişine iki yüz elli" → sondan geriye en uzun okunabilir tutar, kalanı açıklama.
            var words = spent.Groups["pre"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (var start = 0; start < words.Length; start++)
            {
                if (ParseMoney(string.Join(' ', words[start..])) is { } amount && amount > 0)
                {
                    return (amount, LeadingTime().Replace(string.Join(' ', words[..start]), "").Trim());
                }
            }

            return null;
        }

        if (BoughtFor().Match(sentence) is { Success: true } bought && ParseMoney(bought.Groups["a"].Value) is { } price && price > 0)
        {
            return (price, bought.Groups["n"].Value.Trim());
        }

        return ExpenseAdd().Match(sentence) is { Success: true } add && ParseMoney(add.Groups["a"].Value) is { } value && value > 0
            ? (value, add.Groups["n"].Value.Trim())
            : null;
    }

    private static QuickCommand? Life(string sentence)
    {
        if (FactToKeep(sentence) is { } fact)
        {
            return Command("hatirla", ("bilgi", fact));
        }

        if (AmountCorrection().Match(sentence) is { Success: true } amountFix)
        {
            return Command("harcama", ("islem", "duzelt"), ("tutar", amountFix.Groups["a"].Value.Replace(',', '.')));
        }

        if (HabitAdd().Match(sentence) is { Success: true } add && add.Groups["x"].Value.Trim().Length > 1)
        {
            return Command("aliskanlik", ("islem", "ekle"), ("ad", add.Groups["x"].Value.Trim()));
        }

        // "Her sabah vitaminimi içmeyi takip etmek istiyorum", "kitap okumayı takip et": bir eylemi takip etmek alışkanlıktır.
        // Model bunu "her sabah 09:00" hatırlatmasına çeviriyordu.
        if (HabitTrack().Match(sentence) is { Success: true } track)
        {
            var words = track.Groups["x"].Value.Trim().Split(' ');
            words[^1] = words[^1].EndsWith("meyi", StringComparison.Ordinal) ? words[^1][..^4] + "mek" : words[^1][..^4] + "mak";
            return Command("aliskanlik", ("islem", "ekle"), ("ad", string.Join(' ', words)));
        }

        if (SpecialDaysQuestion().IsMatch(sentence))
        {
            return Command("ozel_gunler");
        }

        if (HabitList().IsMatch(sentence))
        {
            return Command("aliskanlik", ("islem", "listele"));
        }

        if (HabitRemove().Match(sentence) is { Success: true } remove)
        {
            return Command("aliskanlik", ("islem", "sil"), ("ad", remove.Groups["x"].Value.Trim()));
        }

        if (ExpenseUndo().IsMatch(sentence))
        {
            return Command("harcama", ("islem", "sil_son"));
        }

        if (ExpenseRemoveNamed().Match(sentence) is { Success: true } named && named.Groups["x"].Value.Trim() is { Length: > 1 } kind)
        {
            return Command("harcama", ("islem", "sil_son"), ("aciklama", kind));
        }

        if (ExpenseExport().IsMatch(sentence))
        {
            return Command("harcama", ("islem", "disa_aktar"));
        }

        if (BudgetSet().Match(sentence) is { Success: true } budget && ParseMoney(budget.Groups["a"].Value) is { } limit)
        {
            return Command("harcama", ("islem", "butce"), ("tutar", limit.ToString("0.##", CultureInfo.InvariantCulture)));
        }

        // "Bu hafta kaç kere markete gittim": harcama kayıtlarından sayılır (özet "N kez" der). Eskiden soru alışkanlık
        // işaretlemesine ya da modele gidiyor, model ara sıra alakasız bir tanıtım söylüyordu.
        if (VisitCount().Match(sentence) is { Success: true } visits)
        {
            return Command("harcama", ("islem", "ozet"), ("donem", PeriodKey(visits.Groups["p"].Success ? visits.Groups["p"].Value : "bu ay")),
                ("kategori", visits.Groups["c"].Value.Trim()));
        }

        if (ExpenseQuestion().Match(sentence) is { Success: true } question)
        {
            // "Yemeğe" → "yemek": açıklamalarda "öğle yemeği" geçse de "yemeğ" diye okunmasın; yoksa yeme-içme toplamı söylenir.
            var category = question.Groups["c"].Value.Trim() is "yemeğ" ? "yemek" : question.Groups["c"].Value.Trim();
            return Command("harcama", ("islem", "ozet"), ("donem", PeriodKey(question.Groups["p"].Value)), ("kategori", category));
        }

        if (ExpenseReport().Match(sentence) is { Success: true } report)
        {
            return Command("harcama", ("islem", "ozet"), ("donem", PeriodKey(report.Groups["p"].Value)));
        }

        return ParseExpense(sentence) is { } expense
            ? Command("harcama", ("islem", "ekle"), ("tutar", expense.Amount.ToString("0.##", CultureInfo.InvariantCulture)), ("aciklama", expense.Note))
            : null;
    }

    /// <summary>"Bugün spor yaptım": öyle bir alışkanlık varsa işaretlenir; yoksa soru dil modeline gider.</summary>
    private static QuickCommand? HabitDone(string sentence)
    {
        if (HabitUndo().Match(sentence) is { Success: true } undo && undo.Groups["x"].Value.Trim().Length > 1)
        {
            return new QuickCommand("aliskanlik", new Dictionary<string, string> { ["islem"] = "geri_al", ["ad"] = undo.Groups["x"].Value.Trim() }, Tentative: true);
        }

        return HabitMark().Match(sentence) is { Success: true } done && done.Groups["x"].Value.Trim().Length > 1
            ? new QuickCommand("aliskanlik", new Dictionary<string, string> { ["islem"] = "yaptim", ["ad"] = done.Groups["x"].Value.Trim() }, Tentative: true)
            : null;
    }

    private static string PeriodKey(string spoken) => spoken.Trim() switch
    {
        "bugün" or "bugünkü" => "bugun",
        "dün" or "dünkü" => "dun",
        "bu hafta" or "bu haftaki" or "haftalık" => "hafta",
        "geçen ay" or "geçen ayki" => "gecen_ay",
        "geçen hafta" or "geçen haftaki" => "gecen_hafta",
        _ => "ay"
    };

    [GeneratedRegex(@"^(?<n>\d+(?:[.,]\d+)?) (?<u>bin|yüz)(?: (?<r>.+))?$")]
    private static partial Regex MixedAmount();

    [GeneratedRegex(@"^(?:bugün|az önce|şimdi|demin|sabah|öğlen|akşam)\s*")]
    private static partial Regex LeadingTime();

    // "kahveye 80 lira harcadım", "market alışverişine iki yüz elli lira verdim", "200 tl harcadım"
    [GeneratedRegex(@"^(?<pre>.+?) (?:lira|tl|₺)(?:lık)? (?:harcadım|harcadık|verdim|ödedim|bıraktım|saydım|gitti|bayıldım)$")]
    private static partial Regex SpentOn();

    // "80 liralık kahve aldım", "450 liraya market alışverişi yaptım"
    [GeneratedRegex(@"^(?:bugün |az önce )?(?<a>[\d.,]+(?: bin)?|[\p{L}]+(?: [\p{L}]+){0,3}?) (?:lira|tl)(?:lık|ya)? (?<n>.+?) (?:aldım|harcadım|ödedim|yaptım|ısmarladım|söyledim|sipariş ettim)$")]
    private static partial Regex BoughtFor();

    // "harcama ekle: 120 lira taksi"
    [GeneratedRegex(@"^harcama (?:ekle|kaydet|gir|yaz)[:,]? (?<a>[\d.,]+(?: bin)?|[\p{L}]+(?: [\p{L}]+){0,3}?) (?:lira|tl)(?: (?<n>.+))?$")]
    private static partial Regex ExpenseAdd();

    // "bu ay ne kadar harcadım", "bu hafta kahveye ne kadar harcadım", "dün kaç lira harcadım"
    [GeneratedRegex(@"^(?:(?<p>bugün|dün|bu hafta|bu ay|geçen ay) )?kaç (?:kere|kez|defa|sefer) (?<c>[\p{L}]+?)['’]?(?:ya|ye|a|e) (?:gittim|gitmişim|uğradım|alışverişe gittim)$")]
    private static partial Regex VisitCount();

    [GeneratedRegex(@"^(?:(?<p>bugün|dün|bu hafta|bu ay|geçen ay) )?(?:(?:dışarıda )?(?<c>[\p{L}]+?)['’]?(?:ya|ye|na|ne|a|e) )?(?:toplam )?(?:ne kadar|kaç lira|kaç para|kaç tl) (?:para )?(?:harcadım|harcamışım|harcadık|gitti|verdim|verdik|ödedim|ödedik)$")]
    private static partial Regex ExpenseQuestion();

    [GeneratedRegex(@"^(?:(?<p>bugünkü|dünkü|bu haftaki|bu ayki|geçen ayki|geçen haftaki|aylık|haftalık) )?harcamalar(?:ım)?(?:ı|ımı)?(?: neler| ne kadar| ne durumda| özeti| göster| oku| söyle)?$|^harcama özeti$|^bütçem(?: ne durumda| nasıl gidiyor| nasıl| ne kadar kaldı)$|^(?:bu ay )?ne kadar bütçem kaldı$")]
    private static partial Regex ExpenseReport();

    [GeneratedRegex(@"^(?:aylık )?bütçe(?:m|mi|yi)? (?<a>[\d.,]+(?: bin)?|[\p{L}]+(?: [\p{L}]+){0,3}?) (?:lira|tl)(?:['’]?(?:ye|ya|e|a))?(?: olsun| yap| ayarla| olarak ayarla| çek)?$")]
    private static partial Regex BudgetSet();

    /// <summary>
    /// "Annemin doğum günü 12 mart, aklında olsun", "Mert'in doğum gününün 5 Ağustos olduğunu unutma": kimin hangi tek
    /// değerli özelliği olduğu belli bir bilgi (bkz. FactKey) doğrudan hafızaya yazılır. Dil modeli bu cümlelerde tutarlı
    /// biçimde gizlice düşünüp 12-20 sn sürüyordu. "Annemi aramayı unutma" gibi iş bildiren cümleler hatırlatmada kalır.
    /// </summary>
    private static string? FactToKeep(string sentence)
    {
        if (KeepFact().Match(sentence) is not { Success: true } keep)
        {
            return null;
        }

        var fact = keep.Groups["x"].Value.Trim().TrimEnd(',');
        var clause = fact.EndsWith(" olduğunu", StringComparison.Ordinal);
        if (clause)
        {
            // "Mert'in doğum gününün 5 Ağustos olduğunu" → "Mert'in doğum günü 5 Ağustos".
            // İyelik eki kalır, tamlayan eki düşer: "gün-ün-ün" → "gün-ü", "numara-sı-nın" → "numara-sı".
            fact = DoubleGenitive().Replace(fact[..^" olduğunu".Length],
                match => match.Groups[1].Value + match.Groups[2].Value[..(match.Groups[2].Value[0] == 's' ? 2 : 1)]);
        }

        var forgetOnly = keep.Groups["v"].Value == "unutma";
        if (fact.Split(' ').Length < 3)
        {
            return null;
        }

        if (FactKey.Of(fact) is not null)
        {
            return forgetOnly && !clause && TaskEnding().IsMatch(fact) ? null : fact;
        }

        // Kendisi ya da yakını hakkında bir bilgi ("laktoz toleransım düşük", "annem diyabet hastası", "kahveyi şekersiz
        // içerim"): dil modeli bunlarda da gizlice düşünüp 13 sn sürüyordu (ölçüldü). "Unutma" bir iş de olabilir; zaman
        // ya da yükümlülük bildiren cümleler ("yarın toplantım var", "formu imzalamam lazım") hatırlatma kararı için modelde kalır.
        return !forgetOnly && SelfFact().IsMatch(fact) && !TimedOrDue().IsMatch(fact) ? fact : null;
    }

    [GeneratedRegex(@"\b\p{L}+[aeıioöuü]m\b")]
    private static partial Regex SelfFact();

    [GeneratedRegex(@"\d|\b(?:yarın|bugün|bu akşam|bu gece|bu sabah|öbür gün|haftaya|saat|pazartesi|salı|çarşamba|perşembe|cuma|cumartesi|pazar|ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralık|lazım|gerek|gerekiyor|\p{L}+(?:malıyım|meliyim|mam|mem|acağım|eceğim|ayım|eyim))\b")]
    private static partial Regex TimedOrDue();

    [GeneratedRegex(@"^(?<x>.+?),? (?:bunu |şunu )?(?<v>aklında tut|aklında olsun|aklının bir köşesinde dursun|hafızana (?:al|kaydet|yaz|ekle)|bilgin olsun|unutma)$")]
    private static partial Regex KeepFact();

    [GeneratedRegex(@"(\p{L}+?)(sının|sinin|sunun|sünün|ının|inin|unun|ünün)(?= )")]
    private static partial Regex DoubleGenitive();

    [GeneratedRegex(@"(?:mayı|meyi|mamı|memi|manı|meni)$")]
    private static partial Regex TaskEnding();

    /// <summary>"Yanlış, 60 liraydı", "hayır 60 lira": az önce kaydedilen harcamanın tutarı.</summary>
    [GeneratedRegex(@"^(?:hayır|yok|yanlış|pardon|düzeltiyorum)[,]? (?:o )?(?<a>\d+(?:[.,]\d+)?) (?:lira|tl)(?:ydı|ydi|dı|di| olacak| olmalı)?$")]
    private static partial Regex AmountCorrection();

    /// <summary>"Market harcamamı sil", "son kahve harcamasını kaldır".</summary>
    [GeneratedRegex(@"^(?:son )?(?<x>\p{L}+(?: \p{L}+)?) harcama(?:sını|mı|yı) (?:sil|geri al|iptal et|kaldır)$")]
    private static partial Regex ExpenseRemoveNamed();

    [GeneratedRegex(@"^(?:son|o|bu) harcama(?:yı|mı)? (?:sil|geri al|iptal et|kaldır)$|^son harcamayı yanlış (?:girdim|söyledim)$")]
    private static partial Regex ExpenseUndo();

    [GeneratedRegex(@"^harcama(?:lar)?(?:ı|ımı)? (?:dışa aktar|excel['’]?e aktar|tabloya aktar|csv olarak kaydet|dosyaya kaydet)$")]
    private static partial Regex ExpenseExport();

    // "alışkanlık ekle: kitap okumak", "meditasyonu alışkanlıklarıma ekle", "kitap okuma alışkanlığı ekle"
    [GeneratedRegex(@"^(?:yeni alışkanlık|alışkanlık ekle|alışkanlıklarıma ekle)[:,]?\s+(?<x>.+)$|^(?<x>.+?) (?:alışkanlıklarıma|alışkanlık listeme|alışkanlık olarak) ekle$|^(?<x>.+?) alışkanlığı(?:nı)? (?:ekle|aç|takip et|başlat)$")]
    private static partial Regex HabitAdd();

    [GeneratedRegex(@"^(?:her (?:gün|sabah|akşam|gece) )?(?<x>(?:[\p{L}']+ ){0,3}[\p{L}]+(?:meyi|mayı)) (?:takip etmek istiyorum|takip et|takip edelim|izlemek istiyorum|düzenli takip et)$")]
    private static partial Regex HabitTrack();

    [GeneratedRegex(@"^alışkanlıklarım(?: neler| nasıl(?: gidiyor)?| ne durumda)?$|^alışkanlıklarımı (?:oku|söyle|göster)$|^alışkanlık (?:durumum|serim|serilerim|raporu|raporum)$|^serilerim(?: nasıl)?$|^bugün (?:hangi alışkanlıkları|neleri) yapmadım$")]
    private static partial Regex HabitList();

    [GeneratedRegex(@"^(?:yaklaşan |önümüzdeki )?(?:özel|önemli) günler(?:im)?(?: neler| ne| var mı)?$|^yaklaşan (?:doğum günleri|özel günler|önemli günler|bayramlar)(?: neler| var mı)?$|^(?:yakında )?kimin doğum günü (?:var|yaklaşıyor)$")]
    private static partial Regex SpecialDaysQuestion();

    [GeneratedRegex(@"^(?<x>.+?) alışkanlığını (?:sil|kaldır|bırak|takip etme)$")]
    private static partial Regex HabitRemove();

    // "bugün spor yaptım", "kitap okudum", "ilacımı aldım", "yürüyüşe gittim"
    [GeneratedRegex(@"^(?:bugün |az önce |şimdi |sonunda |demin )?(?<x>.+?) (?:yaptım|ettim|okudum|gittim|koştum|yürüdüm|yazdım|izledim|çalıştım|aldım|uyudum|kalktım|dinledim|çizdim|pratik yaptım)$")]
    private static partial Regex HabitMark();

    [GeneratedRegex(@"^(?:bugün )?(?<x>.+?) (?:yapmadım|okumadım|gitmedim|koşmadım|almadım|çalışmadım)(?:,? yanlış(?: işaretledim| oldu)?)?$|^(?<x>.+?) işaretini (?:kaldır|geri al)$")]
    private static partial Regex HabitUndo();
}
