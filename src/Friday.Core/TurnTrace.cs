using System.Diagnostics;

namespace Friday.Core;

/// <summary>Bir turdaki tek adım: turun başından beri geçen süre, türü ("Karar", "Model", "Araç", "Koruma"…) ve açıklaması.</summary>
public sealed record TraceStep(double Milliseconds, string Kind, string Text);

/// <summary>
/// Bir isteğin Friday'in içinden geçişi: hangi yoldan cevaplandı (hızlı yol, birleşik komut, dil modeli), hangi adımlar
/// atıldı, ilk söz ne zaman geldi, bilgisayardan bir şey çıktı mı. "Beyin" sayfası bunu canlı gösterir.
/// </summary>
public sealed record TurnTrace(DateTime At, string Question, string Path, IReadOnlyList<TraceStep> Steps, double FirstMilliseconds,
    double TotalMilliseconds, IReadOnlyList<string> Outbound);

/// <summary>Tur boyunca adımları toplar; günlük satırları, model ölçümleri ve araç çağrıları buraya akar.</summary>
public sealed class TurnTracer
{
    private readonly object _gate = new();
    private readonly List<TraceStep> _steps = [];
    private readonly List<string> _outbound = [];
    private readonly Stopwatch _clock = new();
    private string _question = "";
    private double _first = -1;
    private bool _running;

    /// <summary>Yeni bir tur başlar; önceki adımlar silinir.</summary>
    public void Start(string question)
    {
        lock (_gate)
        {
            _steps.Clear();
            _outbound.Clear();
            _question = question;
            _first = -1;
            _running = true;
            _clock.Restart();
        }
    }

    /// <summary>Bir adım ekler (tur sürmüyorsa yok sayılır: arka plandaki işler karışmasın).</summary>
    public void Add(string kind, string text)
    {
        lock (_gate)
        {
            if (_running && _steps.Count < 60)
            {
                _steps.Add(new TraceStep(_clock.Elapsed.TotalMilliseconds, kind, text));
            }
        }
    }

    /// <summary>Günlük satırını türüne göre adım yapar; gecikme satırları ilk sözün zamanıdır.</summary>
    public void AddLog(string line)
    {
        if (line.StartsWith("Gecikme", StringComparison.Ordinal))
        {
            lock (_gate)
            {
                if (_running && _first < 0)
                {
                    _first = _clock.Elapsed.TotalMilliseconds;
                }
            }

            return;
        }

        Add(KindOf(line), line);
    }

    /// <summary>Bu turda bilgisayardan çıkan bir veri (ör. hava durumu servisi).</summary>
    public void Outbound(string what)
    {
        lock (_gate)
        {
            if (_running)
            {
                _outbound.Add(what);
            }
        }
    }

    /// <summary>Turu bitirir; tur sürmüyorsa null.</summary>
    public TurnTrace? Finish(string path)
    {
        lock (_gate)
        {
            if (!_running)
            {
                return null;
            }

            _running = false;
            var total = _clock.Elapsed.TotalMilliseconds;
            return new TurnTrace(DateTime.Now, _question, path, [.. _steps], _first < 0 ? total : _first, total, [.. _outbound]);
        }
    }

    /// <summary>Günlük satırının türü: araç, yineleme, koruma, birleşik komut ya da karar.</summary>
    public static string KindOf(string line) => line switch
    {
        _ when line.StartsWith("Araçlar:", StringComparison.Ordinal) => "Araç",
        _ when Has(line, "yinelen", "kesildi", "boş döndü", "örneklen") => "Yineleme",
        _ when Has(line, "engellendi", "atlandı", "iddia", "okunmadı") => "Koruma",
        _ when Has(line, "Birleşik komut") => "Birleşik",
        _ when Has(line, "Ajan modu") => "Ajan",
        _ => "Karar"
    };

    private static bool Has(string line, params string[] words) => words.Any(word => line.Contains(word, StringComparison.Ordinal));
}
