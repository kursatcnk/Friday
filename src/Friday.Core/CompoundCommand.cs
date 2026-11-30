using System.Globalization;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Birleşik bir komutun parçası: o parçanın tek başına söylenişi ve tanınan komut.</summary>
public sealed record CompoundPart(string Text, QuickCommand Command);

/// <summary>
/// Birleşik komutlar: "market listeme süt ekle, yarın 9'da dişçiyi aramamı hatırlat ve dolar kaç", "Spotify'ı açıp sesi
/// kıs", "Chrome'u ve Spotify'ı aç". Her parça tek başına bir hızlı komutsa parçalar sırayla, dil modeli beklenmeden
/// yapılır. Eskiden böyle bir cümle hızlı yola uymadığı için ajan moduna gidiyordu: ölçümde üç parçalı bir istekte ilk
/// cümle 23,6 sn sürdü, hatırlatma yerine iş eklendi, kur hiç sorulmadı.
/// Cümle bağlaçlardan ("ve", "sonra", "ardından", virgül, "-ıp/-ip" ulacı) atomlara bölünür; atomlar bitişik gruplara
/// her türlü ayrılarak (en fazla 6 atom, 32 bölünüş) her grubu tek başına tanınan en çok parçalı bölünüş seçilir.
/// Böylece "10 dakika sonra çayı hatırlat ve dolar kaç" içindeki "sonra" yanlışlıkla bölmez: o bölünüşün bir parçası
/// tanınmaz, "10 dakika sonra çayı hatırlat" bütün olarak tanınır.
/// </summary>
public static partial class CompoundCommand
{
    /// <summary>Bir istekte en fazla bu kadar komut.</summary>
    public const int MaxParts = 4;

    private const int MaxAtoms = 8;

    /// <summary>
    /// Tanınmayan parçanın komutu: hızlı yolda yapılamaz, mesajın geri kalanıyla birlikte dil modeline gider
    /// ("yarın 9'da dişçim var unutmayayım, … market listesine ekmek ekle": liste hemen eklenir, gerisi modele).
    /// </summary>
    public static QuickCommand ForModel { get; } = new("model", new Dictionary<string, string>());

    /// <summary>Kayıt değiştiren komutlar: tanınmayan parçalarla yan yana tek başına bile güvenle yapılır.</summary>
    private static readonly HashSet<string> Records = new(StringComparer.Ordinal)
    {
        "liste", "hatirlatici", "kosullu_hatirlatici", "not", "harcama", "yapilacak", "yapilacaklar", "aliskanlik", "ajanda_ekle",
        "ajanda_toplu", "zamanlayici", "hatirla", "rahatsiz_etme", "ritim",
    };

    /// <summary>Serbest metinli komutun metni bir paragraf mı (birden çok cümle ya da virgüllü uzun anlatım)?</summary>
    public static bool Swallowed(QuickCommand? whole) =>
        whole is { Tool: "hatirlatici" or "kosullu_hatirlatici" or "yapilacaklar" or "yapilacak" or "zamanlayici" or "ajanda_ekle" }
        && (whole.Arguments.GetValueOrDefault("metin") ?? whole.Arguments.GetValueOrDefault("not") ?? "") is { Length: > 45 } text
        && Boundary().Count(text) >= 1;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Serbest metin alan komutlar: bütün cümle bunlardan birine uyuyorsa "ve" büyük olasılıkla metnin parçasıdır
    /// ("hatırlat bana süt ve ekmek al", "not al: toplantı perşembe ve cuma"); cümle bölünmez.
    /// </summary>
    private static readonly HashSet<string> FreeText = new(StringComparer.Ordinal)
    {
        "not", "hatirlatici", "kosullu_hatirlatici", "yaz", "kisaltma", "liste", "yapilacaklar", "hatirla", "eposta_taslagi",
        "internette_ara", "bilgi", "web_ara", "ozel_komut", "zamanlayici", "kontrol_listesi", "gunluk"
    };

    /// <summary>
    /// Cümle birden çok hızlı komutsa parçaları; değilse null. <paramref name="whole"/> bütün cümlenin tek komut olarak
    /// tanınışıdır: serbest metinli bir komutsa ona dokunulmaz, değilse (ör. "sesi kıs sonra müziği durdur" yalnızca
    /// "müziği durdur" diye tanınmış olabilir) birleşik okuma öne geçer.
    /// </summary>
    public static IReadOnlyList<CompoundPart>? Split(string text, QuickCommand? whole, Func<string, QuickCommand?> match)
    {
        if (whole is { Tentative: false } && FreeText.Contains(whole.Tool) && !Swallowed(whole) && !IgnoresMost(text, whole))
        {
            return null;
        }

        var atoms = Atoms(text);
        if (Distributed(atoms, match) is { } spread)
        {
            return spread;
        }

        if (atoms.Count < 2 || atoms.Count > MaxAtoms)
        {
            return null;
        }

        // Paylaşılan fiil: "Chrome'u ve Spotify'ı aç" → "Chrome'u aç", "Spotify'ı aç".
        var verb = atoms[^1].Alone.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [_, .., var last] ? last : null;
        var cache = new Dictionary<string, CompoundPart?>(StringComparer.Ordinal);
        CompoundPart? Part(int from, int to)
        {
            var spoken = Join(atoms, from, to);
            if (!cache.TryGetValue(spoken, out var part))
            {
                part = Accept(spoken, match(spoken), whole is null);
                // Birkaç atomluk grup, son atomu tek başına aynı komutu veriyorsa baştaki atomları yutmuştur ("akşam annemi
                // aramam lazım, market listesine ekmek ekle" → yalnızca liste): grup sayılmaz, baştakiler ayrı ele alınır.
                if (part is not null && from < to && match(atoms[to].Alone) is { } tail && tail.Tool == part.Command.Tool
                    && tail.Arguments.Count == part.Command.Arguments.Count
                    && tail.Arguments.All(pair => part.Command.Arguments.GetValueOrDefault(pair.Key) == pair.Value))
                {
                    part = null;
                }
                // Paylaşılan fiil yalnızca ad öbeklerine: "bugün çok yoruldum" + "hatırlat" bir hatırlatma değildir.
                if (part is null && verb is not null && from == to && to < atoms.Count - 1 && spoken.Split(' ').Length <= 3
                    && !FiniteVerb().IsMatch(spoken) && !verb.StartsWith("hatırlat", StringComparison.Ordinal))
                {
                    // "Markete 150, kahveye 60 lira harcadım": tutarın birimi de paylaşılır ("markete 150 lira harcadım").
                    var completed = char.IsDigit(spoken[^1]) && Unit().Match(atoms[^1].Alone.ToLower(Turkish)) is { Success: true } unit
                        ? $"{spoken} {unit.Groups[1].Value} {verb}"
                        : spoken + " " + verb;
                    part = Accept(completed, match(completed), whole is null);
                }

                cache[spoken] = part;
            }

            return part;
        }

        List<CompoundPart>? best = null;
        var bestScore = (Covered: 0, Recognized: 0, Unknown: 0);
        // Her ara bir sınır olabilir: bit i açıksa atom i ile i+1 arasında bölünür. Tanınmayan tek atomlar dil modeline kalır;
        // en çok atomu tanınan, sonra en çok parçalı, sonra en az tanınmayan bölünüş seçilir.
        for (var mask = 1; mask < 1 << (atoms.Count - 1); mask++)
        {
            var parts = new List<CompoundPart>();
            var start = 0;
            var covered = 0;
            var unknown = 0;
            for (var index = 0; index < atoms.Count && parts is not null; index++)
            {
                if (index == atoms.Count - 1 || (mask & (1 << index)) != 0)
                {
                    if (Part(start, index) is { } part)
                    {
                        parts.Add(part);
                        covered += index - start + 1;
                    }
                    else if (start == index)
                    {
                        parts.Add(new CompoundPart(atoms[index].Original, ForModel));
                        unknown++;
                    }
                    else
                    {
                        parts = null;
                    }

                    start = index + 1;
                }
            }

            var recognized = parts is null ? 0 : parts.Count - unknown;
            if (parts is null || parts.Count < 2 || recognized == 0 || recognized > MaxParts
                || (unknown > 0 && !PartialAllowed(parts)))
            {
                continue;
            }

            var score = (Covered: covered, Recognized: recognized, Unknown: unknown);
            if (best is null || score.Covered > bestScore.Covered
                || (score.Covered == bestScore.Covered && (score.Recognized > bestScore.Recognized
                    || (score.Recognized == bestScore.Recognized && score.Unknown < bestScore.Unknown))))
            {
                best = parts;
                bestScore = score;
            }
        }

        if (best is not null && bestScore.Unknown > 0 && whole is { Tentative: false } && !Swallowed(whole) && !SwallowedAmount(whole) && !FreeText.Contains(whole.Tool))
        {
            // Bütün cümle zaten tek bir komut olarak tanındıysa ("dolar kaç ve neden yükseliyor" değil) yarım bölünüş seçilmez.
            return null;
        }

        // "Dolar ve euro kaç" tek komut olarak zaten ikisini de veriyor: parçaların hepsi aynı araçsa bütün kalır.
        return best is not null && whole is { Tentative: false } && !Swallowed(whole) && !SwallowedAmount(whole) && best.All(part => part.Command.Tool == whole.Tool) ? null : best;
    }

    /// <summary>
    /// Tanınmayan parçalar varken bölünüş yalnızca tanınanlar kayıt değiştiren komutlarsa ya da en az ikiyse yapılır:
    /// "dolar kaç ve neden yükseliyor" bütün kalır (ikinci parça birinciyle ilgili bir soru), "dişçim var unutmayayım, market
    /// listesine ekmek ekle" bölünür.
    /// </summary>
    private static bool PartialAllowed(List<CompoundPart> parts)
    {
        var known = parts.Where(part => part.Command.Tool != ForModel.Tool).ToList();
        return known.Count >= 2 || known.All(part => Records.Contains(part.Command.Tool));
    }

    /// <summary>
    /// "Akşam 7'de spora gideceğim, 6'da yemek yiyeceğim, ikisini de hatırlat": son parçadaki fiil önceki her parçaya uygulanır.
    /// </summary>
    private static List<CompoundPart>? Distributed(List<Atom> atoms, Func<string, QuickCommand?> match)
    {
        if (atoms.Count < 3 || Spread().Match(atoms[^1].Alone.ToLower(Turkish)) is not { Success: true } spread)
        {
            return null;
        }

        var verb = spread.Groups["v"].Value;
        var parts = new List<CompoundPart>();
        // "Bu akşam 7'de spora gideceğim, ondan önce 6'da yemek": gün bölümü söylenmeyen parça kardeşininkini alır (18:00).
        var shared = atoms.Take(atoms.Count - 1).Select(atom => DayPart().Match(atom.Alone.ToLower(Turkish))).FirstOrDefault(found => found.Success)?.Value;
        foreach (var atom in atoms.Take(atoms.Count - 1))
        {
            // "Ondan önce 6'da yemek yemem lazım": sıra sözü zamanın parçası değildir.
            var alone = Ordering().Replace(atom.Alone, "");
            if (shared is not null && !DayPart().IsMatch(alone.ToLower(Turkish)) && BareHour().IsMatch(alone))
            {
                alone = shared + " " + alone;
            }

            var said = verb.StartsWith("listeye", StringComparison.Ordinal) ? $"listeye {alone} ekle" : $"{alone} {verb}";
            if (Accept(said, match(said), false) is not { } part)
            {
                return null;
            }

            parts.Add(part);
        }

        return parts.Count is >= 2 and <= MaxParts ? parts : null;
    }

    /// <summary>
    /// Parça olarak kabul: sohbet sözü değil. "Spotify'ı aç" gibi kesin olmayan komutlar (uygulama bulunamazsa dil
    /// modeline gider) yalnızca bütün cümle hiçbir komuta uymadıysa kabul edilir; yapılamayan parça modele tek başına sorulur.
    /// </summary>
    private static CompoundPart? Accept(string spoken, QuickCommand? command, bool tentativeAllowed) =>
        command is not null && (tentativeAllowed || !command.Tentative) && command.Tool is not ("sohbet" or "serbest_cevap")
        // Bir paragrafı yutmuş ya da "ne zaman?" diye soracak parça birleşik istekte kabul edilmez; mesajla birlikte modele gider.
        && !Swallowed(command) && command.Arguments.GetValueOrDefault("islem") != "sor"
            ? new CompoundPart(spoken, command)
            : null;

    /// <summary>Atom: tek başına söylenişi (ulaç fiil haline getirilmiş) ve cümledeki asıl hali ile ardından gelen bağlaç.</summary>
    private sealed record Atom(string Alone, string Original, string Separator);

    private static List<Atom> Atoms(string text)
    {
        var atoms = new List<Atom>();
        var flat = string.Join(' ', text.Trim().TrimEnd('.', '!', '?').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        // "40 dakika sonra da ocağı kapatmayı": "da" bağlaçtır, zamanlayıcının notuna girmez.
        flat = TimeParticle().Replace(flat, "$1");
        var position = 0;
        foreach (Match boundary in Boundary().Matches(flat))
        {
            if (boundary.Groups["v"].Success)
            {
                // "açıp" → "aç", "ekleyip" → "ekle": parça tek başına emir kipiyle söylenir.
                var word = boundary.Groups["v"].Value;
                var stem = word[..^2];
                if (stem.Length >= 3 && stem[^1] == 'y' && "aeıioöuü".Contains(stem[^2], StringComparison.Ordinal))
                {
                    stem = stem[..^1];
                }

                var end = boundary.Groups["v"].Index + word.Length;
                var before = flat[position..boundary.Groups["v"].Index];
                atoms.Add(new Atom((before + stem).Trim(), flat[position..end].Trim(), flat[end..(boundary.Index + boundary.Length)]));
            }
            else
            {
                atoms.Add(new Atom(flat[position..boundary.Index].Trim(), flat[position..boundary.Index].Trim(), boundary.Value));
            }

            position = boundary.Index + boundary.Length;
        }

        atoms.Add(new Atom(flat[position..].Trim(), flat[position..].Trim(), ""));
        // "…ekle, sonra da 1 saat sonra hatırlat": parçanın başındaki "da" bağlaçtır.
        atoms = [.. atoms.Select(atom => atom with { Alone = LeadingParticle().Replace(atom.Alone, "") })];
        return atoms.Any(atom => atom.Alone.Length == 0) ? [] : atoms;
    }

    /// <summary>Bitişik atomları cümledeki asıl halleriyle birleştirir; son atom tek başına söylenişiyle biter.</summary>
    private static string Join(List<Atom> atoms, int from, int to)
    {
        var text = "";
        for (var index = from; index < to; index++)
        {
            text += atoms[index].Original + atoms[index].Separator;
        }

        return text + atoms[to].Alone;
    }

    /// <summary>Bağlaçlar ve "-ıp/-ip/-up/-üp" ulaçları (ardından boşluk ve devam eden bir söz gelir).</summary>
    [GeneratedRegex(@"^(?:ikisini|üçünü|dördünü|hepsini|bunları|bunların hepsini|ikisi için de|hepsi için)(?: de| da)? (?<v>hatırlat|bana hatırlat|ajandaya ekle|takvime ekle|listeye ekle)$")]
    private static partial Regex Spread();

    [GeneratedRegex(@"^(?:ondan önce|ondan sonra|daha sonra|sonra da|önce de|önce|sonra|bir de|ayrıca)\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Ordering();

    [GeneratedRegex(@"\b(?:bu )?(?:sabah|öğleden sonra|öğlen|akşam|gece)\b")]
    private static partial Regex DayPart();

    [GeneratedRegex(@"^(?:saat )?\d{1,2}(?:[:.]\d{2})?['’]?(?:de|da|te|ta)\b")]
    private static partial Regex BareHour();

    /// <summary>Çekimli fiille biten söz ("yoruldum", "gideceğim", "lazım"): tek başına bir ad öbeği değildir.</summary>
    [GeneratedRegex(@"(?:dım|dim|dum|düm|tım|tim|tum|tüm|yorum|eceğim|acağım|ecek|acak|mış|miş|muş|müş|lazım|gerek)$")]
    private static partial Regex FiniteVerb();

    [GeneratedRegex(@"(?<=[\p{L}'’)])[.!?]+\s+|\s*[,;]\s*(?:(?:ve|sonra|ardından|ayrıca|bir de)\s+)?|\s+(?:ve(?:\s+(?:sonra|ardından))?|ayrıca|bir de)\s+|(?<!\b(?:dakika|saniye|saat|gün|hafta|ay|yıl|biraz|az))\s+(?:sonra|ardından)\s+|(?<=\s|^)(?<v>\p{L}{2,}(?:ıp|ip|up|üp))\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Boundary();

    [GeneratedRegex(@"\b((?:dakika|saat|saniye|gün) (?:sonra|önce)|sabah|akşam|öğlen|öğle|gece|bugün|yarın) (?:da|de)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TimeParticle();

    [GeneratedRegex(@"^(?:da|de)\s+", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingParticle();

    [GeneratedRegex(@"\d\s*(lira|tl|₺)")]
    private static partial Regex Unit();

    /// <summary>
    /// Tek harcamanın açıklaması başka bir tutarı yutmuş mu ("markete 150, kahveye 60 lira harcadım" → açıklama "markete
    /// 150, kahveye")? O zaman parçalara bölünüş, hepsi aynı araç olsa da seçilir.
    /// </summary>
    private static bool IgnoresMost(string text, QuickCommand whole)
    {
        // "Annem yarın öğlen 12'de geliyor, …, 11'de hatırlat. Bir de market listesine çay ve şeker ekle.": bütün mesaj son
        // cümlenin liste komutu sayılıyor, öndeki hatırlatma yutuluyordu. Birden çok cümleli mesajda komutun metni mesajın
        // küçük bir kısmıysa bütün eşleşme bölünmeyi engellemez.
        if (!SentenceBreak().IsMatch(text.Trim()))
        {
            return false;
        }

        var covered = whole.Arguments.Values.Where(value => value.Length > 2).Sum(value => value.Length);
        return covered < text.Length * 0.4;
    }

    [GeneratedRegex(@"[.!?]\s+\p{L}")]
    private static partial Regex SentenceBreak();

    private static bool SwallowedAmount(QuickCommand whole) =>
        whole.Tool == "harcama" && (whole.Arguments.GetValueOrDefault("aciklama") ?? "").Any(char.IsDigit);
}
