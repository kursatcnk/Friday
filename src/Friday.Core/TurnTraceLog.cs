using System.Text.Encodings.Web;
using System.Text.Json;

namespace Friday.Core;

/// <summary>
/// Beyin sayfasındaki son istekler diskte durur: Friday yeniden açılınca sayfa boş gelmez. Yalnızca bu bilgisayarda
/// tutulur; "Sohbet geçmişini tut" kapalıyken yazılmaz, sohbetler silinince bu kayıt da silinir.
/// </summary>
public sealed class TurnTraceLog(string path)
{
    /// <summary>Saklanan en çok istek (Beyin sayfası da bu kadarını gösterir).</summary>
    public const int Limit = 30;

    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly object _gate = new();
    private List<TurnTrace>? _items;

    /// <summary>Kayıtlı istekler, eskiden yeniye.</summary>
    public IReadOnlyList<TurnTrace> Recent
    {
        get
        {
            lock (_gate)
            {
                return [.. Items];
            }
        }
    }

    public void Add(TurnTrace trace)
    {
        lock (_gate)
        {
            Items.Add(trace);
            if (Items.Count > Limit)
            {
                Items.RemoveRange(0, Items.Count - Limit);
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                var temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(Items, Options));
                File.Move(temporary, path, overwrite: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Yazılamazsa sayfa yine canlı dolar; yalnızca yeniden açılışta boş gelir.
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            Items.Clear();
            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Silinemezse bir sonraki eklemede üzerine yazılır.
            }
        }
    }

    private List<TurnTrace> Items => _items ??= Read();

    private List<TurnTrace> Read()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<List<TurnTrace>>(File.ReadAllText(path), Options) ?? [] : [];
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return [];
        }
    }
}
