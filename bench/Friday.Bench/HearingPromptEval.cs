using System.Text.Json.Nodes;
using Friday.Core;

namespace Friday.Bench;

/// <summary>
/// Bir veri klasöründen Whisper ipucunu Friday'in kurduğu gibi kurar (öğretilen adlar, kullanıcı adı, şehir, son 7 günün en
/// çok kullanılan 6 uygulaması, hafıza/iş/hatırlatma/not metinlerindeki özel adlar). Ses ölçümünde (--wer) farklı
/// klasörlerin ipuçlarını karşılaştırmak için. Kullanım: --hearing-prompt D:\Friday\data
/// </summary>
internal static class HearingPromptEval
{
    public static string Build(string folder)
    {
        var now = DateTime.Now;
        var settings = File.Exists(Path.Combine(folder, "settings.json")) ? JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "settings.json"))) : null;
        string Setting(string key) => settings?[key]?.GetValue<string>() ?? "";
        var fixedTerms = new List<string>(settings?["HearingWords"]?.AsArray().Select(node => node!.GetValue<string>()) ?? []) { Setting("UserName"), Setting("City") };
        var screen = Path.Combine(folder, "screentime.json");
        if (File.Exists(screen))
        {
            var log = ScreenTimeLog.FromJson(File.ReadAllText(screen));
            fixedTerms.AddRange(Enumerable.Range(0, 7)
                .SelectMany(back => log.Day(now.AddDays(-back)))
                .GroupBy(app => app.App, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(group => group.Sum(app => app.Seconds))
                .Take(6)
                .Select(group => group.Key));
        }

        var texts = new MemoryStore(Path.Combine(folder, "memory.json")).Items.TakeLast(600).Select(item => item.Text)
            .Concat(new TodoStore(Path.Combine(folder, "todos.json")).Open.Select(item => item.Text))
            .Concat(new ReminderStore(Path.Combine(folder, "reminders.json")).Upcoming.Select(item => item.Text))
            .Concat(new NoteStore(Path.Combine(folder, "notes.md")).All.TakeLast(150).Select(note => note.Text))
            .Concat(settings?["Snippets"]?.AsObject().Select(pair => pair.Value?.GetValue<string>() ?? "") ?? []);
        var name = Setting("AssistantName");
        return HearingVocabulary.Prompt(name.Length > 0 ? name : "Friday", HearingVocabulary.Collect(fixedTerms, texts));
    }
}
