using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Konuşma tanımanın komutlarda yaptığı bilinen hatalar. Sunum sorularının ses provasında (Piper sesleri + Whisper,
/// bkz. bench --wer) en sık görülenler: cümle sonundaki fiilin kişisi kayıyor ("harcadım" → "harcadın", "hatırlat" →
/// "hatırlar", "oku" → "okur", "kur" → "kuş", "okudum" → "okudu"), ilk ses düşüyor ya da değişiyor ("Ödevlerim" →
/// "Devlerim", "Yarın" → "Darın", "zamanlayıcı" → "samanlayıcı", "kronometre" → "koronometre") ve "Yapılacaklara ekle:"
/// iki noktası nokta oluyor. Bunlar yüzünden 52 sunum cümlesinin temiz seste 8-9'u, gürültülüde 12-19'u hızlı yolu
/// kaçırıp modele gidiyordu. Onarım yalnızca söz kesin bir hızlı komuta uymadığında denenir ve onarılmış söz bir komuta
/// uyarsa kullanılır (bkz. <see cref="Understand"/>); doğru duyulmuş bir söz hiçbir zaman değiştirilmez.
/// </summary>
public static partial class HearingRepair
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Yanlış duyulmuş sözcük ya da sözcük grubu → doğrusu (küçük harfli cümlede).</summary>
    private static readonly (Regex Heard, string Meant)[] Words =
    [
        (new(@"^(?:h?edevlerim|devlerim|devlerin|ödevlerin|ödevleri mi|ödeyebilirim)\b"), "ödevlerim"),
        (new(@"^(?:fıday|fliday|fırday|frayday|fraydey|flayday),? "), "friday, "),
        (new(@"^(?:darın|dırım|dırın)\b"), "yarın"),
        (new(@"^yarım neler var\b"), "yarın neler var"),
        (new(@"^yapılacakları neler\b"), "yapılacaklarım neler"),
        (new(@"^vay ne kadar\b"), "bu ay ne kadar"),
        (new(@"^(?:tesi|desi)\b"), "sesi"),
        (new(@"^(sesi \d+)(?:'[uıiü])? (?:yap|yaptı)$"), "$1 yap"),
        (new(@"\b(?:ve denmemiş|edenmemiş|södenmemiş|denmemiş)\b"), "ödenmemiş"),
        (new(@"\bfaturalarımı denmedi\b"), "faturalarım ödenmedi"),
        (new(@"\b(?:faturaların|faturaları mı) (?:ödenmediği|ödenmedi|denmedi)\b"), "faturalarım ödenmedi"),
        (new(@"\b\p{L}{0,3}(?:ışkanlık|şatcanlık)larım\b"), "alışkanlıklarım"),
        (new(@"\balışkanlıkları nasıl\b"), "alışkanlıklarım nasıl"),
        (new(@"^(?:toplarımı|dotlarımı) oku"), "notlarımı oku"),
        (new(@"\b(?:koronometre|kronomete|konum ete|kronometri|tonometre|kona metre)"), "kronometre"),
        (new(@"\bkronometreyi (?:buldu|gördü)$"), "kronometreyi durdur"),
        (new(@"\bsamanlayıcı"), "zamanlayıcı"),
        (new(@"^(?:kavan|ava|havan|ova|power,?) nasıl"), "hava nasıl"),
        (new(@"^(?:h?avanası[lz]?|hava nası)$"), "hava nasıl"),
        (new(@"^(?:dev|öde,?|ödev,) (?=k|p)"), "ödev "),
        (new(@"\b(?:klasürünü|plasörünü|plasörün\b)"), "klasörünü"),
        (new(@"\bspring planlama"), "sprint planlama"),
        (new(@"\b(?:marketlist'?den de|market listinde|market listende)\b"), "market listemde"),
        (new(@"^spotify,? (?:arch|watch|ağaç|açın)$"), "spotify'ı aç"),
        (new(@"^ödevlerimi ver$"), "ödevlerim neler"),
        // "Laktoz toleransım düşük, aklında olsun" → "toleransın düşük, aklımda olsun".
        (new(@"\baklımda olsun$"), "aklında olsun"),
        (new(@"\b(\p{L}{3,}[ıiuü])n (düşük|yüksek)\b(?=.*\b(?:aklında olsun|unutma)$)"), "$1m $2"),
        (new(@"^(?:sırıdaki|tradeki|sıradakı|sıradeki|sığadaki)\b"), "sıradaki"),
        (new(@"\bfatura(?:ne|nı|n ne)$"), "fatura ne"),
        (new(@"^(?:haftan|aftan|kaptan) nasıl"), "haftam nasıl"),
        (new(@"\bdışarıda yemeği\b"), "dışarıda yemeğe"),
        (new(@"\bödevine zaman$"), "ödevi ne zaman"),
        (new(@"\bödev(?:inle|ilme) zaman$"), "ödevim ne zaman"),
        (new(@"\bne zamanı$"), "ne zaman"),
        (new(@"\b(?:masa(?:l)?|asa) üst"), "masaüst"),
        // "Yapılacaklara ekle. Veri bilimi raporuna kaynakça ekle" → "yapılacaklara ekle: veri bilimi…"
        (new(@"^(?:yapılacaklara|yapılacakları) ekle[.,] "), "yapılacaklara ekle: "),
        (new(@"^(yapılacaklarıma ekle|listeye ekle|not al)[.,] "), "$1: "),
        // "Not al: …" gürültüde "Potal, …", "Hotal, …" duyuldu.
        (new(@"^(?:[phk]otal|notal|not a)[.,:]? "), "not al: "),
    ];

    /// <summary>
    /// Komutların kilit sözcükleri ve kaç harf hatasına kadar onlar sayılacağı: "pronometre", "konometreyi" →
    /// "kronometre(yi)", "bedenmemiş" → "ödenmemiş", "devleri" → "ödevlerim". Ses provasında kalan kaçakların çoğu
    /// bu sözcüklerin ilk sesinde ya da ortasında bir-iki harflik kaymaydı.
    /// </summary>
    private static readonly (string Word, int Allowed)[] Keys =
    [
        ("kronometre", 3), ("zamanlayıcı", 2), ("alışkanlıklarım", 3), ("ödevlerim", 2), ("ödenmemiş", 2), ("faturalarım", 2), ("notlarımı", 2),
    ];

    /// <summary>
    /// Sözün anlaşılan komutu: söz olduğu gibi kesin bir komuta uyuyorsa o; uymuyorsa onarımlar sırayla denenir.
    /// Geçici bir eşleşme ("Dev klasürünü aç" → uygulama aç) varken onarılmış sözün kesin komutu ("ödev klasörünü aç")
    /// tercih edilir. Repaired, komut onarılmış sözden geldiyse o söz; yoksa null.
    /// </summary>
    public static (QuickCommand? Command, string? Repaired) Understand(string heard, Func<string, QuickCommand?> match)
    {
        // "Yarım saat onda" anlamsızdır: "yarın saat onda" yanlış duyulmuştur. Bu söz doğrudan 30 dakikalık zamanlayıcıya
        // giderdi; yanlış işi yapmaktansa önce düzeltilir.
        // Onarımlar da düzeltilmiş söz üzerinde denenir: "yarım saat 10'da … hatırlardı" fiil onarımıyla yine 30 dakikalık
        // zamanlayıcıya gidiyordu (dördüncü ses provası). Düzeltilmiş söz hiçbir komuta uymazsa soru modele kalır.
        if (HalfHourClock().IsMatch(heard))
        {
            var tomorrowText = HalfHourClock().Replace(heard, "$1n saat");
            var (tomorrow, repaired) = Understand(tomorrowText, match);
            return tomorrow is { Tentative: false } ? (tomorrow, repaired ?? tomorrowText) : (null, null);
        }

        var direct = match(heard);
        if (direct is { Tentative: false })
        {
            return (direct, null);
        }

        foreach (var candidate in Candidates(heard))
        {
            if (match(candidate) is { } repaired && (direct is null || !repaired.Tentative))
            {
                return (repaired, candidate);
            }
        }

        return (direct, null);
    }

    /// <summary>
    /// Denenecek onarımlar, en az değişiklikten başlayarak: önce yalnızca sözcükler, sonra cümle sonundaki fiil de.
    /// "Haftan nasıl geçti" → "haftam nasıl geçti" sözcük onarımıyla tutar; fiil onarımı ("geçtim") denenmez bile.
    /// </summary>
    public static IReadOnlyList<string> Candidates(string heard)
    {
        var text = Spaces().Replace(heard.Trim().ToLower(Turkish), " ").TrimEnd('.', '!', '?', ' ');
        if (text.Length < 3)
        {
            return [];
        }

        var words = text;
        foreach (var (wrong, right) in Words)
        {
            words = wrong.Replace(words, right);
        }

        words = Fuzzy(words);

        var list = new List<string>();
        if (words != text)
        {
            list.Add(words);
        }

        if (Verb(words) is { } verb && verb != words)
        {
            list.Add(verb);
        }

        return list;
    }

    /// <summary>Kilit sözcüğe birkaç harf uzak sözcük o sözcük sayılır; ek korunur ("konometreyi" → "kronometreyi").</summary>
    private static string Fuzzy(string text)
    {
        var words = text.Split(' ');
        for (var index = 0; index < words.Length; index++)
        {
            var word = words[index];
            foreach (var (key, allowed) in Keys)
            {
                if (word.StartsWith(key, StringComparison.Ordinal) || word.Length < key.Length - allowed)
                {
                    continue;
                }

                // Sözcüğün başından anahtara en yakın parça; eşitlikte uzun olan (ek daha az sayılır).
                var best = (Length: 0, Distance: int.MaxValue);
                for (var length = Math.Max(3, key.Length - 2); length <= Math.Min(word.Length, key.Length + 1); length++)
                {
                    var distance = Distance(word[..length], key);
                    if (distance < best.Distance || (distance == best.Distance && length > best.Length))
                    {
                        best = (length, distance);
                    }
                }

                if (best.Distance <= allowed)
                {
                    words[index] = key + word[best.Length..];
                    break;
                }
            }
        }

        return string.Join(' ', words);
    }

    private static int Distance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            }

            previous = current;
        }

        return previous[b.Length];
    }

    /// <summary>Cümle sonundaki fiil: emir ya da birinci şahıs olması gerekirken duyulan biçim.</summary>
    private static string? Verb(string text)
    {
        var at = text.LastIndexOf(' ');
        if (at < 0)
        {
            return null;
        }

        var head = text[..(at + 1)];
        var last = text[(at + 1)..];
        var fixedVerb = last switch
        {
            "harcadın" or "harcadı" or "harcadır" => "harcadım",
            "hatırlatın" or "hatırlardı" or "hatırlatır" => "hatırlat",
            // "Bunu hatırla" hafızaya yazmaktır; yalnızca bir zaman söylendiyse hatırlatma sayılır.
            "hatırla" or "hatırlar" when TimeWord().IsMatch(text) => "hatırlat",
            "okur" => "oku",
            "kuru" or "kuş" or "kus" => "kur",
            "ekli" => "ekle",
            "odakla" or "odaklar" or "odaklanır" => "odaklan",
            "kut" => "kur",
            "durduk" or "durdu" => "durdur",
            "açın" or "ağaç" => "aç",
            "yapı" => "yap",
            // "Annem aradı", "kargo geldi" gerçekten başkasından söz eder; onlar düzeltilmez.
            // "Seni kim yaptı?" bir sorudur: "seni kim yaptım" olunca "seni kim" diye bir alışkanlık işaretleniyordu.
            _ when last.Length > 3 && PastThirdPerson().IsMatch(last) && !Someone().IsMatch(text) && !Question().IsMatch(text) => last + "m",
            // "Kitap okudun" → "okudum"; "sen" ile başlayan söz gerçekten karşıdakine söylenmiştir.
            _ when last.Length > 4 && PastSecondPerson().IsMatch(last) && !text.StartsWith("sen ", StringComparison.Ordinal) && !Question().IsMatch(text)
                => last[..^1] + "m",
            _ => null
        };
        return fixedVerb is null ? null : head + fixedVerb;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\d|\b(?:saat|yarın|bugün|akşam|sabah|öğle|gece|dakika|saniye|sonra|pazartesi|salı|çarşamba|perşembe|cuma|cumartesi|pazar|on|onda|dokuzda|sekizde)\b")]
    private static partial Regex TimeWord();

    [GeneratedRegex(@"^\s*(yarı)m saat (?=\d{1,2}(?:[:.]\d{2})?'?[dt][ae]\b|\d{1,2}[:.]\d{2}\b|(?:on|on bir|on iki|dokuz|sekiz|yedi|altı|beş|dört|üç|iki|bir)(?:da|de|ta|te)\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HalfHourClock();

    [GeneratedRegex(@"^(?:annem|babam|eşim|kızım|oğlum|ablam|abim|ağabeyim|kardeşim|patronum|müdürüm|yöneticim|hocam|arkadaşım|sevgilim|komşum|o|biri|birisi|kargo|paket|\p{L}+(?:'|’)(?:[ıiuü]n|n[ıiuü]n)?)\b")]
    private static partial Regex Someone();

    /// <summary>"okudu", "tamamladı", "bitirdi", "yaptı": duyulan üçüncü şahıs; komutlarda kullanıcı kendinden söz eder.</summary>
    [GeneratedRegex(@"\b(?:kim|kimi|kime|kimin|neden|niye|niçin|nasıl|nerede|nereden|nereye|hangi)\b")]
    private static partial Regex Question();

    [GeneratedRegex(@"[dt][ıiuü]$")]
    private static partial Regex PastThirdPerson();

    [GeneratedRegex(@"[dt][ıiuü]n$")]
    private static partial Regex PastSecondPerson();
}
