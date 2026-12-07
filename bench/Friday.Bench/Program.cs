using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Friday.Bench;
using Friday.Core;

// Friday'in uçtan uca ölçümü: FridayAssistant gerçek cevap hattıyla (hızlı komutlar, hafıza, bağlam, araç seçimi, dil
// modeli) yazıyla çalıştırılır; ses, mikrofon, ekran ve pano kullanılmaz. Kullanım için bench/README.md.
Console.OutputEncoding = Encoding.UTF8;
if (args is ["--intent-eval", .. var intentFiles])
{
    return IntentEval.Run(intentFiles);
}

if (args is ["--learn-eval", var learnFolder])
{
    return LearnEval.Run(learnFolder);
}

if (args is ["--learn-live"])
{
    return await LearnEval.RunLiveAsync();
}

if (args is ["--seed-history", var historyFolder])
{
    // Örnek dört haftalık kullanımı verilen veri klasörüne yazar; var olan kayıtlarla birleştirir (bir kez).
    var seeded = Friday.Infrastructure.PresentationHistory.Seed(historyFolder, Path.Combine(AppContext.BaseDirectory, "Models"), DateTime.Now);
    Console.WriteLine(seeded ? "Geçmiş yazıldı: " + historyFolder : "Bu klasöre geçmiş daha önce yazılmış.");
    return 0;
}

if (args is ["--hearing-prompt", var promptFolder])
{
    Console.WriteLine(HearingPromptEval.Build(promptFolder));
    return 0;
}

if (args is ["--wer", var werFile, .. var werPrompt])
{
    return await WerEval.RunAsync(werFile, werPrompt.FirstOrDefault());
}

var options = Options.Parse(args);
if (options is null)
{
    Console.WriteLine("""
        Kullanım: dotnet run --project bench/Friday.Bench -c Release -- [seçenekler]
          --model friday-smart|friday-text   Ölçülecek model (varsayılan friday-smart)
          --groups hafiza,akil,...           Yalnızca bu gruplar
          --ask "soru"                       Tek soru: araçlar, düşünme, gecikme adım adım yazılır
          --ask-file yol.txt                 Dosyadaki her soru ("---" satırıyla ayrılır) yeni sohbette, --ask gibi
          --no-history                       Sonucu bench/history.csv'ye ekleme
          --no-intent                        Niyet modelini kapat (yalnızca anahtar sözcükler; geçmişe eklenmez)
          --intent-eval a.jsonl [b.jsonl]    Niyet modeli ölçümü (dil modeli gerekmez)
          --learn-eval training/intent/data  Kendi kendine öğrenme ölçümü (ince ayar önce/sonra)
          --learn-live                       Uçtan uca öğrenme turu: Gemma benzer cümle üretir, model ince ayarlanır
          --seed-history D:\Friday\data      Örnek dört haftalık kullanımı klasöre yazar (var olanla birleştirir)
          --hearing-prompt D:\Friday\data      Klasörün kayıtlarından Friday'in kuracağı Whisper ipucu
          --wer cumleler.jsonl [ipucu]       Konuşma tanıma kelime hata oranı (Piper sesleri + Whisper)
        """);
    return 1;
}

if (Process.GetProcessesByName("Friday").Length > 0)
{
    Console.WriteLine("UYARI: Friday açık. Boşta modeli GPU'dan boşaltması ölçümü bozar; ölçmeden önce Friday'i kapat.");
}

var root = RepoRoot();
var now = DateTime.Now;
using var world = new BenchWorld(Path.Combine(AppContext.BaseDirectory, "bench-home"), now);
var warm = Stopwatch.StartNew();
await world.StartAsync(options.Model);
Console.WriteLine($"Model {options.Model} hazır: {warm.Elapsed.TotalSeconds:0.0} sn");

long firstAt = 0;
var lastReply = "";
world.Assistant.AssistantSaid += (_, text) =>
{
    if (text.Trim().Length > 0)
    {
        Interlocked.CompareExchange(ref firstAt, Stopwatch.GetTimestamp(), 0);
    }
};
world.Assistant.TurnFinished += (_, result) => lastReply = result.Reply;

if (options.Ask is { } question)
{
    var questions = options.AskFile
        ? Regex.Split(File.ReadAllText(question).ReplaceLineEndings("\n"), @"^---\s*$", RegexOptions.Multiline)
            .Select(text => text.Trim()).Where(text => text.Length > 0).ToList()
        : [question];
    var start = Stopwatch.GetTimestamp();
    string At() => $"{Stopwatch.GetElapsedTime(start).TotalSeconds,6:0.00}";
    world.Assistant.Diagnostics += (_, line) => Console.WriteLine($"{At()} model  {line}");
    world.Assistant.ToolStarted += (_, tool) => Console.WriteLine($"{At()} araç   {tool}");
    world.Assistant.AssistantSaid += (_, text) => Console.WriteLine($"{At()} ekran  {text.ReplaceLineEndings(" ")}");
    foreach (var probe in questions)
    {
        if (questions.Count > 1)
        {
            world.Chats.NewChat();
            world.Tools.EndConversation();
            Console.WriteLine("==========");
            start = Stopwatch.GetTimestamp();
        }

        // "önce → sonra": aynı sohbette art arda sorulur (düzeltme ve bağlam cümleleri için).
        foreach (var turn in probe.Split(" → ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var quick = QuickIntents.Match(turn);
            Console.WriteLine($"» {(turn.Length > 160 ? turn[..160].ReplaceLineEndings(" ") + $"… ({turn.Length} harf)" : turn)}");
            Console.WriteLine("Hızlı komut: " + (quick is null ? "yok" : $"{quick.Tool} {string.Join(";", quick.Arguments.Select(pair => $"{pair.Key}={(pair.Value.Length > 80 ? pair.Value[..80] + "…" : pair.Value)}"))}{(quick.Tentative ? " (belirsiz)" : "")}"));
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            try
            {
                await world.Assistant.AskAsync(turn, limit.Token);
            }
            catch (OperationCanceledException)
            {
                lastReply = "HATA: 90 sn doldu";
            }

            Console.WriteLine($"{At()} cevap  {lastReply.ReplaceLineEndings(" ")}");
        }

        Console.WriteLine($"Araçlar: {string.Join(", ", world.TakeUsedTools())}");
    }

    return 0;
}

var cases = Cases.For(now).Where(item => options.Groups.Count == 0 || options.Groups.Contains(item.Group)).ToList();
var results = new List<Result>();
var report = new StringBuilder();
void Write(string line)
{
    Console.WriteLine(line);
    report.AppendLine(line);
}

foreach (var item in cases)
{
    world.Chats.NewChat();
    world.Tools.EndConversation();
    world.TakeUsedTools();
    var allTools = new List<string>();
    double first = -1, total = 0;
    foreach (var turn in item.Turns)
    {
        Interlocked.Exchange(ref firstAt, 0);
        lastReply = "";
        var clock = Stopwatch.GetTimestamp();
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            await world.Assistant.AskAsync(turn, limit.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or HttpRequestException or InvalidOperationException)
        {
            lastReply = $"HATA: {exception.GetType().Name} {exception.Message}";
        }

        total = Stopwatch.GetElapsedTime(clock).TotalSeconds;
        allTools.AddRange(world.TakeUsedTools());
        var said = Interlocked.Read(ref firstAt);
        first = said > 0 ? Stopwatch.GetElapsedTime(clock, said).TotalSeconds : -1;
    }

    var reply = lastReply;
    var tools = allTools;
    var pass = reply.Length > 0 && !reply.StartsWith("HATA", StringComparison.Ordinal)
               && (item.Expect.Length == 0 || Regex.IsMatch(reply, item.Expect))
               && (item.Tools is null || tools.Any(tool => Regex.IsMatch(tool, $@"^(?:{item.Tools})(?:\(|$)")))
               && (item.Forbid is null || !Regex.IsMatch(reply, item.Forbid))
               && (item.ForbidTools is null || !allTools.Any(tool => Regex.IsMatch(tool, $@"^(?:{item.ForbidTools})(?:\(|$)")));
    results.Add(new Result(item, pass, first, total));
    var shown = reply.ReplaceLineEndings(" ");
    Write($"{(pass ? "OK  " : "FAIL")} [{item.Group}] {string.Join(" → ", item.Turns)} | ilk {first:0.00} sn, toplam {total:0.00} sn | {string.Join(",", tools)} | {(shown.Length > 220 ? shown[..220] + "…" : shown)}");
}

Write("");
foreach (var group in results.GroupBy(result => result.Case.Group))
{
    Write($"{group.Key,-8} {group.Count(result => result.Pass)}/{group.Count()} doğru · ilk söz medyan {Median(group.Select(result => result.First)):0.00} sn · toplam ort {group.Average(result => result.Total):0.00} sn");
}

// Model boş dönüp yeniden denenen turlar (gizli düşünme) ve üretim sınırına takılan cevaplar Friday'in günlüğünden sayılır.
var log = Directory.Exists(world.LogFolder) ? string.Concat(Directory.GetFiles(world.LogFolder).Select(File.ReadAllText)) : "";
var retries = Regex.Count(log, "Model boş döndü");
var cuts = Regex.Count(log, "üretim sınırına takıldı");
var firsts = results.Select(result => result.First).Where(value => value >= 0).OrderBy(value => value).ToList();
var p90 = firsts.Count > 0 ? firsts[Math.Min(firsts.Count - 1, (int)(firsts.Count * 0.9))] : 0;
var passed = results.Count(result => result.Pass);
var mean = results.Count > 0 ? results.Average(result => result.Total) : 0;
Write($"TOPLAM   {passed}/{results.Count} doğru · ilk söz medyan {Median(firsts):0.00} sn, p90 {p90:0.00} sn · toplam ort {mean:0.00} sn · boş dönüp yinelenen {retries} · sınıra takılan {cuts}");

if (root is not null)
{
    var stamp = now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture);
    var folder = Path.Combine(root, "bench", "results");
    Directory.CreateDirectory(folder);
    var file = Path.Combine(folder, $"{stamp}-{options.Model}{(options.Groups.Count > 0 ? "-" + string.Join("+", options.Groups) : "")}.txt");
    File.WriteAllText(file, report.ToString());
    Console.WriteLine($"Ayrıntı: {file}");

    if (options.History && options.Groups.Count == 0)
    {
        var history = Path.Combine(root, "bench", "history.csv");
        if (!File.Exists(history))
        {
            File.WriteAllText(history, "tarih,surum,commit,model,dogru,toplam,ilk_soz_medyan_sn,ilk_soz_p90_sn,toplam_ort_sn,yinelenen,sinira_takilan\n");
        }

        var line = string.Join(",", now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Version(root), Commit(root), options.Model,
            passed, results.Count, Median(firsts).ToString("0.00", CultureInfo.InvariantCulture), p90.ToString("0.00", CultureInfo.InvariantCulture),
            mean.ToString("0.00", CultureInfo.InvariantCulture), retries, cuts);
        File.AppendAllText(history, line + "\n");
        Console.WriteLine($"Geçmişe eklendi: {history}");
    }
}

return passed == results.Count ? 0 : 2;

static double Median(IEnumerable<double> values)
{
    var list = values.Where(value => value >= 0).OrderBy(value => value).ToList();
    return list.Count == 0 ? 0 : list[list.Count / 2];
}

static string? RepoRoot()
{
    for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
    {
        if (File.Exists(Path.Combine(folder.FullName, "Friday.slnx")))
        {
            return folder.FullName;
        }
    }

    return null;
}

static string Version(string root)
{
    var project = File.ReadAllText(Path.Combine(root, "src", "Friday.Desktop", "Friday.Desktop.csproj"));
    return Regex.Match(project, "<Version>(?<v>[^<]+)</Version>").Groups["v"].Value;
}

static string Commit(string root)
{
    try
    {
        var head = File.ReadAllText(Path.Combine(root, ".git", "HEAD")).Trim();
        var id = head.StartsWith("ref: ", StringComparison.Ordinal) ? File.ReadAllText(Path.Combine(root, ".git", head[5..])).Trim() : head;
        return id.Length >= 7 ? id[..7] : id;
    }
    catch (IOException)
    {
        return "";
    }
}

internal sealed record Result(Case Case, bool Pass, double First, double Total);

/// <summary>Komut satırı seçenekleri.</summary>
internal sealed record Options(string Model, IReadOnlySet<string> Groups, string? Ask, bool History, bool AskFile = false)
{
    public static Options? Parse(string[] args)
    {
        var model = FridaySettings.SmartTextModel;
        var groups = new HashSet<string>(StringComparer.Ordinal);
        string? ask = null;
        var askFile = false;
        var history = true;
        for (var index = 0; index < args.Length; index++)
        {
            string Next() => index + 1 < args.Length ? args[++index] : "";
            switch (args[index])
            {
                case "--model":
                    model = Next();
                    break;
                case "--groups":
                    groups.UnionWith(Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                    break;
                case "--ask":
                    ask = Next();
                    break;
                case "--ask-file":
                    ask = Next();
                    askFile = true;
                    break;
                case "--no-history":
                    history = false;
                    break;
                case "--no-intent":
                    // Karşılaştırma: Friday'in niyet modeli olmadan, yalnızca anahtar sözcüklerle araç seçimi.
                    Friday.Infrastructure.ToolRouter.Learned = null;
                    history = false;
                    break;
                default:
                    return null;
            }
        }

        return model.Length == 0 ? null : new Options(model, groups, ask, history, askFile);
    }
}
