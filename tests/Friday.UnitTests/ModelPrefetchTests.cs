using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>Görme modelinin dosyalarını bulma (eski ve yeni Ollama düzeni) ve önbelleğe almak için okuma; geçici klasörde.</summary>
public sealed class ModelPrefetchTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public async Task FindsWeightsInNewAndOldLayouts()
    {
        var models = _temp.Path;
        var blobs = Directory.CreateDirectory(Path.Combine(models, "blobs")).FullName;
        var weights = Digest('a');
        var projector = Digest('b');
        var mlx = Digest('c');
        var inner = Digest('d');
        File.WriteAllBytes(Blob(blobs, weights), new byte[3000]);
        File.WriteAllBytes(Blob(blobs, projector), new byte[500]);
        File.WriteAllText(Blob(blobs, inner), $$"""{"layers":[{"digest":"{{weights}}"},{"digest":"{{projector}}"},{"digest":"{{Digest('e')}}"}]}""");
        File.WriteAllText(Blob(blobs, mlx), $$"""{"layers":[{"digest":"{{Digest('f')}}"}]}""");

        // Yeni düzen: biçim listesi → GGUF manifesti → katmanlar (dosyası olmayan katman atlanır, MLX biçimi okunmaz).
        var list = Path.Combine(models, "manifests-v2", "ollama.com", "library", "gemma4", "e4b");
        Directory.CreateDirectory(Path.GetDirectoryName(list)!);
        File.WriteAllText(list, $$"""{"manifests":[{"digest":"{{inner}}","format":"gguf"},{"digest":"{{mlx}}","format":"safetensors"}]}""");
        Assert.Equal([Blob(blobs, weights), Blob(blobs, projector)], ModelPrefetch.Blobs(models, "gemma4:e4b"));

        // Eski düzen ve etiketsiz ad (latest).
        var old = Path.Combine(models, "manifests", "registry.ollama.ai", "library", "friday-text", "latest");
        Directory.CreateDirectory(Path.GetDirectoryName(old)!);
        File.WriteAllText(old, $$"""{"layers":[{"digest":"{{weights}}"}]}""");
        Assert.Equal([Blob(blobs, weights)], ModelPrefetch.Blobs(models, "friday-text"));

        Assert.Empty(ModelPrefetch.Blobs(models, "yok:1b"));
        Assert.Equal(3500, await ModelPrefetch.WarmAsync(ModelPrefetch.Blobs(models, "gemma4:e4b"), CancellationToken.None));
    }

    [Fact]
    public void IgnoresBrokenManifests()
    {
        var list = Path.Combine(_temp.Path, "manifests-v2", "ollama.com", "library", "bozuk", "latest");
        Directory.CreateDirectory(Path.GetDirectoryName(list)!);
        File.WriteAllText(list, "{ bu json değil");
        Assert.Empty(ModelPrefetch.Blobs(_temp.Path, "bozuk"));
    }

    [Fact]
    public async Task XttsRequestsCarryTheirLength()
    {
        // Python sunucusu gövdeyi Content-Length'e göre okur; uzunluksuz (chunked) gövde "empty text" hatası veriyordu.
        using var content = XttsSynthesizer.Json(new { text = "Merhaba, nasılsın?", language = "en" });
        var body = await content.ReadAsStringAsync();
        Assert.Equal(System.Text.Encoding.UTF8.GetByteCount(body), content.Headers.ContentLength);
        Assert.Contains("\"text\":\"Merhaba, nas", body, StringComparison.Ordinal);
        Assert.Equal("application/json", content.Headers.ContentType?.MediaType);
    }

    private static string Digest(char fill) => "sha256:" + new string(fill, 64);

    private static string Blob(string blobs, string digest) => Path.Combine(blobs, "sha256-" + digest[7..]);

    public void Dispose() => _temp.Dispose();
}
