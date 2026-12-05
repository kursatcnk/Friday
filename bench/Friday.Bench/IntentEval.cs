using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Friday.Core;
using Friday.Infrastructure;

namespace Friday.Bench;

/// <summary>
/// Niyet modelinin ölçümü (dil modeli gerekmez): etiketli cümlelerde gereken araç, anahtar sözcüklü yönlendiricinin,
/// öğrenilmiş modelin ve ikisinin birleşiminin seçtiği araçların içinde mi? Kaç araç gönderiliyor? Bir tahmin ne kadar sürüyor?
/// Kullanım: --intent-eval dosya.jsonl [dosya2.jsonl …]  (satırlar {"text": "...", "label": "araç adı ya da yok"})
/// </summary>
internal static class IntentEval
{
    public static int Run(IReadOnlyList<string> files)
    {
        var model = ToolRouter.Learned;
        if (model is null)
        {
            Console.WriteLine("Niyet modeli bulunamadı (Models/intent.bin).");
            return 1;
        }

        var results = new JsonObject();
        foreach (var file in files)
        {
            var rows = File.ReadLines(file).Where(line => line.Trim().Length > 0)
                .Select(line => JsonNode.Parse(line)!).Select(node => (Text: node["text"]!.GetValue<string>(), Label: node["label"]!.GetValue<string>())).ToList();
            var tools = rows.Where(row => row.Label != IntentModel.NoTool).ToList();
            var free = rows.Where(row => row.Label == IntentModel.NoTool).ToList();

            int keyword = 0, combined = 0, top1 = 0, top3 = 0;
            double keywordTools = 0, combinedTools = 0;
            foreach (var (text, label) in tools)
            {
                ToolRouter.Learned = null;
                var plain = ToolRouter.Select(text, false)!;
                ToolRouter.Learned = model;
                var both = ToolRouter.Select(text, false)!;
                var ranked = model.Predict(text);
                keyword += plain.Contains(label) ? 1 : 0;
                combined += both.Contains(label) ? 1 : 0;
                top1 += ranked[0].Label == label ? 1 : 0;
                top3 += ranked.Take(3).Any(pair => pair.Label == label) ? 1 : 0;
                keywordTools += plain.Count;
                combinedTools += both.Count;
            }

            // Araç gerektirmeyen sohbette model kaç gereksiz araç ekliyor?
            double freeExtra = 0;
            foreach (var (text, _) in free)
            {
                freeExtra += ToolRouter.Predicted(text).Count(name => !ToolRouter.Core.Contains(name));
            }

            var clock = Stopwatch.StartNew();
            var repeats = 0;
            foreach (var (text, _) in rows.Take(500))
            {
                model.Predict(text);
                repeats++;
            }

            var microseconds = clock.Elapsed.TotalMicroseconds / Math.Max(1, repeats);

            // Eşik taraması: kaç tahmin, hangi olasılıktan itibaren eklenmeli (kapsama ↔ gönderilen araç sayısı).
            ToolRouter.Learned = null;
            var plainSets = tools.Select(row => ToolRouter.Select(row.Text, false)!).ToList();
            var freeRanked = free.Select(row => model.Predict(row.Text)).ToList();
            var rankedAll = tools.Select(row => model.Predict(row.Text)).ToList();
            ToolRouter.Learned = model;
            foreach (var confidence in (float[])[0f, 0.1f, 0.15f, 0.2f])
            {
                foreach (var threshold in (float[])[0.05f, 0.1f])
                {
                    IReadOnlyList<string> Pick(IReadOnlyList<(string Label, float Probability)> ranked) => ToolRouter.Pick(ranked, ToolRouter.LearnedLimit, threshold, confidence);
                    var covered = tools.Select((row, i) => plainSets[i].Contains(row.Label) || Pick(rankedAll[i]).Contains(row.Label)).Count(hit => hit);
                    var added = tools.Select((_, i) => Pick(rankedAll[i]).Count(name => !plainSets[i].Contains(name))).Sum();
                    var chat = freeRanked.Sum(ranked => Pick(ranked).Count(name => !ToolRouter.Core.Contains(name)));
                    Console.WriteLine($"  güven {confidence:0.00}, eşik {threshold:0.00}: kapsama %{100.0 * covered / Math.Max(1, tools.Count):0.0} · eklenen ort. {(double)added / Math.Max(1, tools.Count):0.00} araç · sohbette +{(double)chat / Math.Max(1, free.Count):0.00}");
                }
            }
            double Share(int count) => tools.Count == 0 ? 0 : Math.Round((double)count / tools.Count, 4);
            var name = Path.GetFileNameWithoutExtension(file);
            results[name] = new JsonObject
            {
                ["cumle"] = tools.Count,
                ["anahtar_sozcuk_kapsama"] = Share(keyword),
                ["model_top1"] = Share(top1),
                ["model_top3"] = Share(top3),
                ["birlesik_kapsama"] = Share(combined),
                ["anahtar_sozcuk_ort_arac"] = Math.Round(keywordTools / Math.Max(1, tools.Count), 2),
                ["birlesik_ort_arac"] = Math.Round(combinedTools / Math.Max(1, tools.Count), 2),
                ["sohbet_cumle"] = free.Count,
                ["sohbette_eklenen_ort_arac"] = Math.Round(freeExtra / Math.Max(1, free.Count), 3),
                ["tahmin_mikrosaniye"] = Math.Round(microseconds, 1),
            };
            Console.WriteLine($"{name}: {tools.Count} cümle · anahtar sözcük %{Share(keyword) * 100:0.0} · model top1 %{Share(top1) * 100:0.0} top3 %{Share(top3) * 100:0.0} · birleşik %{Share(combined) * 100:0.0} · ort. araç {keywordTools / Math.Max(1, tools.Count):0.0}→{combinedTools / Math.Max(1, tools.Count):0.0} · sohbette +{freeExtra / Math.Max(1, free.Count):0.00} araç · {microseconds.ToString("0", CultureInfo.InvariantCulture)} µs");
        }

        Console.WriteLine("JSON " + results.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return 0;
    }
}
