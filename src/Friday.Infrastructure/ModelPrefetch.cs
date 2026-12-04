using System.Text.Json.Nodes;

namespace Friday.Infrastructure;

/// <summary>
/// Görme modelinin dosyalarını açılıştan bir süre sonra, boşta, bir kez baştan sona okur; Windows onları RAM'deki önbelleğe
/// alır. Mekanik diskte görme modelinin ilk yüklenişi ~3,5 dakika sürüyordu (ölçüm: 209 sn), dosyalar önbellekteyken ~6 sn.
/// GPU'ya hiçbir şey yüklenmez; önbellek başka iş RAM isteyince Windows tarafından kendiliğinden boşaltılır.
/// </summary>
public static class ModelPrefetch
{
    /// <summary>
    /// Ollama modelinin ağırlık dosyaları ("gemma4:e4b", "friday-smart"). Eski (manifests) ve yeni (manifests-v2, çok
    /// biçimli liste) düzeni okunur; bulunamazsa boş.
    /// </summary>
    public static IReadOnlyList<string> Blobs(string modelsDirectory, string model)
    {
        var name = model.Trim();
        var colon = name.LastIndexOf(':');
        var (repository, tag) = colon > 0 ? (name[..colon], name[(colon + 1)..]) : (name, "latest");
        var manifest = new[]
            {
                Path.Combine(modelsDirectory, "manifests-v2", "ollama.com", "library", repository, tag),
                Path.Combine(modelsDirectory, "manifests", "registry.ollama.ai", "library", repository, tag)
            }
            .FirstOrDefault(File.Exists);
        if (manifest is null)
        {
            return [];
        }

        var found = new List<string>();
        Collect(modelsDirectory, File.ReadAllText(manifest), found, depth: 0);
        return [.. found.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private static void Collect(string modelsDirectory, string json, List<string> found, int depth)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (System.Text.Json.JsonException)
        {
            return;
        }

        if (root?["layers"] is JsonArray layers)
        {
            foreach (var layer in layers)
            {
                if (BlobPath(modelsDirectory, layer?["digest"]?.GetValue<string>()) is { } path)
                {
                    found.Add(path);
                }
            }

            return;
        }

        // Yeni düzen: biçim listesi; Friday'in Ollama'sı GGUF'u (llama.cpp) kullanır.
        if (depth < 2 && root?["manifests"] is JsonArray formats)
        {
            foreach (var entry in formats)
            {
                if (entry?["format"]?.GetValue<string>() is not ("gguf" or null))
                {
                    continue;
                }

                if (BlobPath(modelsDirectory, entry?["digest"]?.GetValue<string>()) is { } inner)
                {
                    Collect(modelsDirectory, File.ReadAllText(inner), found, depth + 1);
                }
            }
        }
    }

    private static string? BlobPath(string modelsDirectory, string? digest)
    {
        if (digest is null || !digest.StartsWith("sha256:", StringComparison.Ordinal) || digest.Length != 71)
        {
            return null;
        }

        var path = Path.Combine(modelsDirectory, "blobs", "sha256-" + digest[7..]);
        return File.Exists(path) ? path : null;
    }

    /// <summary>Dosyaları sırayla okur (yalnızca önbelleğe almak için); okunan bayt sayısını döndürür.</summary>
    public static async Task<long> WarmAsync(IEnumerable<string> files, CancellationToken cancellationToken)
    {
        var buffer = new byte[1 << 20];
        long total = 0;
        foreach (var file in files)
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20,
                FileOptions.SequentialScan | FileOptions.Asynchronous);
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                total += read;
            }
        }

        return total;
    }
}
