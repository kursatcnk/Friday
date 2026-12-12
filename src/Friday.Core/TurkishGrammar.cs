using System.Globalization;

namespace Friday.Core;

/// <summary>Hazır cümle kurarken gereken küçük Türkçe kuralları: bulunma eki, liste bağlama, süre okuma.</summary>
public static class TurkishGrammar
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private const string BackVowels = "aıou";
    private const string FrontVowels = "eiöü";
    private const string Voiceless = "çfhkpsşt";

    /// <summary>Özel ada bulunma eki: İstanbul'da, İzmir'de, Kars'ta, Eskişehir'de, Tokat'ta.</summary>
    public static string Locative(string name)
    {
        var word = name.Trim();
        if (word.Length == 0)
        {
            return word;
        }

        var lower = word.ToLower(Turkish);
        var vowel = lower.LastOrDefault(letter => BackVowels.Contains(letter) || FrontVowels.Contains(letter));
        var back = vowel == default || BackVowels.Contains(vowel);
        var hard = Voiceless.Contains(lower[^1]);
        return $"{word}'{(hard ? "t" : "d")}{(back ? "a" : "e")}";
    }

    /// <summary>"a", "a ve b", "a, b ve c".</summary>
    public static string Join(IReadOnlyList<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        _ => string.Join(", ", items.Take(items.Count - 1)) + " ve " + items[^1]
    };

    /// <summary>Dakika cinsinden süreyi okunur hale getirir: 0,5 → "30 saniye", 90 → "1 saat 30 dakika".</summary>
    public static string Duration(double minutes)
    {
        var total = TimeSpan.FromMinutes(minutes);
        if (total.TotalMinutes < 1)
        {
            return $"{Math.Max(1, Math.Round(total.TotalSeconds)).ToString(CultureInfo.InvariantCulture)} saniye";
        }

        var hours = (int)total.TotalHours;
        var rest = (int)Math.Round(total.TotalMinutes - (hours * 60));
        return (hours, rest) switch
        {
            (0, _) => $"{rest} dakika",
            (_, 0) => $"{hours} saat",
            _ => $"{hours} saat {rest} dakika"
        };
    }

    /// <summary>Cümlenin ilk harfini büyütür (Türkçe kurallarıyla: "ışık" → "Işık").</summary>
    public static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpper(text[0], Turkish) + text[1..];

    /// <summary>"çamaşırı", "toplantıyı" gibi belirtme hâlindeki nesne mi?</summary>
    public static bool IsAccusative(string phrase) =>
        phrase.Trim().Length > 3 && "ıiuü".Contains(phrase.Trim()[^1]);

    /// <summary>
    /// Birinci tekil iyelik eki alabilen sık adlar (sadeleşmemiş, ünsüz yumuşamasıyla): "annemi", "ilacımı", "oğlumu".
    /// Genel bir kural "kalemi"ni (kalem+i) "kaleni" yapardı; yalnızca bu adlarda ek kesin iyeliktir.
    /// </summary>
    private static readonly string[] Possessed =
    [
        "anne", "baba", "eş", "kız", "oğl", "abla", "abi", "ağabey", "kardeş", "patron", "müdür", "doktor", "dişçi", "hoca",
        "öğretmen", "ilac", "ilaç", "hap", "araba", "telefon", "bilgisayar", "anahtar", "cüzdan", "gözlüğ", "çanta", "ev",
        "sevgili", "arkadaş", "komşu", "teyze", "dayı", "amca", "hala", "nine", "dede", "kedi", "köpeğ", "köpek",
        "randevu", "toplantı", "ders", "ödev", "sınav", "maaş", "kira", "fatura", "mesai", "yönetici", "sprint"
    ];

    private static readonly Dictionary<string, string> Pronouns = new(StringComparer.Ordinal)
    {
        ["ben"] = "sen", ["benim"] = "senin", ["bende"] = "sende", ["bana"] = "sana", ["beni"] = "seni", ["benden"] = "senden"
    };

    /// <summary>
    /// Hafıza bilgisi kullanıcının kendi ağzından yazılır ("Pazartesi akşamları ödevlerimi yapıyorum"); Friday bunu sesli
    /// okurken ikinci şahsa çevirir: "Pazartesi akşamları ödevlerini yapıyorsun". İyelikler <see cref="ToYou"/> ile,
    /// cümlenin ya da yan cümlenin sonundaki fiil şimdiki ve geniş zaman ekiyle çevrilir ("dolduruyorum" → "dolduruyorsun",
    /// "içerim" → "içersin"); tanınmayan sözcük olduğu gibi kalır.
    /// </summary>
    public static string FactToYou(string text)
    {
        var words = ToYou(text).Split(' ');
        for (var index = 0; index < words.Length; index++)
        {
            var word = words[index];
            var core = word.TrimEnd('.', ',', ';', '!', '?');
            var tail = word[core.Length..];
            var lower = core.ToLower(Turkish);
            if (Pronouns.TryGetValue(lower, out var pronoun))
            {
                words[index] = (char.IsUpper(core[0]) ? Capitalize(pronoun) : pronoun) + tail;
                continue;
            }

            if (tail.Length == 0 && index < words.Length - 1)
            {
                continue;
            }

            if (lower.Length > 6 && lower.EndsWith("yorum", StringComparison.Ordinal))
            {
                words[index] = core[..^2] + "sun" + tail;
            }
            else if (lower.Length > 6 && lower.EndsWith("yoruz", StringComparison.Ordinal))
            {
                words[index] = core[..^2] + "sunuz" + tail;
            }
            else if (lower.Length > 5 && lower[^3] == 'r' && lower[^1] == 'm' && "ıiuü".Contains(lower[^2]))
            {
                words[index] = core[..^2] + "s" + core[^2] + "n" + tail;
            }
        }

        return string.Join(' ', words);
    }

    /// <summary>
    /// Kullanıcının kendi ağzından söylediği bir metni Friday'in ağzına çevirir: "dişçiyi aramamı" → "dişçiyi aramanı",
    /// "akşam ilacımı" → "akşam ilacını", "annemi ara" → "anneni ara". Hatırlatma kurulurken ve çalınca "Dişçiyi aramamı
    /// unutma" yerine "Dişçiyi aramanı unutma" denir. Kayıtlı metin değişmez.
    /// </summary>
    public static string ToYou(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        var words = text.Split(' ');
        for (var index = 0; index < words.Length; index++)
        {
            // "gitmem gerektiğini", "aramam lazım olduğunu" → "gitmen gerektiğini", "araman lazım olduğunu".
            var next = index + 1 < words.Length ? words[index + 1].ToLower(Turkish) : "";
            var lower = words[index].ToLower(Turkish);
            if (lower.Length > 4 && (lower.EndsWith("mam", StringComparison.Ordinal) || lower.EndsWith("mem", StringComparison.Ordinal))
                && (next.StartsWith("gerek", StringComparison.Ordinal) || next.StartsWith("lazım", StringComparison.Ordinal)))
            {
                words[index] = words[index][..^1] + "n";
                continue;
            }

            words[index] = YouWord(words[index]);
        }

        return string.Join(' ', words);
    }

    /// <summary>
    /// Hatırlatma onayı: "Tamam, yarın 15:00'te süt almaya gitmeni hatırlatırım." Eylem adı ("gitmek") nesne olur
    /// ("gitmeni"), zaten nesne olan ("aramanı", "ilacını") aynen kalır; düz bir ad ("okul", "dişçi") için iki nokta
    /// kullanılır ("Tamam, salı 10:25'te hatırlatırım: okul."). Eskiden "yarın 15:00 Süt almaya gitmek hatırlatırım" deniyordu.
    /// </summary>
    public static string RemindSentence(string when, string subject)
    {
        var text = LowerFirst(subject.Trim().TrimEnd('.'));
        if (text.Length == 0)
        {
            return $"Tamam, {when} haber veririm.";
        }

        var words = text.Split(' ');
        var last = words[^1].ToLower(Turkish);
        if (last.Length > 4 && (last.EndsWith("mek", StringComparison.Ordinal) || last.EndsWith("mak", StringComparison.Ordinal)))
        {
            words[^1] = words[^1][..^1] + (last.EndsWith("mek", StringComparison.Ordinal) ? "ni" : "nı");
            return $"Tamam, {when} {string.Join(' ', words)} hatırlatırım.";
        }

        return IsObject(last) ? $"Tamam, {when} {text} hatırlatırım." : $"Tamam, {when} hatırlatırım: {text}.";
    }

    /// <summary>"aramanı", "gitmeni", "ilacını", "faturayı": belirtme durumunda, "hatırlatırım"ın nesnesi olabilir.</summary>
    private static bool IsObject(string word) =>
        word.Length > 4 && (word.EndsWith("manı", StringComparison.Ordinal) || word.EndsWith("meni", StringComparison.Ordinal)
            || word.EndsWith("mayı", StringComparison.Ordinal) || word.EndsWith("meyi", StringComparison.Ordinal)
            || word.EndsWith("ını", StringComparison.Ordinal) || word.EndsWith("ini", StringComparison.Ordinal)
            || word.EndsWith("unu", StringComparison.Ordinal) || word.EndsWith("ünü", StringComparison.Ordinal)
            || word.EndsWith("ayı", StringComparison.Ordinal) || word.EndsWith("eyi", StringComparison.Ordinal));

    /// <summary>Cümle içine alınan metnin ilk harfi küçülür; özel ad ("Ela'yı ara") ve kısaltma ("KDV") korunur.</summary>
    public static string LowerFirst(string text)
    {
        if (text.Length < 2 || !char.IsUpper(text[0]))
        {
            return text;
        }

        var first = text.Split(' ')[0];
        if (first.Contains('\'') || first.Contains('’') || (first.Length > 1 && first.All(letter => !char.IsLetter(letter) || char.IsUpper(letter))))
        {
            return text;
        }

        return char.ToLower(text[0], Turkish) + text[1..];
    }

    private static string YouWord(string word)
    {
        var lower = word.ToLower(Turkish);
        // Eylem adı + iyelik + belirtme: "aramamı", "gitmemi", "ödememi".
        if (lower.Length > 5 && lower != "tamamı" && (lower.EndsWith("mamı", StringComparison.Ordinal) || lower.EndsWith("memi", StringComparison.Ordinal)))
        {
            return word[..^2] + "n" + word[^1];
        }

        foreach (var stem in Possessed)
        {
            if (!lower.StartsWith(stem, StringComparison.Ordinal))
            {
                continue;
            }

            var at = stem.Length;
            if (lower.Length > at + 3 && (lower[at..].StartsWith("lar", StringComparison.Ordinal) || lower[at..].StartsWith("ler", StringComparison.Ordinal)))
            {
                at += 3;
            }

            var vowelEnd = BackVowels.Contains(lower[at - 1]) || FrontVowels.Contains(lower[at - 1]);
            if (vowelEnd && at < lower.Length && lower[at] == 'm')
            {
                return word[..at] + "n" + word[(at + 1)..];
            }

            if (!vowelEnd && at + 1 < lower.Length && "ıiuü".Contains(lower[at]) && lower[at + 1] == 'm')
            {
                return word[..(at + 1)] + "n" + word[(at + 2)..];
            }
        }

        return word;
    }
}
