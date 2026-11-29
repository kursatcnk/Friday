using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>
/// Steam kütüphanesi: "steamde güncellemem gereken oyunlar hangileri", "en çok yer kaplayan oyunlarım", "en son ne oynadım",
/// "uzun süredir oynamadığım oyunlar", "steamde hangi oyunlar yüklü". Cevap Steam'in kendi dosyalarından okunur.
/// </summary>
public static partial class QuickIntents
{
    private static QuickCommand? Steam(string sentence)
    {
        if (!GameWord().IsMatch(sentence) || NotGameQuestion().IsMatch(sentence))
        {
            return null;
        }

        var action = sentence switch
        {
            _ when GameUpdate().IsMatch(sentence) => "guncelleme",
            _ when GameIdle().IsMatch(sentence) => "oynanmayan",
            _ when GameLast().IsMatch(sentence) => "son",
            _ when GameSize().IsMatch(sentence) => "buyuk",
            _ when GameInstalled().IsMatch(sentence) => "yuklu",
            _ => ""
        };
        return action.Length > 0 ? Command("steam", ("islem", action)) : null;
    }

    [GeneratedRegex(@"\bsteam|\boyun")]
    private static partial Regex GameWord();

    /// <summary>Masa düzeni ("oyun masası"), oyun önerisi ve oynama davetleri Steam sorusu değildir.</summary>
    [GeneratedRegex(@"oyun masa|oyun modu|oyun öner|oyun oynayalım|oyun oyna(?:sana|r mısın)|bir oyun|oyun düzeni")]
    private static partial Regex NotGameQuestion();

    [GeneratedRegex(@"güncelle|update")]
    private static partial Regex GameUpdate();

    [GeneratedRegex(@"(?:oynamadığım|açmadığım|oynamıyorum|unuttuğum|kullanmadığım) oyun")]
    private static partial Regex GameIdle();

    [GeneratedRegex(@"en son (?:hangi oyun\p{L}*|ne) (?:oynadım|açtım)|en son oynadığım oyun|son oynadığım oyun")]
    private static partial Regex GameLast();

    [GeneratedRegex(@"oyun\p{L}* (?:ne kadar|kaç gb|kaç giga)|(?:en büyük|en çok yer kaplayan|en fazla yer kaplayan|en ağır) oyun|oyun\p{L}* (?:çok )?yer kaplıyor|oyun\p{L}* boyut")]
    private static partial Regex GameSize();

    [GeneratedRegex(@"(?:yüklü|kurulu|bilgisayardaki|bilgisayarımdaki) oyun|hangi oyun\p{L}* (?:var|yüklü|kurulu)|kaç oyun\p{L}* (?:var|yüklü)|steam\p{L}*['’]?\p{L}* (?:ne var|neler var|hangi oyun|kütüphane|oyun\p{L}*(?: neler)?$)|oyunlarımı (?:listele|say|söyle)")]
    private static partial Regex GameInstalled();
}
