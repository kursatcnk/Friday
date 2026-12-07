using System.Globalization;
using System.Runtime.InteropServices;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Yapılacaklar, ortam sesleri, pano geçmişi, uygulama kapatma, kur çevirme ve alışkanlık önerileri.</summary>
public sealed partial class AssistantTools
{
    private AmbientSound? _ambient;
    private ClipboardHistory? _clipboard;

    /// <summary>Yapılacaklar listesi (App verir).</summary>
    public TodoStore? Todos { get; set; }

    /// <summary>Alışkanlık kaydı (App verir).</summary>
    public HabitTracker? Habits { get; set; }

    public AmbientSound Ambient => _ambient ??= new AmbientSound();

    public ClipboardHistory Clipboard => _clipboard ??= new ClipboardHistory();

    /// <summary>Friday konuşurken ortam sesi kısılır; ortam sesi hiç açılmadıysa bir şey yapılmaz.</summary>
    public void DuckAmbient(bool ducked) => _ambient?.Duck(ducked);

    // ---------- Yapılacaklar ----------

    /// <summary>"yarına", "cumaya", "haftaya", "5 aralığa": işin yeni son günü ("… kadar" kalıbıyla aynı ayrıştırma).</summary>
    private static DateOnly? DueDay(string when, DateTime now)
    {
        var phrase = when.Trim().ToLower(Turkish).TrimEnd('.');
        return phrase.Length == 0 ? null : TodoDue.Extract($"{phrase} kadar iş", now).Due ?? TodoDue.Extract($"{phrase} iş", now).Due;
    }

    /// <returns>Cevap; "faturayı ödedim" listede yoksa null (soru dil modeline gider).</returns>
    private QuickReply? TodoCommand(string action, string text, string when = "")
    {
        if (Todos is not { } todos)
        {
            return new QuickReply("Yapılacaklar listesi hazır değil.");
        }

        var now = DateTime.Now;
        // "Rapor yaz ekle" → "onu önemli yap": zamir son eklenen açık işi gösterir; eskiden "onu" diye bir iş aranıyordu.
        if (text.Trim().ToLower(Turkish) is "onu" or "bunu" or "şunu" or "o" or "bu" or "son işi" or "sonuncuyu" or "son eklediğimi"
            && todos.Open.MaxBy(item => item.Created) is { } newestTodo)
        {
            text = newestTodo.Text;
        }

        switch (Simplify(action))
        {
            case "ekle":
                var before = todos.Open.Count;
                var (task, due, important) = TodoDue.Extract(text, now);
                var item = todos.Add(task, now, due, important);
                ledger.Record(DataFlow.Local, "Yapılacaklar", "Bir iş eklendi");
                var deadline = item.Due is { } until ? $" Son gün {DueSpoken(until, DateOnly.FromDateTime(now))}." : "";
                if (ScheduleConflicts.ForDeadline(item, todos.Open) is { } busy)
                {
                    deadline += " " + busy;
                }
                return new QuickReply(todos.Open.Count == before
                    ? $"\"{item.Text}\" zaten listende.{deadline}"
                    : $"Yapılacaklara ekledim: {item.Text}.{deadline}" + (item.Important ? " Önemli olarak işaretledim." : ""));
            case "sil" or "kaldir":
                // "Kira işini sil": eskiden böyle bir işlem yoktu; model işi tamamlıyordu.
                if (todos.Find(text) is not { } gone)
                {
                    return new QuickReply($"Listende \"{text}\" diye açık bir iş bulamadım.");
                }

                todos.Remove(gone.Id);
                ledger.Record(DataFlow.Local, "Yapılacaklar", "Bir iş silindi");
                return new QuickReply($"\"{gone.Text}\" işini listeden sildim. Yanlışlıkla olduysa \"geri al\" de.");
            case "ertele" or "tasi":
                // "Sunum işini yarına ertele": son gün değişir. Eskiden model işi tamamlıyordu.
                if (todos.Find(text) is not { } moving)
                {
                    return new QuickReply($"Listende \"{text}\" diye açık bir iş bulamadım.");
                }

                if (DueDay(when, now) is not { } newDue)
                {
                    return new QuickReply($"\"{moving.Text}\" işini hangi güne alayım?");
                }

                todos.Reschedule(moving.Id, newDue);
                ledger.Record(DataFlow.Local, "Yapılacaklar", "Bir işin son günü değişti");
                return new QuickReply($"\"{moving.Text}\" işinin son günü artık {DueSpoken(newDue, DateOnly.FromDateTime(now))}.");
            case "tamamla":
                if (todos.Find(text) is not { } match)
                {
                    // "Meditasyonu tamamladım": listede böyle bir iş yoksa takip edilen bir alışkanlık olabilir.
                    return HabitBook is { } book ? MarkHabit(book, text, DateOnly.FromDateTime(now)) : null;
                }

                todos.Complete(match.Id, now);
                var left = todos.Open.Count;
                return new QuickReply($"Harika, \"{match.Text}\" tamamlandı." + (left == 0 ? " Liste bitti, tebrikler!" : $" {left} iş kaldı."));
            case "yaptim":
                // "Annemi aradım", "mail attım": yapıldığı söylenen açık iş kapanır; yoksa soru dil modeline gider.
                if (todos.FindDone(text) is not { } said)
                {
                    // "Sütü aldım": iş değilse alışveriş listelerinden düşülür.
                    return CrossOffBought(text);
                }

                todos.Complete(said.Id, now);
                ledger.Record(DataFlow.Local, "Yapılacaklar", "Söylenen iş tamamlandı");
                var remaining = todos.Open.Count;
                return new QuickReply($"Harika, \"{said.Text}\" işini listeden düştüm." + (remaining == 0 ? " Liste bitti, tebrikler!" : $" {remaining} iş kaldı."));
            case "onemli":
                // "Sunum işini önemli olarak işaretle": eskiden böyle bir işlem yoktu; model listeyi okuyup
                // "işaretledim" diyordu.
                if (todos.Find(text) is not { } marked)
                {
                    return new QuickReply(text.Trim().Length == 0 ? "Hangi işi önemli olarak işaretleyeyim?" : $"Listende \"{text.Trim()}\" diye bir iş bulamadım.");
                }

                todos.Add(marked.Text, now, null, important: true);
                ledger.Record(DataFlow.Local, "Yapılacaklar", "Bir iş önemli olarak işaretlendi");
                return new QuickReply(marked.Important ? $"\"{marked.Text}\" zaten önemli olarak işaretli." : $"\"{marked.Text}\" işini önemli olarak işaretledim.");
            case "temizle":
                var removed = todos.ClearDone();
                return new QuickReply(removed == 0 ? "Temizlenecek tamamlanmış iş yok." : $"{removed} tamamlanmış işi listeden kaldırdım.");
            default:
                var open = todos.Open;
                var today = DateOnly.FromDateTime(now);
                // "Ödevlerim neler": yalnızca o sözcüğün geçtiği açık işler.
                var filter = Simplify(text);
                if (Simplify(action) == "listele" && filter.Length >= 3)
                {
                    open = [.. open.Where(todo => Simplify(todo.Text).Contains(filter, StringComparison.Ordinal))];
                    if (open.Count == 0)
                    {
                        return new QuickReply($"Listende \"{text.Trim()}\" geçen açık bir iş yok.");
                    }
                }

                // Önemli işler sözle de işaretlenir: eskiden yıldız yalnızca kartta vardı, "önemli işim var mı" bilinemiyordu.
                string Spoken(TodoItem todo)
                {
                    var notes = new List<string>();
                    if (todo.Important)
                    {
                        notes.Add("önemli");
                    }

                    if (todo.Due is { } until)
                    {
                        notes.Add(DueSpoken(until, today));
                    }

                    return notes.Count == 0 ? todo.Text : $"{todo.Text} ({string.Join(", ", notes)})";
                }
                ShowListCard("Yapılacaklar", "", open.Select(todo => new CardRow((todo.Important ? "★ " : "") + todo.Text, TodoDue.Label(todo.Due, today))));
                return new QuickReply(open.Count switch
                {
                    0 => "Yapılacaklar listen boş.",
                    1 => $"Tek bir iş var: {Spoken(open[0])}.",
                    _ => $"{open.Count} iş var: {TurkishGrammar.Join([.. open.Take(5).Select(Spoken)])}" + (open.Count > 5 ? " ve diğerleri." : ".")
                });
        }
    }

    /// <summary>"Sütü ve ekmeği aldım": alınanlar alışveriş listelerinden düşülür; hiçbiri listede yoksa null.</summary>
    private QuickReply? CrossOffBought(string sentence)
    {
        if (Lists is not { } lists || DoneStatement.Bought(sentence) is not { Count: > 0 } bought)
        {
            return null;
        }

        var crossed = new List<(string List, string Item)>();
        foreach (var name in lists.Names)
        {
            foreach (var item in bought)
            {
                if (!crossed.Any(done => done.Item == item) && lists.Remove(name, item) is { } removed)
                {
                    crossed.Add((name, removed));
                }
            }
        }

        if (crossed.Count == 0)
        {
            return null;
        }

        ledger.Record(DataFlow.Local, "Listeler", $"{crossed.Count} öğe alındı diye düşüldü");
        var list = crossed[0].List;
        var left = lists.Items(list).Count;
        return new QuickReply($"{TurkishGrammar.Capitalize(list)} listesinden düştüm: {TurkishGrammar.Join([.. crossed.Select(done => done.Item)])}."
            + (left == 0 ? " Liste bitti." : $" {left} şey kaldı."));
    }

    /// <summary>Son tarihin okunuşu: "bugün", "yarın", "cuma", "25 Kasım", "2 gün önce geçti".</summary>
    /// <summary>
    /// "Bilişim hukuku ödevi ne zaman": listedeki açık işin son günü; iş yoksa "kliniğe sunum ne zaman" gibi kurulu
    /// hatırlatmanın vakti. İkisi de yoksa null (soru modele gider).
    /// </summary>
    private QuickReply? TaskDueAnswer(string text)
    {
        var now = DateTime.Now;
        if (Todos?.Find(text) is not { Due: { } due, IsDone: false } todo)
        {
            return reminders.Find(text, now) is { } found
                ? new QuickReply($"{TurkishGrammar.Capitalize(found.Text)}: {TurkishTime.Describe(found.Due, now)}.")
                : null;
        }

        var left = due.DayNumber - DateOnly.FromDateTime(now).DayNumber;
        var when = due.ToDateTime(TimeOnly.MinValue).ToString("d MMMM dddd", Turkish);
        var rest = left switch { < 0 => $"; {-left} gün geçti", 0 => "; yani bugün", 1 => "; yani yarın", _ => $"; {left} gün var" };
        ledger.Record(DataFlow.Local, "Yapılacaklar", "Bir işin son günü söylendi");
        return new QuickReply($"\"{todo.Text}\" için son gün {when}{rest}.");
    }

    private static string DueSpoken(DateOnly due, DateOnly today) => (due.DayNumber - today.DayNumber) switch
    {
        < 0 and var late => $"{-late} gün önce geçti",
        0 => "bugün",
        1 => "yarın",
        <= 6 => due.ToString("dddd", Turkish).ToLower(Turkish),
        _ => due.ToString("d MMMM", Turkish)
    };

    // ---------- Ortam sesleri ----------

    private QuickReply AmbientCommand(string action, string kind, string minutesText)
    {
        if (Simplify(action) == "kapat")
        {
            if (Ambient.Playing is null)
            {
                return new QuickReply("Çalan bir ortam sesi yok.");
            }

            Ambient.FadeOut();
            return new QuickReply("Ortam sesini kapattım.", Silent: true);
        }

        var minutes = double.TryParse(minutesText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : 60;
        Ambient.Volume = Settings.AmbientVolume;
        Ambient.Start(kind, TimeSpan.FromMinutes(Math.Clamp(minutes, 1, 480)));
        ledger.Record(DataFlow.Local, "Ortam sesi", $"{RoutineStep.AmbientName(kind)} · {minutes:0} dk · bilgisayarda üretiliyor");
        return new QuickReply($"{RoutineStep.AmbientName(kind)} açık; {TurkishGrammar.Duration(minutes)} sonra kendiliğinden kapanır.");
    }

    // ---------- Pano geçmişi ----------

    private QuickReply ClipboardHistoryCommand(string action, string indexText, string kindText = "")
    {
        var verb = Simplify(action);
        if (verb == "goster")
        {
            // Sayfa geçmiş kapalıyken de açılır: orada tek dokunuşla açılabilir.
            PageRequested?.Invoke(this, "clipboard");
            if (!Clipboard.IsRunning)
            {
                return new QuickReply("Pano sayfasını açtım. Pano geçmişi kapalı; sayfadaki düğmeyle açabilirsin.");
            }
        }

        if (!Clipboard.IsRunning)
        {
            return new QuickReply("Pano geçmişi kapalı. Ayarlar › Verilerin bölümünden ya da Pano sayfasından açabilirsin; kopyaladıkların yalnızca bellekte tutulur.");
        }

        if (verb == "temizle")
        {
            var removed = Clipboard.Clear();
            ledger.Record(DataFlow.Local, "Pano geçmişi", $"{removed} kayıt silindi");
            return new QuickReply(removed > 0 ? $"Pano geçmişini temizledim ({removed} kayıt)." : "Pano geçmişin zaten boş.");
        }

        var entries = Clipboard.Entries;
        if (entries.Count == 0)
        {
            return new QuickReply(verb == "goster" ? "Pano sayfasını açtım; henüz bir şey kopyalamadın." : "Pano geçmişin şu an boş.");
        }

        if (verb is "listele" or "goster")
        {
            ShowListCard("Pano geçmişi", "", entries.Take(6).Select((entry, index) => new CardRow(ClipKinds.Preview(entry.Text, 60), $"{index + 1}")));
            var spoken = string.Join("; ", entries.Take(3).Select((entry, index) => $"{index + 1}) {ClipKinds.Preview(entry.Text, 60)}"));
            return new QuickReply(verb == "goster"
                ? $"Pano sayfasını açtım; {entries.Count} kayıt var. En yenisi: {ClipKinds.Preview(entries[0].Text, 60)}."
                : $"Son kopyaladıkların: {spoken}. Birini yapıştırmamı istersen, ör. 2. kopyaladığımı yapıştır de.");
        }

        // "Az önce kopyaladığım linki …": o türden en yeni kayıt (içinde bağlantı geçen bir metin de sayılır).
        string value;
        string label;
        if (kindText.Length > 0)
        {
            var kind = ClipKinds.Parse(kindText);
            if (ClipKinds.Newest(entries, kind) is not { } found)
            {
                var name = kind switch { ClipKind.Link => "bir bağlantı", ClipKind.Email => "bir e-posta adresi", ClipKind.Phone => "bir telefon numarası", _ => "bir metin" };
                return new QuickReply($"Pano geçmişinde {name} bulamadım.");
            }

            value = found.Value;
            label = kind == ClipKind.Link ? "Bağlantı" : ClipKinds.Label(kind);
        }
        else
        {
            var position = int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 1;
            if (position < 1 || position > entries.Count)
            {
                return new QuickReply($"Pano geçmişinde {entries.Count} kayıt var.");
            }

            value = entries[position - 1].Text;
            label = $"{position}. kayıt";
        }

        switch (verb)
        {
            case "ac":
                var address = value.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + value : value;
                if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                {
                    return new QuickReply("Bu bir web bağlantısı değil; açamadım.");
                }

                Launch(uri.AbsoluteUri);
                ledger.Record(DataFlow.Outbound, "Pano geçmişi", $"{uri.Host} tarayıcıda açıldı");
                return new QuickReply($"{uri.Host} adresini açtım.");
            case "not":
                notes.Add(value.Trim(), DateTime.Now);
                ledger.Record(DataFlow.Local, "Pano geçmişi", $"{label} notlara eklendi");
                return new QuickReply($"{label} notlarına eklendi.");
            case "oku":
                return new QuickReply(ClipKinds.Preview(value, 200));
        }

        ClipboardText.Set(value);
        if (ActiveWindow is { } window)
        {
            Desktop.BringToFront(window.Handle);
        }

        Keys.Chord(Keys.Control, 0x56);
        ledger.Record(DataFlow.Local, "Pano geçmişi", $"{label} yapıştırıldı");
        return new QuickReply("Yapıştırdım.", Silent: true);
    }

    // ---------- Uygulama kapatma ----------

    /// <returns>Cevap; öyle bir pencere yoksa null (soru dil modeline gider).</returns>
    private QuickReply? CloseAppCommand(string name)
    {
        var wanted = Simplify(name);
        var window = wanted is "pencere" or "bupencere" or "bu"
            ? ActiveWindow
            : Desktop.FindWindow(name);
        if (window is null || window.ProcessId == Environment.ProcessId || NotApps.Contains(wanted))
        {
            return null;
        }

        // Kapatma isteği gönderilir; uygulama kaydedilmemiş iş varsa kendisi sorar.
        NativeMethods.PostMessageW(window.Handle, 0x0010, IntPtr.Zero, IntPtr.Zero);
        ledger.Record(DataFlow.Local, "Uygulama", $"{window.Process} kapatıldı");
        return new QuickReply($"{window.Process} kapatıldı.");
    }

    // ---------- Kur çevirme ----------

    private async Task<QuickReply> ConvertCurrencyAsync(string amountText, string from, string to)
    {
        var (rates, source) = await GetRatesAsync().ConfigureAwait(false);
        double Rate(string code) => code == "TRY" ? 1 : rates.GetValueOrDefault(code);
        if (!double.TryParse(amountText, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) || Rate(from) == 0 || Rate(to) == 0)
        {
            return new QuickReply("Bu kurun bilgisini bulamadım.");
        }

        var result = amount * Rate(from) / Rate(to);
        static string Name(string code) => code == "TRY" ? "lira" : CurrencyLabel(code);
        var formatted = result.ToString(result >= 100 ? "N0" : "N2", Turkish);
        ShowCard(new AnswerCard("Döviz çevirme", "")
        {
            Big = $"{formatted} {(to == "TRY" ? "₺" : Name(to))}",
            BigCaption = $"{amount.ToString("N0", Turkish)} {Name(from)}",
            Rows = [new CardRow("Kaynak", source)]
        });
        return new QuickReply($"{amount.ToString("N0", Turkish)} {Name(from)} yaklaşık {formatted} {Name(to)} eder.");
    }

    // ---------- Alışkanlıklar ----------

    /// <summary>Bir rutin ya da uygulama kullanıldı; alışkanlık kaydına yazılır.</summary>
    private void RecordHabit(string key, string label) => Habits?.Record(key, label, DateTime.Now);

    /// <summary>
    /// Şu an önerilecek bir alışkanlık varsa sorusunu döndürür ve "evet" denince yapılacak işi bekletir:
    /// "Genelde bu saatlerde çalışma modu rutinini çalıştırıyorsun. Çalıştırayım mı?"
    /// </summary>
    public string? HabitSuggestion()
    {
        if (!Settings.HabitSuggestions || Habits is not { } habits || HasPendingConfirmation || Rhythm?.Snapshot() is { IsAway: true })
        {
            return null;
        }

        if (habits.Suggest(DateTime.Now) is not { } suggestion)
        {
            return null;
        }

        var parts = suggestion.Key.Split(':', 2);
        var target = parts.Length == 2 ? parts[1] : suggestion.Label;
        if (parts[0] == "rutin")
        {
            Ask("Alışkanlık", async token => await RoutineReplyAsync(target, token).ConfigureAwait(false) ?? new QuickReply("Rutini çalıştıramadım."));
            return $"Genelde bu saatlerde {suggestion.Label} rutinini çalıştırıyorsun. Çalıştırayım mı?";
        }

        Ask("Alışkanlık", _ => Task.FromResult(FindApp(target) is { } app ? new QuickReply(Open(app)) : new QuickReply($"{target} bulunamadı.")));
        return $"Genelde bu saatlerde {suggestion.Label} uygulamasını açıyorsun. Açayım mı?";
    }

    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    }
}
