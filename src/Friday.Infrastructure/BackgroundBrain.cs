namespace Friday.Infrastructure;

/// <summary>
/// Dil modelini arka planda kullanan işler (Okuduklarım özetleri, kendi kendine öğrenmenin benzer söyleyişleri) kullanıcı
/// konuşmaya ya da yazmaya başlayınca kesilir. Ollama aynı anda tek iş yapar; kullanıcının sorusu arka plan işinin
/// arkasında bekliyor, Friday da bu bekleyişi "gizli düşünme" sanıp turu kesip düşünme açık yineliyordu (20-30 sn).
/// </summary>
public static class BackgroundBrain
{
    private static readonly object Gate = new();
    private static CancellationTokenSource _current = new();

    /// <summary>Arka plan işinin isteğine verilir; kullanıcı gelince iptal olur.</summary>
    public static CancellationToken Token
    {
        get
        {
            lock (Gate)
            {
                return _current.Token;
            }
        }
    }

    /// <summary>Sürmekte olan arka plan model işlerini keser; sonrakiler yeni bir belirteçle başlar.</summary>
    public static void Yield()
    {
        CancellationTokenSource previous;
        lock (Gate)
        {
            previous = _current;
            _current = new CancellationTokenSource();
        }

        // Eski kaynak atılmaz: bağlı kaynaklar hâlâ ona kayıtlı olabilir; iptal edilmiş bir kaynak kaynak tutmaz.
        previous.Cancel();
    }
}
