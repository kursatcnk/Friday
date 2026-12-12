using System.Diagnostics;
using System.Globalization;
using System.Text;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Friday'i benzerlerinden ayıran araçlar: ekranı görme, pano, hafıza, dosya radarı, rutinler, brifing.</summary>
public sealed partial class AssistantTools
{
    private const int MaxClipboardCharacters = 12_000;

    private IReadOnlyList<FoundFile> _lastFiles = [];

    /// <summary>
    /// "Steam'de güncellemem gereken oyunlar hangileri" sorusuna "sol menüde bir oyun güncelleme bekliyor, tıklaman yeterli"
    /// denmişti: soru adları istiyorsa adlar sayılır, kullanıcıya bakması söylenmez.
    /// </summary>
    private const string ScreenAnswerRules =
        "Soru adları ya da bir liste istiyorsa (hangi oyunlar, hangi dosyalar, kimler, neler) gördüğün adları tek tek say. " +
        "Kullanıcıya \"kendin bak\", \"tıklaman yeterli\" gibi şeyler söyleme; cevabı sen ver. Bir adı okuyamıyorsan okuyamadığını açıkça söyle.";

    /// <summary>Ekrana bakış başlıyor: App önceki kartı hemen gizler (yeni ekran görüntüsüne girmesin).</summary>
    public event EventHandler? ScreenLookStarting;

    /// <summary>Friday ekrana bakıyor: kart neye baktığını (görüntü ya da pencere adı) ve soruyu gösterir.</summary>
    public event EventHandler<ScreenLook>? ScreenLookStarted;

    /// <summary>Ekrana bakışın cevabı hazır; kart cevabı yazar.</summary>
    public event EventHandler<string>? ScreenLookAnswered;

    /// <summary>Ekran görüntüsünü alan iş (testlerde gerçek ekran yerine örnek bir resim verir).</summary>
    internal Func<bool, CapturedScreen> CaptureScreen { get; set; } = ScreenCapture.Capture;

    private async Task<string> LookAtScreenAsync(string question, bool wholeScreen, CancellationToken cancellationToken)
    {
        ScreenLookStarting?.Invoke(this, EventArgs.Empty);
        var answer = "";
        try
        {
            answer = await LookAsync(question, wholeScreen, cancellationToken).ConfigureAwait(false);
            return answer;
        }
        finally
        {
            // Hata ya da iptalde kart "bakıyorum"da takılı kalmasın.
            if (Settings.ScreenLookCard)
            {
                ScreenLookAnswered?.Invoke(this, answer.Trim());
            }
        }
    }

    private async Task<string> LookAsync(string question, bool wholeScreen, CancellationToken cancellationToken)
    {
        // Önce pencerenin yazısı (UI Automation, ~1 sn): yeterliyse görme modeli hiç yüklenmez. Eskiden her "bu ne diyor"
        // görme modelini yükleyip ekran görüntüsünü okutuyordu (~1 dakika).
        if (!wholeScreen && !ScreenText.NeedsPicture(question) && await WindowTextAsync(cancellationToken).ConfigureAwait(false) is var (title, text) && ScreenText.IsUseful(text))
        {
            ledger.Record(DataFlow.Local, "Pencere metni", $"{title} · yazı olarak okundu, ekran görüntüsü alınmadı");
            FridayLog.Info("Ekrana bakış pencere yazısından cevaplandı (görme modeli yüklenmedi)");
            if (Settings.ScreenLookCard)
            {
                ScreenLookStarted?.Invoke(this, new ScreenLook(null, title, question));
            }

            return (await chat.CompleteAsync(
                Settings.OllamaModel,
                "Kullanıcının bilgisayarında öndeki pencerenin yazılarını okuyorsun (ekran görüntüsü değil, pencerenin metni). Soruyu " +
                "bu yazılara göre Türkçe, kısa ve net cevapla; cevabın sesli okunacak, en fazla 3 cümle kullan, markdown kullanma. Hata " +
                "mesajı varsa ne anlama geldiğini ve nasıl çözüleceğini söyle. " + ScreenAnswerRules + " Yazılarda olmayan şeyleri uydurma.",
                $"Pencere: {title}\n\nPencerede yazanlar:\n{text}\n\nSoru: {(string.IsNullOrWhiteSpace(question) ? "Ekranda ne var?" : question)}",
                null,
                null,
                cancellationToken).ConfigureAwait(false)).Trim();
        }

        var screen = CaptureScreen(wholeScreen);
        if (Settings.ScreenLookCard)
        {
            ScreenLookStarted?.Invoke(this, new ScreenLook(screen.Jpeg, screen.Title, question));
        }

        ledger.Record(DataFlow.Local, "Ekran görüntüsü",
            $"{screen.Title} · bellekte işlendi, kaydedilmedi, yerel modele verildi");
        // Görme modeli yalnızca bu istek için yüklenir ve hemen boşaltılır (keep_alive 0); sohbet modeli görme
        // modülü taşımadığı için sürekli ~1,2 GB daha az VRAM kullanır.
        var answer = await chat.CompleteAsync(
            Settings.VisionModel,
            "Kullanıcının bilgisayar ekranının görüntüsüne bakıyorsun. Soruyu ekranda gördüklerine göre Türkçe, kısa ve net " +
            "cevapla; cevabın sesli okunacak, en fazla 3 cümle kullan, markdown kullanma. Hata mesajı varsa ne anlama " +
            "geldiğini ve nasıl çözüleceğini söyle. " + ScreenAnswerRules + " Ekranda olmayan şeyleri uydurma.",
            string.IsNullOrWhiteSpace(question) ? "Ekranda ne var?" : question,
            [screen.Jpeg],
            "0",
            cancellationToken).ConfigureAwait(false);
        return answer;
    }

    /// <summary>
    /// Yazısı UI Automation ile okunamayan uygulamalar (Steam gibi kendi çizimini yapanlar): bir kez zaman aşımına uğrayınca
    /// bu oturumda bir daha beklenmez, doğrudan ekran görüntüsüne geçilir. Eskiden her soruda 4 sn boşa gidiyordu.
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> Unreadable = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Öndeki pencerenin başlığı ve yazısı; okunamazsa ya da 4 saniyede bitmezse boş.</summary>
    private static async Task<(string Title, string Text)> WindowTextAsync(CancellationToken cancellationToken)
    {
        if (Desktop.Foreground() is not { } window || Unreadable.ContainsKey(window.Process))
        {
            return ("", "");
        }

        try
        {
            var text = await Task.Run(() => Desktop.ReadText(window, 6000), cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(4), cancellationToken).ConfigureAwait(false);
            return (Desktop.CleanTitle(window.Title), text);
        }
        catch (Exception exception) when (exception is TimeoutException or System.Windows.Automation.ElementNotAvailableException
                                              or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            FridayLog.Info("Pencere yazısı okunamadı, ekran görüntüsüne geçiliyor: " + exception.Message);
            if (exception is TimeoutException)
            {
                Unreadable[window.Process] = true;
            }

            return ("", "");
        }
    }

    /// <summary>
    /// Panodaki görsel (ekran alıntısı, kopyalanan resim): "oku" yazıyı aynen çıkarıp panoya koyar, "acikla" görselde
    /// ne olduğunu söyler. Görsel yalnızca yerel görme modeline gider, kaydedilmez.
    /// </summary>
    private async Task<QuickReply> ClipboardImageAsync(string action, string question, CancellationToken cancellationToken)
    {
        if (await Task.Run(ClipboardImage.GetJpeg, cancellationToken).ConfigureAwait(false) is not { } jpeg)
        {
            return new QuickReply("Panoda bir görsel yok. Win+Shift+S ile ekrandan bir alan seçip sonra yeniden söyle.");
        }

        var read = Simplify(action) is "oku" or "metin" or "yazi";
        ledger.Record(DataFlow.Local, "Pano görseli", "Bellekte işlendi, kaydedilmedi, yerel görme modeline verildi");
        if (read)
        {
            return await ReadImageTextAsync(jpeg, cancellationToken).ConfigureAwait(false);
        }

        var answer = await chat.CompleteAsync(
            Settings.VisionModel,
            "Kullanıcının panoya kopyaladığı görsele bakıyorsun. Soruyu görsele göre Türkçe, kısa ve net cevapla; cevabın sesli okunacak, en fazla 3 cümle, markdown kullanma. Görselde olmayan şeyleri uydurma.",
            string.IsNullOrWhiteSpace(question) ? "Bu görselde ne var?" : question,
            [jpeg],
            "0",
            cancellationToken).ConfigureAwait(false);
        return new QuickReply(answer.Trim());
    }

    /// <summary>
    /// Sonucu doğrudan kullanıcıya okunan araçlar. Ekran cevabı görme modelinden hazır gelir; sohbet modelini yeniden
    /// yükleyip aynı şeyi bir daha söyletmek ~3 sn kaybettirir.
    /// </summary>
    public static bool AnswersDirectly(string tool) => tool == "ekrana_bak";

    /// <summary>
    /// Kayıt değiştiren tek bir çağrının sonucu zaten okunacak bir onay cümlesidir ("Son harcamayı sildim: eczane, 430 lira.");
    /// dil modeline ikinci kez sorulmadan doğrudan söylenir. Ölçümde ikinci turda model ara sıra alakasız bir tanıtım
    /// ("Merhaba! Ben Friday…") ya da yapılmamış bir iş söylüyordu; ayrıca bir model turu (~1–2 sn) kazanılır.
    /// </summary>
    public static bool ConfirmsDirectly(ToolCall call) => (call.Name, Simplify(Argument(call, "islem"))) switch
    {
        ("harcama", "ekle" or "silson" or "butce") => true,
        ("liste", "ekle" or "cikar" or "temizle") => true,
        ("yapilacaklar", "ekle" or "tamamla" or "onemli" or "sil" or "ertele") => true,
        ("hatirlatici", "ekle" or "sil" or "tasi") => true,
        ("not", "ekle" or "sil") => true,
        ("zamanlayici", "iptal") => true,
        ("hatirla", _) => true,
        ("ritim", var action) => action is not ("odaklar" or "durum" or "hafta" or "kaldigimyer"),
        _ => false
    };

    /// <summary>
    /// Sonuç olduğu gibi okunabilir mi? Güvenlik kalkanının onay isteği ("ONAY GEREKLİ…") ya da modele yönelik bir yönerge
    /// ("Kullanıcıya … söyle") içeren sonuçlar okunmaz; onları model kullanıcıya uygun sözlerle söyler.
    /// </summary>
    public static bool Speakable(string result) =>
        result.Length is > 0 and < 400 && !result.StartsWith("ONAY GEREKLİ", StringComparison.Ordinal)
        && !result.Contains("Kullanıcıya", StringComparison.Ordinal) && !result.Contains("kullanıcıya", StringComparison.Ordinal)
        && !result.StartsWith("Hata", StringComparison.Ordinal) && !result.Contains('[', StringComparison.Ordinal);

    private async Task<string> ClipboardAsync(string action, string language, CancellationToken cancellationToken)
    {
        var text = ClipboardText.Get().Trim();
        if (text.Length == 0)
        {
            return "Panoda metin yok. Önce bir metni kopyalaması gerekiyor.";
        }

        if (text.Length > MaxClipboardCharacters)
        {
            text = text[..MaxClipboardCharacters];
        }

        ledger.Record(DataFlow.Local, "Pano", $"{text.Length} karakter okundu, yerel modelde işlendi");
        var operation = Simplify(action);
        if (operation is "oku" or "")
        {
            return $"Panodaki metin: {text}";
        }

        var instruction = ClipboardInstruction(operation, language);
        if (instruction is null)
        {
            return $"Bilinmeyen pano işlemi: {action}";
        }

        var result = await chat.CompleteAsync(Settings.OllamaModel, instruction, text, null, null, cancellationToken).ConfigureAwait(false);
        if (operation == "acikla")
        {
            return $"Açıklama: {result}";
        }

        ClipboardText.Set(result);
        ledger.Record(DataFlow.Local, "Pano", $"Sonuç ({result.Length} karakter) panoya yazıldı");
        var preview = result.Length > 400 ? result[..400] + "…" : result;
        return $"Sonuç panoya kondu, Ctrl+V ile yapıştırabilir. Önizleme: {preview}";
    }

    private string Remember(string fact)
    {
        if (string.IsNullOrWhiteSpace(fact))
        {
            return "Hatırlanacak bir bilgi söylenmedi.";
        }

        // Sırlar hafızaya yazılmaz: hafıza diskte düz metin durur ve her soruda dil modeline gidebilir.
        if (PrivacyShield.Secret(fact) is { } secret)
        {
            ledger.Record(DataFlow.Local, "Gizlilik kalkanı", $"Hafızaya {secret} yazılmadı");
            return $"Kaydetmedim: bu bilgide bir {secret} var. Hafızam diskte düz metin olarak duruyor; {secret} gibi sırları bir parola yöneticisinde saklamanı öneririm. Kullanıcıya bunu söyle.";
        }

        var saved = memory.Remember(fact, out var replaced);
        ledger.Record(DataFlow.Local, "Hafıza", $"Kaydedildi: {saved.Text}");
        // Eski bir bilgi güncellendiyse model bunu kullanıcıya söyler ("eskiden 0532 … idi").
        return replaced is null || replaced == saved.Text
            ? "Tamam, aklımda tutacağım."
            : $"Hafızadaki eski bilgi güncellendi. Eski: {replaced} Yeni: {saved.Text} Kullanıcıya eski bilginin yerine yenisini koyduğunu kısaca söyle.";
    }

    /// <summary>
    /// "Laktoz toleransım düşük, aklında olsun": hızlı yoldan hafızaya yazılır. Eskiden bu komut hızlı yolda tanınıp
    /// cevapsız kalıyor, dil modeline düşüyordu (gizlice düşünüp 13 sn). Söyleniş kullanıcının cümlesindeki harflerle,
    /// büyük harfle başlayıp noktayla biter. Sır içeren bilgi modele bırakılır (kalkan nedenini o anlatır).
    /// </summary>
    private QuickReply? RememberQuick(string fact)
    {
        fact = fact.Trim().TrimEnd('.', '!', ' ');
        if (fact.Length == 0 || PrivacyShield.Secret(fact) is not null)
        {
            return null;
        }

        var at = Turkish.CompareInfo.IndexOf(LastUserText.AsSpan(), fact.AsSpan(), CompareOptions.IgnoreCase, out var length);
        var spoken = at >= 0 ? LastUserText.Substring(at, length) : fact;
        var text = TurkishGrammar.Capitalize(spoken) + ".";
        var saved = memory.Remember(text, out var replaced);
        ledger.Record(DataFlow.Local, "Hafıza", $"Kaydedildi: {saved.Text}");
        return new QuickReply(replaced is null || replaced == saved.Text
            ? "Tamam, aklımda tutacağım."
            : $"Tamam, güncelledim. Eskiden şöyle biliyordum: {TurkishGrammar.FactToYou(replaced.TrimEnd('.'))}.");
    }

    private string Forget(string topic)
    {
        var removed = memory.Forget(topic);
        if (removed.Count == 0)
        {
            return $"Hafızada '{topic}' ile ilgili bir bilgi yok.";
        }

        ledger.Record(DataFlow.Local, "Hafıza", $"{removed.Count} bilgi silindi");
        return "Silindi: " + string.Join("; ", removed.Select(item => item.Text));
    }

    private string FindFiles(ToolCall call)
    {
        var text = Argument(call, "arama");
        var kind = Argument(call, "tur");
        _ = int.TryParse(Argument(call, "son_gun"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var days);
        var folder = Argument(call, "klasor");
        _lastFiles = WindowsFileSearch.Find(text, kind, days, folder);
        ledger.Record(DataFlow.Local, "Dosya radarı",
            $"Windows Arama dizininde arandı: {string.Join(" ", new[] { text, kind, folder }.Where(part => part.Length > 0))}");
        if (_lastFiles.Count == 0)
        {
            return "Uygun dosya bulunamadı.";
        }

        if (Flag(call, "ac"))
        {
            return OpenFound("1", revealInFolder: false);
        }

        var lines = _lastFiles.Select((file, index) =>
            $"{index + 1}) {file.Name} — {Path.GetFileName(Path.GetDirectoryName(file.Path))} klasöründe, {Age(file.Modified)} değişti");
        return $"{_lastFiles.Count} dosya bulundu:\n" + string.Join('\n', lines);
    }

    private string OpenFound(string numberText, bool revealInFolder)
    {
        if (!int.TryParse(numberText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            || number < 1 || number > _lastFiles.Count)
        {
            return _lastFiles.Count == 0 ? "Önce dosya_bul ile arama yapılmalı." : $"1 ile {_lastFiles.Count} arasında bir numara söylenmeli.";
        }

        var file = _lastFiles[number - 1];
        if (revealInFolder)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file.Path}\"") { UseShellExecute = true })?.Dispose();
            ledger.Record(DataFlow.Local, "Dosya", $"{file.Name} klasörde gösterildi");
            return $"{file.Name} klasöründe gösterildi.";
        }

        // Sesle açılan dosyanın penceresi çoğu zaman öndeki pencerenin arkasında kalıyordu (Windows, ön planda olmayan bir
        // sürecin açtırdığı pencereyi öne almaz) ve Friday "açıldı" dese de kullanıcı bir şey görmüyordu. Pencere beklenir ve
        // öne getirilir; birkaç saniyede görünmezse "açıldı" denmez, arkada biraz daha beklenir.
        var before = Desktop.Windows().GroupBy(window => window.Handle).ToDictionary(group => group.Key, group => group.First().Title);
        Launch(file.Path);
        // Arkasından "bu pdf ne anlatıyor" denirse ekrana değil bu dosyaya bakılır; açıklaması da şimdiden hazırlanır.
        PrepareOpened(file.Path);
        if (!ShowOpened(file.Name, before, TimeSpan.FromSeconds(4)))
        {
            _ = Task.Run(() => ShowOpened(file.Name, before, TimeSpan.FromSeconds(12)));
            ledger.Record(DataFlow.Local, "Dosya", $"{file.Name} açılması istendi; penceresi görünmedi");
            return $"{file.Name} dosyasını açtım ama penceresi henüz görünmedi; görünür görünmez öne getireceğim.";
        }

        ledger.Record(DataFlow.Local, "Dosya", $"{file.Name} açıldı");
        return $"{file.Name} açıldı.";
    }

    /// <summary>
    /// "Masaüstündeki ödev pdf'ini aç" (hızlı yol): arar ve en yenisini açar. Yanlış duyulan bir sözcük aramayı boşa
    /// çıkarmasın diye bulunamazsa türe en yakın sözcükle, sonra klasörsüz yeniden aranır.
    /// </summary>
    private string FindAndOpen(string text, string kind, string folder)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var last = words.Length > 0 ? words[^1] : "";
        var tries = new List<(string Text, string Folder)> { (text, folder), (last, folder), (last, "") };
        try
        {
            foreach (var (query, place) in tries.Distinct())
            {
                if (query.Length == 0 && place.Length == 0 && kind.Length == 0)
                {
                    continue;
                }

                var result = FindFiles(new ToolCall("dosya_bul", new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["arama"] = query, ["tur"] = kind, ["klasor"] = place, ["ac"] = "evet"
                }));
                if (_lastFiles.Count > 0)
                {
                    return result;
                }
            }
        }
        catch (System.Data.Common.DbException exception)
        {
            FridayLog.Warn($"Windows Arama: {exception.Message}");
            return "Windows Arama'ya ulaşamadım; dosyayı bulamadım.";
        }

        var what = string.Join(' ', new[] { text, kind }.Where(part => part.Length > 0));
        return what.Length > 0 ? $"\"{what}\" diye bir dosya bulamadım." : "Uygun bir dosya bulamadım.";
    }

    /// <summary>"Ödev klasörünü aç": bilinen klasörler ya da masaüstü, belgeler, indirilenler ve bir alt düzeyde adı geçen klasör.</summary>
    private string OpenFolder(string name, string within)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var path = WindowsFileSearch.ResolveFolder(name) is { Length: > 0 } known && name.Length > 0 ? known : null;
        if (path is null && Simplify(name) is { Length: >= 2 } wanted)
        {
            string[] roots = within.Length > 0
                ? [WindowsFileSearch.ResolveFolder(within)]
                : [Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(profile, "Downloads")];
            var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, MaxRecursionDepth = 1 };
            path = roots.Where(root => root.Length > 0 && Directory.Exists(root))
                .SelectMany(root => Directory.EnumerateDirectories(root, "*", options))
                .Select(folder => (Folder: folder, Name: Simplify(Path.GetFileName(folder))))
                .Where(item => item.Name.Contains(wanted, StringComparison.Ordinal))
                .OrderBy(item => item.Name == wanted ? 0 : 1)
                .ThenByDescending(item => Directory.GetLastWriteTime(item.Folder))
                .Select(item => item.Folder)
                .FirstOrDefault();
        }

        if (path is null)
        {
            return $"\"{name}\" adında bir klasör bulamadım.";
        }

        var before = Desktop.Windows().GroupBy(window => window.Handle).ToDictionary(group => group.Key, group => group.First().Title);
        Launch(path);
        ShowOpened(Path.GetFileName(path), before, TimeSpan.FromSeconds(3));
        ledger.Record(DataFlow.Local, "Dosya", $"{Path.GetFileName(path)} klasörü açıldı");
        return $"{Path.GetFileName(path)} klasörünü açtım.";
    }

    /// <summary>Açılan dosyanın penceresini bekler; bulunca öndeki pencere değilse öne getirir.</summary>
    private static bool ShowOpened(string fileName, IReadOnlyDictionary<IntPtr, string> before, TimeSpan wait)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            if (Desktop.OpenedFileWindow(Desktop.Windows(), before, fileName) is { } window)
            {
                if (Desktop.Foreground()?.Handle != window.Handle)
                {
                    Desktop.BringToFront(window.Handle);
                }

                return true;
            }

            if (clock.Elapsed >= wait)
            {
                return false;
            }

            Thread.Sleep(250);
        }
    }

    private async Task<string> RunRoutineAsync(string name, CancellationToken cancellationToken)
    {
        var match = Settings.Routines.FirstOrDefault(routine => Simplify(routine.Key) == Simplify(name));
        if (match.Key is null)
        {
            return $"'{name}' adında bir rutin yok. Tanımlı rutinler: {string.Join(", ", Settings.Routines.Keys)}.";
        }

        var results = new List<string>();
        foreach (var text in match.Value)
        {
            var step = RoutineStep.Parse(text);
            results.Add(step.Action switch
            {
                RoutineAction.App => OpenApp(step.Value),
                RoutineAction.Website => OpenWebsite(step.Value),
                RoutineAction.Search => Search(step.Value),
                RoutineAction.Media => await MediaAsync(step.Value).ConfigureAwait(false),
                RoutineAction.Say => $"Kullanıcıya şunu söyle: {step.Value}",
                RoutineAction.Briefing => await BriefingAsync(cancellationToken).ConfigureAwait(false),
                RoutineAction.LinguaFlow => await LinguaFlowAsync("baslat", cancellationToken).ConfigureAwait(false),
                RoutineAction.Rhythm => RhythmStep(step.Value),
                RoutineAction.Volume => SystemVolume.Apply(Math.Clamp(step.Number, 0, 100)),
                RoutineAction.Wait => await WaitAsync(step.Number, cancellationToken).ConfigureAwait(false),
                RoutineAction.Remind => step.Value.Split('|', 2, StringSplitOptions.TrimEntries) is [var when, var what]
                    ? ReminderCommand("kur", when, what)
                    : "",
                RoutineAction.Close => CloseAppCommand(step.Value)?.Text ?? $"{step.Value} açık değil.",
                RoutineAction.Open => OpenPath(step.Value),
                RoutineAction.Window => WindowCommand(step.Value).Text,
                RoutineAction.Workspace => (await WorkspaceCommandAsync("kur", step.Value, cancellationToken).ConfigureAwait(false)).Text,
                RoutineAction.Quiet => QuietControl?.Invoke(TimeSpan.FromMinutes(Math.Clamp(step.Number, 5, 24 * 60))) ?? "",
                RoutineAction.Pomodoro => PomodoroControl?.Invoke(Math.Clamp(step.Number, 1, 8)) ?? "",
                _ => ""
            });
        }

        return $"'{match.Key}' rutini çalıştı. " + string.Join(" ", results);
    }

    private static async Task<string> WaitAsync(int seconds, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(seconds, 0, 60)), cancellationToken).ConfigureAwait(false);
        return "";
    }

    private async Task<string> BriefingAsync(CancellationToken cancellationToken)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"Tarih: {DateTime.Now.ToString("d MMMM yyyy dddd, HH:mm", Turkish)}. ");
        try
        {
            text.Append("Hava: ").Append(await WeatherAsync("", cancellationToken).ConfigureAwait(false)).Append(' ');
        }
        catch (HttpRequestException)
        {
            text.Append("Hava durumu alınamadı (internet yok). ");
        }

        var upcoming = reminders.Upcoming.Where(item => item.Due.Date <= DateTime.Today.AddDays(1)).ToList();
        text.Append(upcoming.Count == 0
            ? "Bugün için kurulu hatırlatma yok. "
            : "Hatırlatmalar: " + string.Join(", ", upcoming.Select(item =>
                $"{(item.Text.Length > 0 ? item.Text : "zamanlayıcı")} ({TurkishTime.Describe(item.Due, DateTime.Now)})")) + ". ");

        // Tarihi belli olanlar kaç gün kaldığıyla, tarihsizler "yarın/hafta" geçiyorsa söylenir.
        var today = DateOnly.FromDateTime(DateTime.Now);
        var soon = memory.Items
            .Select(item => (item.Text, Left: MemoryDates.NextOccurrence(item.Text, today) is { } date ? date.DayNumber - today.DayNumber : (int?)null))
            .Where(item => item.Left is <= 14 || (item.Left is null && MentionsUpcoming(item.Text)))
            .OrderBy(item => item.Left ?? 99)
            .Select(item => item.Left switch { 0 => $"{item.Text} (bugün)", 1 => $"{item.Text} (yarın)", { } days => $"{item.Text} ({days} gün kaldı)", _ => item.Text })
            .ToList();
        if (soon.Count > 0)
        {
            text.Append("Hafızadaki yaklaşan şeyler: ").AppendJoin(" ", soon).Append(' ');
        }

        var yesterday = history.Read(history.Today.AddDays(-1));
        if (yesterday.Count > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"Dün {yesterday.Count} kez konuştunuz.");
        }

        return text.ToString();
    }

    private string History(string day, string query = "")
    {
        if (query.Trim().Length > 0)
        {
            ledger.Record(DataFlow.Local, "Geçmiş", $"Sohbetlerde \"{query.Trim()}\" arandı");
            // Kökle ve sözcük sırası gözetmeden aranır ("kitap önerisi" → "Bir kitap önerir misin" / "Dune'u öneririm").
            var found = ConversationRecall.Search(query, history.PastTurns());
            if (found.Count > 0)
            {
                var asked = ConversationRecall.Topic(query);
                return $"'{query.Trim()}' ile ilgili konuşmalar:\n" + string.Join('\n', found.Select(turn =>
                    $"{turn.Time.ToString("d MMMM HH:mm", Turkish)} · {turn.Chat} · kullanıcı: {Shorten(turn.User, 160)} | {Settings.AssistantName}: {ConversationRecall.Excerpt(turn.Assistant, asked)}"));
            }

            var hits = history.Search(query, 8);
            return hits.Count == 0
                ? $"Geçmiş sohbetlerde '{query.Trim()}' geçmiyor."
                : $"'{query.Trim()}' geçen sohbetler:\n" + string.Join('\n', hits.Select(hit =>
                    $"{hit.Chat.Updated.ToString("d MMMM", Turkish)} · {hit.Chat.Title}: {hit.Snippet}"));
        }

        var date = Simplify(day) switch
        {
            "" or "bugun" => history.Today,
            "dun" => history.Today.AddDays(-1),
            _ => DateOnly.TryParse(day, CultureInfo.InvariantCulture, out var parsed) ? parsed : history.Today
        };
        var turns = history.Read(date);
        ledger.Record(DataFlow.Local, "Geçmiş", $"{date.ToString("d MMMM", Turkish)} sohbetleri okundu");
        if (turns.Count == 0)
        {
            return $"{date.ToString("d MMMM", Turkish)} için kayıtlı sohbet yok.";
        }

        // Model özetleyebilsin diye her tur kısaltılarak verilir.
        return $"{date.ToString("d MMMM", Turkish)} sohbetleri:\n" + string.Join('\n', turns.TakeLast(30).Select(turn =>
            $"{turn.Time:HH:mm} kullanıcı: {Shorten(turn.User, 160)} | {Settings.AssistantName}: {Shorten(turn.Assistant, 200)}"));
    }

    /// <summary>Ay adı ya da "yarın/hafta" geçen hatırlatmalar brifinge eklenir.</summary>
    private static bool MentionsUpcoming(string text)
    {
        var lower = text.ToLower(Turkish);
        var month = DateTime.Now.ToString("MMMM", Turkish).ToLower(Turkish);
        var next = DateTime.Now.AddMonths(1).ToString("MMMM", Turkish).ToLower(Turkish);
        return lower.Contains(month, StringComparison.Ordinal) || lower.Contains(next, StringComparison.Ordinal)
            || lower.Contains("yarın", StringComparison.Ordinal) || lower.Contains("hafta", StringComparison.Ordinal);
    }

    private static string Age(DateTime modified)
    {
        var days = (DateTime.Now.Date - modified.Date).Days;
        return days switch
        {
            0 => $"bugün {modified:HH:mm}'de",
            1 => "dün",
            < 7 => $"{days} gün önce",
            _ => modified.ToString("d MMMM yyyy", Turkish) + "'de"
        };
    }

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..length] + "…";
}
