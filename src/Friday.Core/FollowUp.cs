using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Eksik söylenmiş devam komutları: "dolar kaç" → "peki euro?", "market listeme süt ekle" → "yumurta da",
/// "İstanbul'da hava nasıl" → "ya Ankara'da?" ya da "peki yarın?". Bunlar tek başına hiçbir kalıba uymadığı için dil
/// modeline gidiyordu: ölçümde "peki euro" 1,6 sn, "ya Ankara'da" 36,7 sn sürdü, "yumurta da" 18 sn'den uzun sürüp
/// yarıda kaldı. Burada son hızlı komutun cümlesinde yeni değer eski değerin yerine konur ("dolar kaç" → "euro kaç")
/// ya da başına eklenir ("yarın İstanbul'da hava nasıl"); yeni cümle aynı araca gidiyor ve son komuttan yalnızca bir
/// bilgisi farklıysa o komut çalışır. Söz devam olduğunu belli etmelidir ("peki", "ya", "bir de", "da/de", soru);
/// "tamam", "güzel" gibi sözler listeye eklenmez, şehir sanılmaz.
/// </summary>
public static partial class FollowUp
{
    /// <summary>Son hızlı komuttan sonra bu kadar süre içinde söylenen kısa söz devam sayılabilir.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(3);

    private const int MaxWords = 3;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Devamı anlamlı araçlar: bir değeri değiştirip aynısını yeniden sormak ya da eklemek.</summary>
    private static readonly HashSet<string> Tools = new(StringComparer.Ordinal)
    {
        "doviz", "hava_durumu", "liste", "yapilacak", "yapilacaklar", "saat_ve_tarih", "gun_sayaci", "ekran_suresi"
    };

    /// <summary>Bir değerin yerine değil cümlenin başına gelen zaman sözleri ("peki yarın", "ya hafta sonu").</summary>
    private static readonly HashSet<string> TimeWords = new(StringComparer.Ordinal)
    {
        "bugün", "yarın", "öbür", "haftaya", "hafta", "pazartesi", "salı", "çarşamba", "perşembe", "cuma", "cumartesi", "pazar",
        "sabah", "öğlen", "akşam", "gece", "dün"
    };

    /// <summary>
    /// "Son notumu oku" → "onu sil", "market listesine peynir ekle" → "onu çıkar": zamir son konuşulan şeyi gösterir.
    /// Not, hatırlatma, iş, harcama ve liste öğesi için silme komutu; başka bir şeyse null ("onu iptal et" geri almadır).
    /// </summary>
    public static QuickCommand? PronounDelete(string text, QuickCommand last)
    {
        if (!DeletePronoun().IsMatch(text.Trim().TrimEnd('.', '!').ToLower(Turkish)))
        {
            return null;
        }

        string Arg(string key) => last.Arguments.GetValueOrDefault(key, "");
        return last.Tool switch
        {
            "not" => Make("not", ("islem", "sil")),
            "hatirlatici" when Arg("islem") is "ekle" or "kur" or "tasi" or "duzelt" => Make("hatirlatici", ("islem", "sil"), ("metin", "son")),
            "yapilacak" or "yapilacaklar" when Arg("metin").Length > 0 => Make("yapilacak", ("islem", "sil"), ("metin", Arg("metin"))),
            "harcama" when Arg("islem") == "ekle" => Make("harcama", ("islem", "sil_son"), ("aciklama", Arg("aciklama"))),
            "liste" when Arg("oge").Length > 0 => Make("liste", ("islem", "cikar"), ("ad", Arg("ad")), ("oge", Arg("oge"))),
            _ => null
        };
    }

    /// <summary>
    /// "Yarın 3'te süt almayı hatırlat" → "onu 1 saat ileri al" / "bunu cumaya ertele": az önce kurulan hatırlatma taşınır.
    /// Ölçümde model bu sözle başka bir hatırlatmayı taşıdı.
    /// </summary>
    public static QuickCommand? PronounMove(string text, QuickCommand last)
    {
        if (last.Tool != "hatirlatici" || last.Arguments.GetValueOrDefault("islem") is not ("ekle" or "kur" or "tasi")
            || last.Arguments.GetValueOrDefault("metin") is not { Length: > 0 } what
            || MovePronoun().Match(text.Trim().TrimEnd('.', '!', '?').ToLower(Turkish)) is not { Success: true } move
            || !TimeLike().IsMatch(move.Groups["t"].Value))
        {
            return null;
        }

        return Make("hatirlatici", ("islem", "tasi"), ("metin", what), ("zaman", move.Groups["t"].Value));
    }

    [GeneratedRegex(@"^(?:onu|bunu|şunu|hatırlatmayı) (?<t>.+?) (?:al|ertele|kaydır|taşı|çek|yap)(?:ır mısın|abilir misin|sana)?$")]
    private static partial Regex MovePronoun();

    [GeneratedRegex(@"\d|yarın|bugün|akşam|sabah|öğle|gece|pazartesi|salı|çarşamba|perşembe|cuma|pazar|saat|dakika|ileri|geri|öne")]
    private static partial Regex TimeLike();

    /// <summary>"Kitap okuma alışkanlığı ekle" → "bugün yaptım": az önce konuşulan alışkanlık bugün için işaretlenir.</summary>
    public static QuickCommand? DoneJustNow(string text, QuickCommand last) =>
        last.Tool == "aliskanlik" && last.Arguments.GetValueOrDefault("ad") is { Length: > 1 } habit
        && DoneNow().IsMatch(text.Trim().TrimEnd('.', '!').ToLower(Turkish))
            ? Make("aliskanlik", ("islem", "yaptim"), ("ad", habit))
            : null;

    [GeneratedRegex(@"^(?:bugün(?:kü)? )?(?:yaptım|yaptım bile|tamamladım|bitirdim|hallettim|onu (?:yaptım|bitirdim))(?: bugün)?$|^(?:bugün için )?(?:işaretle|yapıldı olarak işaretle)$")]
    private static partial Regex DoneNow();

    /// <summary>
    /// "Toplantı notu: müşteri yeni logo istiyor, bütçe 15 bin. Bunu kaydet ve 1 hafta sonra hatırlat": zamirin gösterdiği,
    /// aynı mesajdaki öndeki metindir. O metin not olur; ardından bir zaman söylendiyse aynı metinle hatırlatma kurulur.
    /// Ölçümde model ya panoyu kaydetti ya notu atladı, hatırlatmayı da "1" saatine "hafta sonra" diye kurdu. Kalanı bir
    /// zamanlı hatırlatma değilse null (bütün mesaj olağan yoldan gider).
    /// </summary>
    public static IReadOnlyList<QuickCommand>? InlineSave(string text, DateTime now)
    {
        if (InlineSaveRequest().Match(text.Trim().TrimEnd('.', '!')) is not { Success: true } save)
        {
            return null;
        }

        var body = save.Groups["body"].Value.Trim().TrimEnd('.', '!', ',');
        var commands = new List<QuickCommand> { Make("not", ("islem", "ekle"), ("metin", body)) };
        var rest = save.Groups["rest"].Value.Trim();
        if (rest.Length == 0)
        {
            return commands;
        }

        if (InlineReminder().Match(rest.ToLower(Turkish)) is { Success: true } remind
            && TurkishTime.Parse(remind.Groups["t"].Value, now) is { } at && at > now)
        {
            commands.Add(Make("hatirlatici", ("islem", "ekle"), ("metin", body), ("zaman", remind.Groups["t"].Value)));
            return commands;
        }

        return null;
    }

    [GeneratedRegex(@"^(?<body>.{15,}?)[.!]\s+(?:bunu|şunu|bunları)(?: da)? (?:kaydet|not al|not et|notlarıma (?:ekle|kaydet|yaz))(?:,? ve |, )?(?<rest>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex InlineSaveRequest();

    [GeneratedRegex(@"^(?:bana )?(?<t>.+?) (?:hatırlat|haber ver|uyar)(?:ır mısın|sana)?$")]
    private static partial Regex InlineReminder();

    /// <summary>
    /// "Şunu özetle: …" → "bunu not al": not edilecek olan az önceki cevaptır. Ölçümde not "bunu" metniyle kaydedildi.
    /// </summary>
    public static bool IsPronounNote(string text) => PronounNote().IsMatch(text.Trim().TrimEnd('.', '!').ToLower(Turkish));

    [GeneratedRegex(@"^(?:bunu|şunu|onu|bunları|söylediğini|bu özeti|özeti)(?: da)? (?:not al|not et|notlarıma (?:ekle|kaydet|yaz)|not olarak kaydet|kaydet|bir kenara yaz)(?:ır mısın|sana)?$")]
    private static partial Regex PronounNote();

    /// <summary>"Onu sil", "bunu kaldır": neyin silineceği yalnızca bağlamdan anlaşılır.</summary>
    public static bool IsPronounDelete(string text) => DeletePronoun().IsMatch(text.Trim().TrimEnd('.', '!').ToLower(Turkish));

    /// <summary>
    /// "Kahveye 80 lira harcadım" → "yanlış, 60'tı": birimsiz düzeltme yalnızca son komut bir harcamaysa tutar düzeltmesidir
    /// ("hayır 10'du" bir hatırlatmanın saati de olabilir). Ölçümde model eskisini silmeden 60 liralık yeni kayıt ekledi.
    /// </summary>
    public static QuickCommand? AmountFix(string text, QuickCommand last) =>
        last is { Tool: "harcama" } && last.Arguments.GetValueOrDefault("islem") is "ekle" or "duzelt"
        && BareAmountFix().Match(text.Trim().TrimEnd('.', '!').ToLower(Turkish)) is { Success: true } fix
            ? Make("harcama", ("islem", "duzelt"), ("tutar", fix.Groups["a"].Value.Replace(',', '.')))
            : null;

    [GeneratedRegex(@"^(?:hayır|yok|yanlış|pardon|yanlış söyledim)[,]? (?:o )?(?<a>\d+(?:[.,]\d+)?)['’]?(?:tı|ti|tu|tü|dı|di|du|dü|ydı|ydi|ydu|ydü| olacak| olmalı)$")]
    private static partial Regex BareAmountFix();

    /// <summary>"Bir saat önce hatırlat", "yarım saat önceden haber ver": etkinliği söylenmemiş bir öncelik süresi.</summary>
    public static bool IsLeadOnly(string text) => LeadOnly().IsMatch(text.Trim().TrimEnd('.', '!', '?').ToLower(Turkish));

    [GeneratedRegex(@"^(?:bunu |onu |ondan |toplantıdan )?(?:bana )?(?:bir|yarım|iki|üç|on|on beş|yirmi|otuz|kırk beş|\d+)(?: buçuk)? (?:saat|dakika|gün) önce(?:den)? (?:bana )?(?:hatırlat|haber ver|uyar|söyle)(?:ır mısın|sana|ırsın)?$")]
    private static partial Regex LeadOnly();

    private static QuickCommand Make(string tool, params (string Key, string Value)[] arguments) =>
        new(tool, arguments.Where(pair => pair.Value.Length > 0).ToDictionary(pair => pair.Key, pair => pair.Value));

    [GeneratedRegex(@"^(?:onu|bunu|şunu|o notu|bu notu) (?:sil|kaldır|çıkar|listeden çıkar|listeden sil)(?:ir misin|ebilir misin|sene)?$")]
    private static partial Regex DeletePronoun();

    /// <summary>Devam sözünü son komutun üzerine kurar; kurulamazsa null.</summary>
    public static (string Text, QuickCommand Command)? Resolve(string text, string lastText, QuickCommand last, Func<string, QuickCommand?> match)
    {
        // "347 çarpı 28 kaç" → "bunu ikiye böl": önceki hesabın sonucu üzerinden yeni hesap (bkz. SpokenMath.Continue).
        if (last.Tool == "hesap" && last.Arguments.TryGetValue("soru", out var question) && SpokenMath.Continue(text, question) is { } next)
        {
            return (next, new QuickCommand("hesap", new Dictionary<string, string> { ["soru"] = next }));
        }

        // Whisper "Peki, euro." diye virgül koyuyor, soru işaretini düşürüyor.
        var plain = string.Join(' ', text.Replace(',', ' ').Trim().TrimEnd('?', '.', '!').Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (!Tools.Contains(last.Tool) || Shape().Match(plain) is not { Success: true } shape)
        {
            return null;
        }

        var marked = shape.Groups["p"].Success || shape.Groups["d"].Success || shape.Groups["t"].Success || text.TrimEnd().EndsWith('?');
        var value = shape.Groups["v"].Value.Trim();
        var single = !value.Contains(' ', StringComparison.Ordinal);
        // "Ya Ankara'da?" çoğu kez yalnızca "Ankara'da" diye yazıya dökülür; tek başına bulunma ekli bir ad zaten devamdır.
        if (!marked && single && last.Tool is "hava_durumu" or "saat_ve_tarih" && Locative().IsMatch(value))
        {
            marked = true;
        }

        // "Kira da" bitişik "Kirada" diye yazılır: liste ve işlerde tek sözcüğün sonundaki "da/de" bağlaçtır.
        if (!marked && single && last.Tool is "liste" or "yapilacak" or "yapilacaklar" && value.Length > 4
            && Fold(value)[^2..] is "da" or "de" or "ta" or "te")
        {
            value = value[..^2];
            marked = true;
        }

        if (!marked || value.Length < 2 || value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > MaxWords)
        {
            return null;
        }

        foreach (var (candidate, time) in Candidates(value, lastText, last))
        {
            // Zaman sözü günü ve odağı birlikte değiştirebilir; cümlede geçen değerler (şehir) korunmalıdır.
            if (match(candidate) is { Tentative: false } command && command.Tool == last.Tool
                && (time ? Differences(command, last) >= 1 && KeepsSlots(command, last, lastText) : Differences(command, last) == 1))
            {
                return (candidate, command);
            }
        }

        return null;
    }

    /// <summary>
    /// Yeni cümle adayları: son komutun değerleri cümlede geçtiği yerde, en sondakinden başlayarak yenisiyle değiştirilir
    /// (Türkçede asıl içerik sona yakındır: "market listeme süt ekle"de "süt"); bulunma eki yeni ada ünlü uyumuyla
    /// eklenir ("ya İzmir" → "İzmir'de"). Zaman sözleri ise önce cümlenin başına konur ("yarın İstanbul'da hava nasıl").
    /// </summary>
    private static IEnumerable<(string Text, bool Time)> Candidates(string value, string lastText, QuickCommand last)
    {
        var words = Words(lastText);
        var prepended = value + " " + string.Join(' ', words);
        if (TimeWords.Contains(Fold(value).Split(' ')[0]))
        {
            yield return (prepended, true);
            yield break;
        }

        var folded = words.Select(Fold).ToArray();
        var slots = last.Arguments.Values
            .Where(old => old.Trim().Length >= 2)
            .Select(old => Find(folded, Fold(old.Trim()).Split(' ', StringSplitOptions.RemoveEmptyEntries)))
            .Where(slot => slot.At >= 0)
            .OrderByDescending(slot => slot.At)
            .DistinctBy(slot => slot.At);
        foreach (var (at, length) in slots)
        {
            var word = words[at + length - 1];
            var apostrophe = word.IndexOfAny(Apostrophes);
            var suffix = apostrophe > 0 ? word[(apostrophe + 1)..].ToLower(Turkish) : "";
            // Whisper cümle başını büyük yazar ("Yumurta da"); eski değer küçük harfliyse ("süt") yenisi de küçük olur.
            if (char.IsLower(words[at][0]) && char.IsUpper(value[0]) && value.IndexOfAny(Apostrophes) < 0)
            {
                value = char.ToLower(value[0], Turkish) + value[1..];
            }

            yield return (Replace(words, at, length, value), false);
            if (suffix is "da" or "de" or "ta" or "te" && value.IndexOfAny(Apostrophes) < 0)
            {
                yield return (Replace(words, at, length, TurkishGrammar.Locative(value)), false);
            }
        }

        yield return (prepended, false);
    }

    private static string[] Words(string text) => text.Trim().TrimEnd('?', '.', '!').Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Son cümlede geçen değerler (ör. şehir) yeni komutta da aynı mı?</summary>
    private static bool KeepsSlots(QuickCommand command, QuickCommand last, string lastText)
    {
        var folded = Words(lastText).Select(Fold).ToArray();
        return last.Arguments
            .Where(pair => pair.Value.Trim().Length >= 2 && Find(folded, Fold(pair.Value.Trim()).Split(' ', StringSplitOptions.RemoveEmptyEntries)).At >= 0)
            .All(pair => Fold(command.Arguments.GetValueOrDefault(pair.Key) ?? "") == Fold(pair.Value));
    }

    private static readonly char[] Apostrophes = ['\'', '’'];

    /// <summary>Son cümlede bir değerin (birkaç sözcük olabilir) en sondaki yeri; son sözcük ek almış olabilir.</summary>
    private static (int At, int Length) Find(string[] folded, string[] parts)
    {
        for (var at = folded.Length - parts.Length; at >= 0; at--)
        {
            var found = true;
            for (var index = 0; index < parts.Length && found; index++)
            {
                found = index == parts.Length - 1
                    ? folded[at + index].StartsWith(parts[index], StringComparison.Ordinal)
                    : folded[at + index] == parts[index];
            }

            if (found)
            {
                return (at, parts.Length);
            }
        }

        return (-1, 0);
    }

    private static string Replace(string[] words, int at, int length, string value) =>
        string.Join(' ', words.Take(at).Append(value).Concat(words.Skip(at + length)));

    /// <summary>İki komutun kaç bilgisi farklı (eksik bilgi de farklı sayılır).</summary>
    private static int Differences(QuickCommand first, QuickCommand second) =>
        first.Arguments.Keys.Union(second.Arguments.Keys, StringComparer.Ordinal)
            .Count(key => !string.Equals(Fold(first.Arguments.GetValueOrDefault(key) ?? ""), Fold(second.Arguments.GetValueOrDefault(key) ?? ""), StringComparison.Ordinal));

    private static string Fold(string text) => text.ToLower(Turkish);

    /// <summary>"peki euro", "ya Ankara'da", "yumurta da", "bir de ekmek", "peynir de ekle", "peki yarın".</summary>
    [GeneratedRegex(@"^(?<p>(?:peki|ya|bir de|ayrıca|o zaman|hani)\s+)?(?<v>.+?)(?<d>\s+(?:da|de|ta|te))?(?<t>\s+(?:ekle|koy|at|yaz|nasıl|kaç|ne kadar|ne durumda|için|olsun))?$", RegexOptions.IgnoreCase)]
    private static partial Regex Shape();

    /// <summary>Kesme işaretiyle bulunma eki almış bir ad: "Ankara'da", "İzmir'de", "Kars'ta".</summary>
    [GeneratedRegex(@"^\p{Lu}\p{L}+['’](?:da|de|ta|te)$")]
    private static partial Regex Locative();
}
