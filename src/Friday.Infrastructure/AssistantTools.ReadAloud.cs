using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>"Bu makaleyi bana oku", "okumaya devam": önündeki sayfa ya da belge bloklar halinde sesli okunur (bkz. ReadAloud).</summary>
public sealed partial class AssistantTools
{
    private IReadOnlyList<string> _readSentences = [];
    private int _readAt;

    private async Task<QuickReply> ReadAloudAsync(string action, CancellationToken cancellationToken)
    {
        string intro;
        if (Simplify(action) == "devam")
        {
            if (_readAt >= _readSentences.Count)
            {
                return new QuickReply(_readSentences.Count == 0 ? "Okuduğum bir şey yok; \"bu sayfayı bana oku\" diyebilirsin." : "Metnin sonuna geldik.");
            }

            intro = "Kaldığım yerden devam ediyorum.";
        }
        else
        {
            if (await FrontTextAsync(false, cancellationToken).ConfigureAwait(false) is not var (name, text) || ReadAloud.Sentences(text) is not { Count: > 0 } sentences)
            {
                return new QuickReply("Önünde sesli okuyabileceğim bir sayfa ya da belge göremedim.");
            }

            (_readSentences, _readAt) = (sentences, 0);
            intro = $"{Path.GetFileNameWithoutExtension(name)} okunuyor. Durdurmak için \"dur\" de.";
            ledger.Record(DataFlow.Local, "Sesli okuma", $"{name} bu bilgisayarda sesli okundu");
        }

        var block = ReadAloud.Block(_readSentences, _readAt);
        _readAt += block.Count;
        var steps = block.Select(sentence => new CoachStep(sentence)).ToList();
        steps.Add(new CoachStep(_readAt < _readSentences.Count
            ? $"Buraya kadar. Devam etmemi istersen \"okumaya devam\" de ({100 * _readAt / _readSentences.Count}% okundu)."
            : "Metin bitti."));
        return new QuickReply(intro, Script: steps);
    }
}
