using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Sesli okuma: önündeki sayfa ya da belge cümlelere bölünür ve yaklaşık bir dakikalık bloklar halinde okunur; "okumaya
/// devam" kaldığı yerden sürdürür, "dur" keser. Metin yerel sesle okunur, bilgisayardan çıkmaz.
/// </summary>
public static partial class ReadAloud
{
    /// <summary>Bir blokta en fazla bu kadar harf (~1 dakika konuşma).</summary>
    public const int BlockCharacters = 900;

    /// <summary>Okunacak cümleler: boş satırlar, sayfa numaraları ve tek sözcüklük artıklar atılır.</summary>
    public static IReadOnlyList<string> Sentences(string text)
    {
        // Sayfa numarası gibi tek başına duran satırlar birleştirilmeden önce atılır.
        var lines = text.ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0 && !PageNumber().IsMatch(line));
        return [.. SentenceEnd().Split(Spaces().Replace(string.Join(' ', lines), " ").Trim())
            .Select(sentence => sentence.Trim())
            .Where(sentence => sentence.Length > 2 && sentence.Contains(' ', StringComparison.Ordinal))];
    }

    /// <summary><paramref name="from"/>'dan başlayan blok: en az bir cümle, en fazla <see cref="BlockCharacters"/> harf.</summary>
    public static IReadOnlyList<string> Block(IReadOnlyList<string> sentences, int from)
    {
        var block = new List<string>();
        var length = 0;
        for (var index = from; index < sentences.Count; index++)
        {
            if (block.Count > 0 && length + sentences[index].Length > BlockCharacters)
            {
                break;
            }

            block.Add(sentences[index]);
            length += sentences[index].Length;
        }

        return block;
    }

    [GeneratedRegex(@"(?<=[.!?…])\s+(?=\p{Lu}|\d|[""“'])")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?:sayfa|page)?\s*\d+\s*(?:/\s*\d+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex PageNumber();
}
