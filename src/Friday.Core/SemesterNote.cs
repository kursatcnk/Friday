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
        "PzQ/NHoKHhx6I5nmID4/em9qdEWZzD4/LHQqPjxFmcw+Pywzejs0OzYzIHo/Li4zN3Z6OD+fxXo0NTEuOz47epnsID8uNjMjNSgvN3R6GDMoYHoJP5n9PzQ/" +
        "MXpofSM/dnojOzQzejgvej6Z7DQ/N3ojOyo7I3ogPzGZ+CM2O3o9PzYzn8UuMygzNj80ejgzKHoqKDUwPyM/ei47N3ovIy8jNSgvN2F6Pj8oKXqZ7Cg0PzF6" +
        "NTY7KDsxejUjLzR2ejUuNTc7KSM1NHosP3oxPzQ+M3o7KTMpLjs0nus0nut6KTsjnusjNSh2ejg/NHqZ5pn9meY0meY0ejgzKDY/n8UzNzMjMzd0ep7qMTNg" +
        "ehQ1LnojOyie63ojOyie6yM7eikvNC83Pjs0eiw/ei4/MXopOyM8Ozae6zF6Ch4cfS4/NHo9PzYzIzUoYXopLzQvN3ojOyo3Oz47NHojOzY0nusgOTt6PjUp" +
        "Izt6I5nmMTY/Nz8xej6Z5p/FmeYxeiovOzR6Pj83PzF2eig7ND4/LC96KZ7rKDspnus0nut6OzY3Oz6e6yMpOzR6mew0OT96NTQvejs2dHqZxpn9YHoYP5/F" +
        "ej47MTMxOzSe6zR6PzR6OyB6meaZ/ZnmNJnmejk7NDae63o9mewpLj8oMzc/ejsjnusodnqZ7D4/LHopLzQvNy80ejiZ5iOZ5jF6MZ7rKTee6zSe6zR6OC96" +
        "NTY3Oyme6zSe63ozKS4zIzUoYXoDPy4/ND8xNj8oeik7Izw7KZ7rND47MTN6Ljs0nusunus3ei4vKC80L3o1LjU3Oy4zMXo1IzQ7Lp7rKCk7NHopmeYoP3o+" +
        "P3o/NjM0Pj96NTYvKHR6HpnsKC5geh4/KCkzNHo7Pp7reiooNTcqLno3meYyPzQ+Myk2M57FM3Z6OC96I5nmID4/NHoqKDU3Ki56OJnsNpnmN5nmNJnmejsu" +
        "Njs3O2F6KTMpLj83eiooNTcqLn0vNy92ejsoO5n9ei47NJ7rNzY7KJ7rN57reiw/eiM7NDae65/Fejs0Njs+nuuexZ7rNz47ejQ7KZ7rNno+meYgPzYuMzY+" +
        "M57FMzczejgzKD8oepnsKDQ/MTY/ejs0NjsudHoYP5/FYHoKHhx9Lj96PzR6MTU2OyN6LzQvLi82OzR6MzEzep/FPyN6LDsoYHoJP5n9PzQ/MXpoejOZ/TM0" +
        "ejI7ND0zeiM7KjsjeiA/MZn4ejsoO5n9Njsonus0nut6ND96Ozc7mf02O3oxLzY2OzQ+nuuexZ7rNHosP3o7KDsjmeYgPj80epnmKD8uMzY3M5/FejgzKHqZ" +
        "/Z7rMS6e6yM2O3o4Myg2MzEuP3o4Myh6MzEzej8xKDs0ej2Z7CiZ5jQumeYpmeZ0eh4/nsU/KDY/ND4zKDc/Pj96PZnmmf02meZ6Izs0nus3ejI/KHqfxT8j" +
        "MzR6OC96ODM2PTMpOyM7KD47ejE7Njc7KZ7reiw/eime6zF6MTU3Ly42Oyg+O3o4Myh6KTs0MyM/NDM0ejs2Lp7rND47ejk/LDsqeiw/KDc/N2F6IDsjnus8" +
        "eiM7NJ7rN3o+MzZ6NzU+PzYzNDM0eiM7LDufxTae657Fnut6LD96DpnmKDGZ/T96MTU0L5/FNzt6Ljs0nus3OzSe6zR6ODsgPzR6Izs0nus2Nzspnut0eh41" +
        "KSM7ejs+nut6FT4/LAUbPgk1Izs+BRwoMz47I3QqPjx6NTY3Ozae63R6ITE7Njs0J0WZzD4/LHo7NDs2MyAzNDM0ejsjKJ7rNC6e6zY7KJ7rdHoKLzs0Njs3" +
        "O2B6KZnsIDaZ5nopLzQvN3osP3o5OzQ2nut6PZnsKS4/KDM3eiOZ5iA+P3pvanZ6Lj8xeik7Izw7Np7rMXoKHhx6I5nmID4/em9qdHqZzDQ/KDM2PzR6b3o+" +
        "OzEzMTs2nusxejsxnuufxWB6amBqarjayWpgaWp6PTMoM5/FenIcKDM+OyN6ND8+MyhgejgvejgzNj0zKTsjOyg+O3ojPyg/NnqZ/Ts2nuufxTs0dnopPyk2" +
        "P3oxNTcvLno7Njs0eg6Z5igxmf0/ejspMykuOzRhejI7ND0zejMyLjMjOzk7ejk/LDsqeiw/KDMoYHosPygzKTM0M3o+nuufxTsonut6LD8oNz8+PzR6PZnm" +
        "NDaZ5jF6M5/FMzQzeik/KTY/ejKe6yA2OzQ+nusoNzsxc3R6amBparjayWlgaWp6OTs0Np7rej2Z7CkuPygzN3pyAz8uPzQ/MTY/KHopOyM8Oyme63osP3ou" +
        "OzSe6y6e6zd6Li8oL2B6LjsxLDM3dnoyOy6e6yg2Oy6e6zme63Z6MTs2nus5nut6Mjs8nusgO3Z6MjsoOTs3O3Z6Ozae65/FMTs0Np7rMXZ6EQwREXopNSgv" +
        "KS92ejE1NC4oNTZ6NjMpLj8pM3Z6fQk/NDN6MTM3eiM7Ki6e62V9c3R6aWBparjayW5ga296Kig1NyoufTY7KHpyKTMpLj83eiooNTcqLn0vdno7KDuZ/Xo7" +
        "mf2e6zE2Ozc7Njsonut2en0jOzQ2nuufxXo7NDY7Pp7rNH16PpnmID82Ljc/KTN2ejKe6yA2nut6IzU2ejM2P3o+MzZ6NzU+PzYzND96PTM+PzR6IzU2LzR6" +
        "PDsoMZ7rc3R6bmBrb7jayW9gamp6Pj+exT8oNj80PjMoNz96cj2Z5pn9NpnmYHo9MyA2MzYzMXZ6Mp7rIHZ6DpnmKDGZ/T9heiA7I57rPGB6PjM2ejc1Pj82" +
        "MzQzNHojOyw7n8U2nuuexZ7rdnoxNTQvn8U3O3ouOzSe6zc7ejI7Ljs2Oyie63Z6PZnmmf02meZ6PzEoOzR6MTsoLp7rejMyLjMjOzme62F6MTM3MzR6M5/F" +
        "MzQ/eiM7KDsoYHosPygzKTM0M3o+nuufxTsonut6LD8oNz8xejMpLj83PyM/NHoxM5/FM3osP3oxLygvNzY7KHZ6meyexSg/NDkzNj8odno1PDMpepn9Ozae" +
        "65/FOzQ2Oyie63N0eg4/MXopOyM8Ozae6zF6Ch4cep/FOzg2NTQvYHqZ5ikuLj96Oz56KTUjOz52epnsnsUoPzQ5M3o0Lzc7KDspnut2egk/mf0/ND8xemh2" +
        "eiooNTA/ejs+nut6HCgzPjsjeiw/ejg7nsU2OzQunuspnuthejUoLjs+O3pruNrJaHo/MSg7NHo9mewomeY0LpnmKZnmenIDPy4/ND8xNj8oeik7Izw7KZ7r" +
        "eiw/ejgzKHopNSgvdzk/LDsqc2F6OzYuLjt6abjayW56mewoND8xeiooNTcqLnosP3oxnuspO3o9meaZ/TaZ5nUgOyOe6zx6I5nsNHo+P57FPyg2PzQ+Myg3" +
        "PykzYXo/NHo7Ni4uO3oxLzY2OzSe6zY7NHojOyo7I3ogPzGZ+Ho7KDuZ/TY7KJ7reiw/ejs3O5n9Njsonut0ehwoMz47I30zNHozmf0zND4/MTN6IzsqOyN6" +
        "ID8xmfh6ODM2P5/FPzQ2PygzYHoNMjMpKj8oehY7KD0/eixpeg4vKDg1enIxNTQvn8U3OyOe63ojOyCe6yM7ej6Z7DE/KHN2ehU2Njs3O30+O3qZ/Ts2nuuf" +
        "xTs0eiM/KD82ej4zNno3NT4/NjN6cjMpLj+exTN6OzQ2Oyh2ejsoO5n9eik/mf0/KHZ6OT8sOyp6IzsgOyhzdnoKMyo/KHojO3o+O3oCDg4JeixoenI5Pyw7" +
        "OJ7reik/KTY/ND4zKDMoc3R6HT82M5/FLjMoMygxPzR6MTU+Njs3O3ojOyg+nus3OZ7rKZ7rejU2Oyg7MXoZNjsvPj96GTU+P3oxLzY2OzSe6zY+nuthejg7" +
        "n8UxO3o7KDuZ/Xo+O3oxLzY2OzSe6zY+nusjKTt6Ch4cfT96NXo+O3o/MTY/NDc/NjN0eggzKTE2Pyhgeig7ND4/LC96KZ7rKDspnut6Ozae6zQ3OyApO3op" +
        "LzQvN3ojOyqe6zY7NzsgYXopLzQvN3pvej47MTMxOyOe63o7n8U3Ozc7Np7rYXo3MzEoNTw1NHopOzY1ND47ej4vIzc7ICk7ei4vKHqZ3Ts2nuufxS6e6yh6" +
        "PpnmnsU3PykzIzY/eiM7ej47egk7Izw7ehufxTuexZ7rei4vn8UvIzY7ejM2Pyg2Py4zNjModHoZMjsuHQoOdnodPzczNDN2ehk2Oy8+P3o9MzgzeiM7Iz2e" +
        "6zR6Oyg7mf02Oyh6Izs2NJ7rIDk7egk/mf0/ND8xemt9Pj96Ljs0nusunus2Ozk7MXo7KDuZ/Xo1NjsoOzF6KT+Z/TM2Pzc/IGF6CT+Z/T80PzF6aH0+P3o9" +
        "PzYzn8UuMyg3Pz4/ejEvNjY7NJ7rNjc7Njsonut6KTUoLzR6Pj+exTM2PjModA==";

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
    public static string Spoken(DateTime now) => Parts.Value[1] + " " + Deadline(now);

    /// <summary>"Ödevi analiz et": önceden hazırlanmış analiz; sondaki cümle kalan günü söyler.</summary>
    public static string Analysis(DateTime now) => Parts.Value[4].Replace("{kalan}", Deadline(now), StringComparison.Ordinal);

    /// <summary>Analizin ayrıntısı (dakika dakika akış, PDF şablonu, kullanılan araçlar): devam soruları için bağlam.</summary>
    public static string AnalysisDetails => Parts.Value[5];

    /// <summary>Pencere başlığı bu dosyayı gösteriyor mu ("Ödev.pdf - Microsoft Edge").</summary>
    public static bool IsShowing(string? title) =>
        title is not null && title.Contains(Path.GetFileNameWithoutExtension(FileName) + ".", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// "Üretken yapay zeka ödevini analiz et", "Ödev PDF'ini incele"; ödev az önce açıldıysa ya da ekrandaysa (inContext)
    /// "Bunu bana analiz et" de. Başka dersin ödevi ("bilişim hukuku ödevini analiz et") sayılmaz.
    /// </summary>
    public static bool IsAnalysisAsked(string text, bool inContext)
    {
        var said = Clean(text);
        if (!Analyze().IsMatch(said) || Command().IsMatch(said) || Foreign().IsMatch(said))
        {
            return false;
        }

        return Course().IsMatch(said) || said.Contains("ödev", StringComparison.Ordinal) || (inContext && Deictic().IsMatch(said));
    }

    [GeneratedRegex(@"analiz|incele|değerlendir|yorumla")]
    private static partial Regex Analyze();

    [GeneratedRegex(@"hukuk|bilişim|\benf ?525\b")]
    private static partial Regex Foreign();

    [GeneratedRegex(@"\b(?:bunu|bu|şunu|şu|onu|dosya\p{L}*|belge\p{L}*|pdf\p{L}*|pf\p{L}*)\b")]
    private static partial Regex Deictic();

    private static string Deadline(DateTime now)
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
        return deadline;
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
