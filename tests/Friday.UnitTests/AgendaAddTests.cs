using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>Ajanda sayfasındaki "Ekle" kutusu: hatırlatma, tekrarlı hatırlatma ve iş olarak eklemeli.</summary>
public sealed class AgendaAddTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly HttpClient _http = new();
    private readonly AssistantTools _tools;
    private readonly ReminderStore _reminders;
    private readonly TodoStore _todos;

    public AgendaAddTests()
    {
        var paths = new FridayPaths(_temp.Path);
        _reminders = new ReminderStore(Path.Combine(_temp.Path, "reminders.json"));
        _todos = new TodoStore(Path.Combine(_temp.Path, "todos.json"));
        _tools = new AssistantTools(_http, new OllamaChatClient(_http, new OllamaServer(paths, _http)),
            new MemoryStore(Path.Combine(_temp.Path, "memory.json")), new PrivacyLedger(_temp.Path), new ChatStore(Path.Combine(_temp.Path, "chats")),
            _reminders, new NoteStore(Path.Combine(_temp.Path, "notes.md")))
        {
            Todos = _todos
        };
    }

    [Theory]
    [InlineData("yarın 9'da dişçi")]
    [InlineData("her pazartesi 8'de spor")]
    [InlineData("akşam 8'de annemi ara")]
    public async Task AddsReminders(string text)
    {
        var reply = await _tools.AddToAgendaAsync(text, CancellationToken.None);
        Assert.StartsWith("Tamam", reply, StringComparison.Ordinal);
        Assert.Single(_reminders.Upcoming);
    }

    [Theory]
    [InlineData("cuma sunumu bitir")]
    [InlineData("süt al")]
    public async Task AddsTasks(string text)
    {
        var reply = await _tools.AddToAgendaAsync(text, CancellationToken.None);
        Assert.Contains("eklendi", reply, StringComparison.Ordinal);
        Assert.Single(_todos.Open);
    }

    public void Dispose()
    {
        _tools.Dispose();
        _http.Dispose();
        _temp.Dispose();
    }
}
