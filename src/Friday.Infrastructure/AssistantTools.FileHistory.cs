using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Dosya zaman makinesi (bkz. <see cref="FileTimeMachine"/>): "raporun dünkü halini getir", sürüm listesi, durum.</summary>
public sealed partial class AssistantTools
{
    /// <summary>Sürüm deposu (FridayAssistant verir).</summary>
    public FileTimeMachine? TimeMachine { get; set; }

    /// <summary>Ayar değişince izlenen klasörleri yeniden kurar; kapalıysa izleme durur (saklanan sürümler silinmez).</summary>
    public void ApplyFileHistory(FridaySettings settings)
    {
        if (TimeMachine is not { } machine)
        {
            return;
        }

        var limits = FileHistoryLimits.From(settings);
        var tighter = limits.MaxTotalBytes < machine.Limits.MaxTotalBytes;
        machine.Limits = limits;
        machine.Configure(settings.FileHistory, settings.FileHistoryFolders.Count > 0 ? settings.FileHistoryFolders : FileTimeMachine.DefaultFolders());
        if (tighter && settings.FileHistory)
        {
            // Yer küçültüldü: fazlası arka planda hemen silinir.
            _ = Task.Run(() =>
            {
                try
                {
                    machine.Prune();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    FridayLog.Warn($"Dosya zaman makinesi küçültülemedi: {exception.Message}");
                }
            });
        }
    }

    private QuickReply FileHistoryCommand(string action, string file, string when)
    {
        if (TimeMachine is not { } machine)
        {
            return new QuickReply("Dosya zaman makinesi şu an kullanılamıyor.");
        }

        var simple = Simplify(action);
        if (!Settings.FileHistory && simple != "durum")
        {
            return new QuickReply(machine.Totals().Versions > 0
                ? "Dosya zaman makinesi kapalı; eski kopyalar duruyor ama yeni sürüm almıyorum. Ayarlar › Akıllı yardımcılar bölümünden açabilirsin."
                : "Dosya zaman makinesi kapalı. Ayarlar › Akıllı yardımcılar bölümünden açıp hangi klasörleri izleyeceğimi seçebilirsin.");
        }

        if (simple == "durum")
        {
            var (files, versions, bytes) = machine.Totals();
            var folders = machine.Folders.Count > 0 ? string.Join(", ", machine.Folders.Select(Path.GetFileName)) : "";
            return new QuickReply(!Settings.FileHistory
                ? "Dosya zaman makinesi kapalı. Ayarlar › Akıllı yardımcılar bölümünden açabilirsin."
                : versions == 0
                    ? $"Dosya zaman makinesi açık{(folders.Length > 0 ? $"; {folders} klasörlerini izliyorum" : "")}. Henüz saklanan bir sürüm yok."
                    : $"{files} dosyanın {versions} sürümü saklanıyor, toplam {FileHistory.Size(bytes)}{(folders.Length > 0 ? $". İzlediğim klasörler: {folders}" : "")}.");
        }

        if (ResolveHistoryFile(machine, file) is not { } original)
        {
            return new QuickReply(IsFrontWord(file)
                ? "Önündeki dosyayı bulamadım. Adını söyler misin? Örneğin \"raporun dünkü halini getir\"."
                : $"\"{file.Trim()}\" adında sakladığım bir dosya yok. Zaman makinesi yalnızca Ayarlar'da seçtiğin klasörlerdeki dosyaların kopyasını tutar.");
        }

        var name = Path.GetFileName(original);
        var versionsOf = machine.Versions(original);
        if (versionsOf.Count == 0)
        {
            return new QuickReply($"{name} için henüz saklanmış bir sürüm yok.");
        }

        if (simple == "listele")
        {
            var lines = versionsOf.Take(6).Select(version => version.At.ToString("d MMMM HH.mm", Turkish));
            return new QuickReply($"{name} için {versionsOf.Count} sürüm var. En yeniler: {string.Join(", ", lines)}.");
        }

        var now = DateTime.Now;
        var cutoff = FileHistory.Cutoff(when, now);
        var current = File.Exists(original) ? File.GetLastWriteTime(original) : now;
        if (FileHistory.Pick(versionsOf, cutoff, current) is not { } picked)
        {
            var oldest = versionsOf[^1].At.ToString("d MMMM HH.mm", Turkish);
            return new QuickReply($"{name} için o zamandan kalma bir sürüm yok; en eski kopya {oldest} tarihli.");
        }

        try
        {
            var restored = machine.Restore(picked);
            ledger.Record(DataFlow.Local, "Dosya zaman makinesi", $"{name} dosyasının {picked.At:g} sürümü yanına kopyalandı");
            Ask("zaman_makinesi", _ =>
            {
                OpenFile(restored);
                return Task.FromResult(new QuickReply("Açtım.", Silent: true));
            });
            var label = picked.At.ToString("d MMMM HH.mm", Turkish);
            return new QuickReply($"{name} dosyasının {label} tarihli hâlini yanına \"{Path.GetFileName(restored)}\" adıyla koydum; asıl dosyaya dokunmadım. Açayım mı?");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FridayLog.Warn($"Sürüm geri getirilemedi: {exception.Message}");
            return new QuickReply($"{name} dosyasının eski hâlini kopyalayamadım: {exception.Message}");
        }
    }

    private static bool IsFrontWord(string file) =>
        Simplify(file) is "" or "bu" or "su" or "bunun" or "sunun" or "budosya" or "sudosya" or "bubelge" or "subelge" or "acikdosya" or "onumdeki" or "onumdekidosya";

    /// <summary>"bu", "şu dosya" → öndeki pencerenin dosyası; ad söylendiyse sürümü saklanan dosyalardan en uygunu.</summary>
    private string? ResolveHistoryFile(FileTimeMachine machine, string file)
    {
        if (IsFrontWord(file))
        {
            if (ActiveWindow is { } window && FrontDocument.FileName(window.Title) is { } front)
            {
                return machine.Find(front).FirstOrDefault(path => string.Equals(Path.GetFileName(path), front, StringComparison.OrdinalIgnoreCase))
                       ?? FindFrontFile(front);
            }

            return null;
        }

        var wanted = FileHistory.StripGenitive(file.Trim());
        var found = machine.Find(wanted);
        var fallback = found.Count == 0 && wanted != file.Trim() ? machine.Find(file.Trim()) : [];
        return found.Count > 0 ? found[0] : fallback.Count > 0 ? fallback[0] : null;
    }
}
