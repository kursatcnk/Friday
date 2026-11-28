using System.Text.Json;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Sorunlu görünen bir tur: ne soruldu, ne cevaplandı, hangi araçlar, kaç saniye ve neden kaydedildi.</summary>
public sealed record Issue(DateTime At, string Question, string Answer, string Tools, double Seconds, string Reason);

/// <summary>
/// Sorunlu turların yerel kaydı (D:\Friday\data\issues.jsonl): yavaş turlar, yeniden denenenler, ekrana bakmaya gidenler,
/// "yapamadım" diye bitenler ve kullanıcının "olmadı / yanlış anladın / çalışmadı" dediği turlar. Geliştirme sırasında
/// buradan okunur; hatalar kullanıcının anlatmasını beklemeden bulunur. Dışarı hiçbir şey gönderilmez; en fazla 500 kayıt.
/// </summary>
public sealed partial class IssueLog(string file)
{
    private const int Limit = 500;
    private readonly object _gate = new();

    public string File { get; } = file;

    /// <summary>"Olmadı", "yanlış anladın", "çalışmadı", "durmadı", "bu yanlış": önceki tur bir sorun olarak kaydedilir.</summary>
    public static bool IsComplaint(string text) => Complaint().IsMatch(text.Trim().ToLowerInvariant());

    public void Record(Issue issue)
    {
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(File)!);
                var lines = System.IO.File.Exists(File) ? System.IO.File.ReadAllLines(File).ToList() : [];
                lines.Add(JsonSerializer.Serialize(issue with
                {
                    Question = Cut(issue.Question, 300),
                    Answer = Cut(issue.Answer, 400)
                }));
                System.IO.File.WriteAllLines(File, lines.Skip(Math.Max(0, lines.Count - Limit)));
            }
        }
        catch (IOException)
        {
            // Kayıt tutulamasa da Friday çalışmaya devam eder.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public IReadOnlyList<Issue> All()
    {
        lock (_gate)
        {
            if (!System.IO.File.Exists(File))
            {
                return [];
            }

            return [.. System.IO.File.ReadAllLines(File).Select(line =>
            {
                try
                {
                    return JsonSerializer.Deserialize<Issue>(line);
                }
                catch (JsonException)
                {
                    return null;
                }
            }).OfType<Issue>()];
        }
    }

    private static string Cut(string text, int length) => text.Length <= length ? text : text[..length] + "…";

    [GeneratedRegex(@"^(?:friday,? )?(?:olmadı|yanlış anladın|yanlış oldu|bu yanlış|yanlış yaptın|çalışmadı|durmadı|açılmadı|kurmadın|eklemedin|kaydetmedin|öyle demedim|ben onu demedim|hayır,? öyle değil|saçmaladın)\b")]
    private static partial Regex Complaint();
}
