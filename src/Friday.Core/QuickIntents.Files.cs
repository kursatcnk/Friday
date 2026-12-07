using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// "Masaüstündeki ödev pdf'ini aç", "son indirdiğim pdf'i aç", "ödev klasörünü aç": dil modeline gitmeden aranıp açılır.
/// Eskiden model bunun için 20-30 sn düşünüyordu; dosyayı bulup açmak yarım saniye.
/// </summary>
public static partial class QuickIntents
{
    private static readonly HashSet<string> NotAName = ["bu", "şu", "o", "bunu", "şunu", "onu", "yeni", "boş", "bir", "kopyaladığım", "açık", "önümdeki"];

    private static QuickCommand? FileOpen(string sentence)
    {
        if (FileOpenTail().Match(sentence) is not { Success: true } tail)
        {
            return null;
        }

        var head = tail.Groups["h"].Value.Trim();
        var folder = "";
        if (FileOpenPlace().Match(head) is { Success: true } place)
        {
            var where = place.Groups["f"].Value;
            folder = where.StartsWith("indir", StringComparison.Ordinal) || where.Contains("indirdiğim", StringComparison.Ordinal) ? "indirilenler"
                : where.StartsWith("belge", StringComparison.Ordinal) ? "belgeler"
                : "masaustu";
            head = head[place.Length..].Trim();
        }

        var words = head.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var kindWord = tail.Groups["k"].Value;
        // "ödev word dosyasını aç": tür adı sözcüklerin sonundaysa tür odur.
        if (kindWord is "dosya" or "belge" && words.Count > 0 && words[^1] is "pdf" or "word" or "excel" or "powerpoint" or "sunum")
        {
            kindWord = words[^1];
            words.RemoveAt(words.Count - 1);
        }

        if (words is ["son"] or ["en", "son"])
        {
            words.Clear();
        }

        if (words.Count > 3 || words.Any(NotAName.Contains) || (words.Count == 0 && (folder.Length == 0 || kindWord == "klasör")))
        {
            return null;
        }

        var name = string.Join(' ', words);
        if (kindWord == "klasör")
        {
            return Command("klasor_ac", ("ad", name), ("klasor", folder));
        }

        var kind = kindWord switch { "powerpoint" => "sunum", "dosya" or "belge" => "", _ => kindWord };
        return Command("dosya_bul", ("arama", name), ("tur", kind), ("klasor", folder), ("ac", "evet"));
    }

    [GeneratedRegex(@"^(?<h>.*?)\s*\b(?<k>pdf|word|excel|powerpoint|sunum|belge|dosya|klasör)(?:['’]?\p{L}*)? aç$")]
    private static partial Regex FileOpenTail();

    // Whisper "masa üstü"nü sık sık "masal üstü" yazıyor.
    [GeneratedRegex(@"^(?<f>(?:masal? ?üstü|masaüstü)(?:ndeki|nde(?: bulunan| olan| duran)?)|indirilenler(?:deki|de(?: bulunan| olan)?)|(?:en )?son indirdiğim|indirdiğim|belgelerim?(?:deki|de(?: bulunan| olan)?))(?= |$)")]
    private static partial Regex FileOpenPlace();
}
