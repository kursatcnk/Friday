using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Dönemden kalan bir not; yalnızca sesle sorulunca anlatılır, hiçbir listede görünmez.</summary>
public static partial class SemesterNote
{
    private const byte Key = 0x5A;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string Sealed =
        "aGpobHdraHdoaA5oaWBvY0UfLD8udnoyOy6e6yg2nusjNSgvN3R6HxQcem9vaXZ6mcYoPy4xPzR6AzsqOyN6AD8xO3osP3oKKDU3Ki56F5nmMj80PjMpNjOe" +
        "xTN6Pj8oKTM0MzR6mew+PywzdHoJnus0nus8O3o/NHo8OyA2O3o4P5/Fej47MTMxOzae6zF6ODMoei47NJ7rLp7rN3ojOyo7OTsxKZ7rNGB6Izt6OyB6ODM2" +
        "MzQ/NHo4Myh6IzsqOyN6ID8xmfh6Oyg7OZ7rNJ7reiM7ej47ejgvej6Z7DQ/N3ojOyo7I3ogPzGZ+CM2O3o9PzYzn8UuMyg+M57FMzR6ODMoeiooNTA/IzN0" +
        "egk/NHozMTM0OTN6KT+Z/T80P57FM3opP5n9LjM0dnouOzSe6y6e6zY7NHoqKDUwP3o4PzQzN3R6mcw0OT96ODMoejMxM3o5meY3Nj8jNj96ND96NTY+L57F" +
        "Lzcveiw/ejI7ND0zejMyLjMjOzk7ejk/LDsqeiw/KD4znsUzNzN6OzQ2Oy47OTsxKZ7rNHZ6KZnmKD80MzR6mf01nsUvND47ejk7NDae63o9mewpLj8oMzd6" +
        "IzsqOzk7MSme6zR2eik1NCg7ejI7ND0zeiooNTcqLn02Oyie63ojOyA+nuuexZ7rNJ7reiw/eik1NC85L3o0Oyme6zZ6MyMzNj+fxS4zKD4znsUzNDN2ej80" +
        "eik1ND47ej47ejQ/IzN6MyMzeiM7Ki6e657Fnus3nut6LD96ND8oPz4/eiA1KDY7ND6e657Fnus3nut6KZnsIzY/Iz85PzEpMzR0ehgzKHo+P3oJGxie6gl9" +
        "P3ouPzF6KTsjPDs2nusxejgzKHoKHhx6I5nmMTY/Iz85PzEpMzRhejQ1Li80eiM7KJ7rKZ7reikvNC83Pjs0dnojOyie6yme63o4L3o+NSkjOz47NHo9PzYz" +
        "IzUodEUROyM0OzFgejc7KTuZ5ikumeY0Pj8xM3qZzD4/LHQqPjx0eh8UHHpvb2l6mcYoPy4xPzR6AzsqOyN6AD8xO3osP3oKKDU3Ki56F5nmMj80PjMpNjOe" +
        "xTN6mew+PywzYHoDOyo7I3oAPzE7ehsoOzme63osPyM7egooNTA/KTN6Djs0nusunus3nut0egk/mf0/ND8xemtgejsgejgzNjM0PzR2ejQzn8V6ODMoepnm" +
        "KD8uMT80eiM7KjsjeiA/MZn4ejsoOzme6zSe63o9PyiZ/T8xejgzKHo9mewoPyx6meYgPygzND4/ejk7NDae63o9mewpLj8oNz8xYXo+PygpLj96MS82Njs0" +
        "nus2OzR6IzsjPZ7rNHo7KDuZ/TY7KHpyGTI7Lh0KDnZ6HT83MzQzdnoZNjsvPj96LDh0c3opP5n9MzY/Nz8gdno7KDuZ/XouMj8oPyk7NDszPDUoLjI7LnQ5" +
        "NTd9Pjs0ejgvNi80OzgzNjModHoJP5n9PzQ/MXpoYHojOyo7I3ogPzGZ+D47NHojOyg7KDY7NDsoOzF6OC96PpnsND83ej0/NjOfxS4zKDM2PzR6ODMoepnm" +
        "KJnmNJnmej2Z7CkuPyg3PzF6cjUjLzR2eiM7IJ7rNp7rN3Z6LT84eikzLj8pM3Z6Lj8xKDsoej8+PzR6ODMoejOfxTN6IzsqOzR6NS41NzspIzU0eiM7ej47" +
        "ehQ1Lj84NTUxFhd2eh0/NzM0M3odPzcpdnoZLykuNTd6HQoOejM2P3oxLygvNjs0ejgzKHo7KTMpLjs0c2F6MTU+eiM7IDc7MXo9Pyg/MTc/IHZ6meYomeY0" +
        "meY0epn9Ozae65/FLp7rnsWe6zSe63osP3ojOyo7I3ogPzGZ+DSe6zR6NDspnus2ejEvNjY7NJ7rNj6e657Fnus0nut6PZnsKS4/KDc/MXojPy4/KDYzPjMo" +
        "dHoRmeYon8U7Ljk7NHoJP5n9PzQ/MXpoejM2P3ocKDM+OyN9M3ouOzSe6y6e6yM1KHR6CS80Lzdgej80ejw7IDY7em96PjsxMzE7dno+Pygpeik7Oy4zND4/" +
        "dnooOzQ+Pywvei47ODY1KS80Pjt6Ozae6zQ7NHopnusoOyM7ej2Z7Cg/YXopLzQvN3o+NSkjOyme63oyOyCe6yg2Ozc7MXogNSgvNDYvej4/nsUzNnZ6PjWe" +
        "xSgvPjs0ejsoOyOZ5iB6meYgPygzND4/NHo7NDY7Lp7rNjs4MzYzKGF6Lj8oOTMyPzR6ODMoPyMpPzZ2ej80ejw7IDY7emh6MTOfxTM2MzF6PSgvKnR6CDs0" +
        "Pj8sL2B6ODuexTY7NC6e6z47NHopnusoO3o7Np7rNJ7rKGF6Oz52eik/mf0zNj80eik/mf0/ND8xeiw/ejsoO5n9eiM7ej47eiooNTA/ejs+nut6Izsgnus2" +
        "nusoYXoyPyh6KZ7rKDt6Lj8xepnsnsUoPzQ5MyM/eiM7ej47ei4/MXo9KC84O3o7Iyie6zae6yh2ejM2MXo9PzY/NHo7Np7rKGF6CT+Z/T80PzF6a30+P3o2" +
        "MykuPz4/ej47Mjt6mew0OT96KT+Z/TM2Nz83M5/FejgzKHo7KDuZ/XopP5n9MzYzKGF6aHoxM5/FMzYzMXo9KC8qNjsoei4/MXopnusoO3o7Np7rKGF6KS80" +
        "Lzd6LjsoMzIzND4/NHopNTQoOzEzeikvNC83ei47Nj8qNj8oM3o9P5n9PygpMyA+MyhheikvNC83eiM7Kp7rNjc7Pjs0eiM7NjSe6yA5O3o+NSkjO3ojmeYx" +
        "Nj80MygpP3qZ7D4/LHo+meafxZnmMXoqLzs0epnmID8oMzQ+PzR6Pj+exT8oNj80PjMoMzYzKHR6CS80LzcvNHozmf0/KDOexTNgemtzeh0zKDOfxWB6Oyg7" +
        "mf16Izt6Pjt6Kig1MD96ND8+Myh2ejI7ND0zejMyLjMjOzk7ejk/LDsqeiw/KDMoenI4Myh6MzEzejmZ5jc2P3N0emhzehk7NDae63o9mewpLj8oMzdgejso" +
        "OyOZ5iB6meYgPygzND4/NHo9PyiZ/T8xejgzKHqZ7Cg0PzF6mf07Np7rn8Uunusonus2nusodnopLzQvNy80ejiZ5iOZ5jF6MZ7rKTee63o4Lz4vKHR6aXN6" +
        "Cig1NyoufTY7KGB6Mjs0PTN6Kig1NyoufTY7KHojOyCe6zY+nut2eik1NC85L3ozIzM2P5/FLjMoNz8xejOZ/TM0ejQ/Nj8oej4/nsUzn8UuMygzNj4zdHpu" +
        "c3oeP57FPyg2PzQ+Myg3P2B6ND8jM3ozIzN6IzsqnusjNSh2ejQ/KD8+P3ogNSg2OzSe6yM1KHZ6MTM3MzR6M5/FMzQ/eiM7KDsodHoJMykuPzc/eiOZ5jE2" +
        "PzQ/OT8xei4/MXopOyM8Ozae6zF6Ch4cYHo7PnopNSM7PnZ6meyexSg/NDkzejQvNzsoOyme63pyPSgvKik7ejMxM3oxM5/FM3N2eik/mf0zNj80eik/mf0/" +
        "ND8xdno7KDuZ/XojO3o+O3oqKDUwP3o7Pp7reiw/ejg7nsU2OzQunuspnuthejsoOyOZ5iA+PzR6a7jayWh6PzEoOzR6PZnsKJnmNC6Z5imZ5npymeYoPy4z" +
        "Nj80epnsKDQ/MXqZ/Z7rMS6e6yM2O3o4Myg2MzEuP3NhejEvNjY7NJ7rNjs0epnsKDQ/MXoqKDU3Ki59Njsoeiw/ejGe6yk7ej4/nsU/KDY/ND4zKDc/enI9" +
        "meaZ/TaZ5nosP3ogOyOe6zx6I5nsNDY/KHNhegk/mf0/ND8xemh6M5n9MzR6Mjs0PTN6IzsqOyN6ID8xmfh6Oyg7mf02Oyie6zSe6zR6Mjs0PTN6Ozc7mf02" +
        "O3oxLzY2OzSe6zY+nuuexZ7rdHoeNSkjO3o7Pp7rehU+PywFGz4JNSM7PgUbKDs5DD8jOwooNTA/Gz4zdCo+PHo1Njc7Np7reiw/egkbGJ7qCX0uPzEzepns" +
        "Pj8sejs2OzSe6zQ7eiOZ5jE2PzQ3PzYzYXo9KC8qepn9Ozae65/FNzs2Oyie6zQ+O3ozMTN6meYjP3o+P3ojmeYxNj8odHoJNTR6I5nmMTY/Nz9gemhoehso" +
        "Ozae6zF6aGpobHZ6KTs7LnpoaWBvY3R6Hj+exT8oNj80PjMoNz9geimZ7CA2meZ6KS80Lzd6LD96OTs0Np7rej2Z7CkuPygzN3ojmeYgPj96b2p2eiOZ5jE2" +
        "PzQ/NHoKHhx6I5nmID4/em9qdEWZzD4/LHQqPjw=";

    private static readonly Lazy<string[]> Parts = new(() =>
    {
        var bytes = Convert.FromBase64String(Sealed);
        for (var index = 0; index < bytes.Length; index++)
        {
            bytes[index] ^= Key;
        }

        return Encoding.UTF8.GetString(bytes).Split('\u001F');
    });

    private static DateTime Due => DateTime.ParseExact(Parts.Value[0], "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Model bağlamına giden ayrıntı: devam soruları ("dosya adı nasıl olmalı?") buradan cevaplanır.</summary>
    public static string Details => Parts.Value[2];

    /// <summary>Masaüstündeki dosyanın adı ("PDF'ini aç" denince açılır).</summary>
    public static string FileName => Parts.Value[3];

    /// <summary>"Üretken yapay zeka ödevinin PDF'ini aç", "ENF 553 ödevini açar mısın": özet değil, dosyanın kendisi.</summary>
    public static bool IsOpenAsked(string text)
    {
        var said = Clean(text);
        // Ders adı söylenmeden "Ödev PDF'i aç", "Ödevi aç" da bu dosyadır (eskiden masaüstündeki en yeni PDF açılıyordu).
        if (Command().IsMatch(said))
        {
            return false;
        }

        return IsPlainOpen(said) || (Course().IsMatch(said) && said.Contains("ödev", StringComparison.Ordinal) && Open().IsMatch(said));
    }

    /// <summary>
    /// Sözcük sırasına bakılmaz: cümlede "ödev" ve "aç/göster" varsa, geri kalan her sözcük de yalnızca yer, dosya türü
    /// ya da nezaket sözüyse ("Masa üstünde bulunan ödev PDF dosyasını açar mısın?") istenen bu dosyadır. Başka bir
    /// konu adı ("bilişim hukuku ödevini aç") ya da başka bir şey ("ödev için müzik aç") varsa değildir.
    /// </summary>
    private static bool IsPlainOpen(string said)
    {
        var homework = false;
        var open = false;
        foreach (var word in said.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.StartsWith("ödev", StringComparison.Ordinal))
            {
                homework = true;
            }
            else if (OpenWord().IsMatch(word))
            {
                open = true;
            }
            else if (!Filler().IsMatch(word))
            {
                return false;
            }
        }

        return homework && open;
    }

    [GeneratedRegex(@"^(?:aç(?!ıkla)\p{L}*|göster\p{L}*)$")]
    private static partial Regex OpenWord();

    [GeneratedRegex(@"^(?:p|d|f|pdf\p{L}*|pf\p{L}*|dosya\p{L}*|belge\p{L}*|i|ı|ini|ni|yi|imi|imin|olan\p{L}*|bulunan|duran|şu|o|bu|benim|bana|lütfen|hey|friday|masaüstü\p{L}*|masa|üst\p{L}*|adlı|isimli|ismi|adı|diye|mi|mı|mısın|misin|musun|bir|ver|üretken|yapay|zeka|zekâ|enf|553|prompt|mühendisliği|ders\p{L}*|hemen|şimdi|de|da|ki)$")]
    private static partial Regex Filler();


    /// <summary>Sesli cevap; sondaki cümle bugüne göre kalan günü söyler.</summary>
    public static string Spoken(DateTime now)
    {
        var due = Due;
        var days = (due.Date - now.Date).Days;
        var when = $"{due.ToString("d MMMM", Turkish)} saat {due.ToString("HH:mm", CultureInfo.InvariantCulture)}";
        var deadline = days switch
        {
            < 0 => $"Son yükleme tarihi {when} idi, geçti.",
            0 when now > due => $"Son yükleme bu gece {due.ToString("HH:mm", CultureInfo.InvariantCulture)} idi, geçti.",
            0 => $"Son yükleme bu gece {due.ToString("HH:mm", CultureInfo.InvariantCulture)}, bugün son gün.",
            1 => $"Son yükleme yarın, {when}.",
            _ => $"Son yükleme {when}; {days} gün kaldı."
        };
        return Parts.Value[1] + " " + deadline;
    }

    public static bool IsAsked(string text)
    {
        // Soru işareti tek başına yetmez: "PDF'ini açar mısın?" da soru işaretiyle biter ama özet değil dosya ister.
        var said = Clean(text);
        return Course().IsMatch(said) && said.Contains("ödev", StringComparison.Ordinal) && !Command().IsMatch(said)
            && !Open().IsMatch(said) && Question().IsMatch(said);
    }

    private static string Clean(string text) =>
        Whitespace().Replace(Punctuation().Replace(text.ToLower(Turkish), " "), " ").Trim();

    [GeneratedRegex(@"\baç(?:ar|abilir|sana|ıver|ın)?\b|göster")]
    private static partial Regex Open();

    [GeneratedRegex(@"üretken yapay zek[aâ]|\benf ?553\b|prompt mühendisliği")]
    private static partial Regex Course();

    [GeneratedRegex(@"hatırlıyor|hatırlar mısın|neydi|nedir|\bne\b|neler|anlat|hakkında|biliyor|söyle|özetle|nasıl|istiyor")]
    private static partial Regex Question();

    [GeneratedRegex(@"hatırlat|not al|nota |ekle|kaydet|\bsil|yapılacak|listeye|takvime")]
    private static partial Regex Command();

    [GeneratedRegex(@"[.,!?…:;""'’]")]
    private static partial Regex Punctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
