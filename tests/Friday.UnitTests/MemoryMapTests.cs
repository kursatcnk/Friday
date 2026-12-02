using Friday.Core;

namespace Friday.UnitTests;

/// <summary>Hafıza haritası: bilgiler sahiplerine göre kümelenir, yakınlık düğümleri adıyla anılır.</summary>
public class MemoryMapTests
{
    private static (string, string, string) Item(string id, string text) => (id, text, text);

    [Fact]
    public void GroupsByOwner()
    {
        var map = MemoryMap.Build([
            Item("1", "Kullanıcının kızının adı Ela."),
            Item("2", "Kullanıcının kızı 7 yaşında."),
            Item("3", "Kullanıcı fıstığa alerjik."),
            Item("4", "Mert'in telefonu 0532 111 22 33."),
            Item("5", "Kullanıcının annesinin doğum günü 12 Mart.")
        ]);
        Assert.Equal("Sen", map[0].Name);
        var daughter = Assert.Single(map, node => node.Key == "kız");
        Assert.Equal("Kızın (Ela)", daughter.Name);
        Assert.Equal(2, daughter.Facts.Count);
        Assert.Contains(map, node => node.Name == "Mert");
        Assert.Contains(map, node => node.Name == "Annen");
    }

    [Fact]
    public void NamesWithoutAttributeStillGroup() => Assert.Equal("ayşe", MemoryMap.Owner("Ayşe kedileri çok sever."));
}

/// <summary>Çok değerli özelliklerde de baştaki yakınlık sahiptir; doktor gibi rollerin adı düğümde görünür.</summary>
public class MemoryMapOwnerTests
{
    [Fact]
    public void AllergyBelongsToTheDaughter() => Assert.Equal("kız", MemoryMap.Owner("Kullanıcının kızı fıstığa alerjik."));

    [Fact]
    public void DoctorNode() =>
        Assert.Equal("Doktorun (Aylin)", MemoryMap.Build([("1", "Kullanıcının doktorunun adı Aylin Kaya.", "x")]).Single().Name);
}
