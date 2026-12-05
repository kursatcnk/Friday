using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Kendi kendine öğrenme komutları: "kendini eğit", "öğrenme durumu". "Neler öğrendin" Öğrendikleri raporudur
/// (ogrendiklerin); öğrenilen söyleyişler o rapora da eklenir.
/// </summary>
public static partial class QuickIntents
{
    private static QuickCommand? LearningCommand(string text)
    {
        var sentence = AddressAnyCase().Replace(text.Trim().TrimEnd('.', '!', '?', ' ').ToLower(Turkish), "").Trim();
        if (LearnRequest().IsMatch(sentence))
        {
            return Command("ogrenme", ("islem", "egit"));
        }

        return LearnedRequest().IsMatch(sentence) ? Command("ogrenme", ("islem", "durum")) : null;
    }

    [GeneratedRegex(@"^(şimdi |hadi |lütfen )?(kendini|kendi kendini|modelini|niyet modelini) (eğit|geliştir|güncelle|çalıştır)( bakalım| hadi| lütfen)?$|^(şimdi |hadi )?(öğrendiklerini|kaçırdıklarını) (çalış|öğren)$|^şimdi öğren$")]
    private static partial Regex LearnRequest();

    [GeneratedRegex(@"^(bu hafta )?kendi kendine (ne|neler) öğrendin( bakalım)?$|^öğrenme durumu(n)?( ne| nasıl)?$|^kendi kendine öğrenme( durumu)?( ne| nasıl)?$")]
    private static partial Regex LearnedRequest();
}
