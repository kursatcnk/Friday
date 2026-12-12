using System.Runtime.InteropServices;
using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Pano geçmişi (isteğe bağlı, varsayılan kapalı): kopyalanan son 30 metin yalnızca bellekte tutulur, diske yazılmaz,
/// Friday kapanınca silinir. Saniyede bir yalnızca Windows'un "pano değişti mi" sayacına bakılır; değişmediyse panoya
/// dokunulmaz.
/// </summary>
public sealed partial class ClipboardHistory : IDisposable
{
    private const int MaxItems = 30;
    private const int MaxCharacters = 4000;

    private readonly object _gate = new();
    private readonly List<ClipEntry> _items = [];
    private Timer? _timer;
    private uint _sequence;

    public bool IsRunning => _timer is not null;

    /// <summary>Geçmiş değişti (yeni kayıt, silme, temizleme); Pano sayfası yenilenir.</summary>
    public event EventHandler? Changed;

    /// <summary>En yeniden eskiye.</summary>
    public IReadOnlyList<string> Items => [.. Entries.Select(entry => entry.Text)];

    /// <summary>En yeniden eskiye, kopyalandıkları anla.</summary>
    public IReadOnlyList<ClipEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return [.. _items];
            }
        }
    }

    public void Enable(bool enabled)
    {
        lock (_gate)
        {
            if (enabled && _timer is null)
            {
                _sequence = NativeMethods.GetClipboardSequenceNumber();
                _timer = new Timer(_ => FridayLog.Guard("Pano geçmişi", Poll), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
            }
            else if (!enabled)
            {
                _timer?.Dispose();
                _timer = null;
                _items.Clear();
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Bir kaydı geçmişten siler.</summary>
    public bool Remove(string text)
    {
        bool removed;
        lock (_gate)
        {
            removed = _items.RemoveAll(entry => entry.Text == text) > 0;
        }

        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    /// <summary>Bütün geçmişi siler (pano geçmişi açık kalır); silinen sayı.</summary>
    public int Clear()
    {
        int count;
        lock (_gate)
        {
            count = _items.Count;
            _items.Clear();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return count;
    }

    /// <summary>Yeni bir metin geldiyse başa ekler; aynısı varsa başa taşır.</summary>
    public void Add(string text) => Add(text, DateTime.Now);

    public void Add(string text, DateTime at)
    {
        var clean = text.Length > MaxCharacters ? text[..MaxCharacters] : text;
        if (clean.Trim().Length == 0)
        {
            return;
        }

        lock (_gate)
        {
            _items.RemoveAll(entry => entry.Text == clean);
            _items.Insert(0, new ClipEntry(clean, at));
            if (_items.Count > MaxItems)
            {
                _items.RemoveAt(_items.Count - 1);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Poll()
    {
        var sequence = NativeMethods.GetClipboardSequenceNumber();
        if (sequence == _sequence)
        {
            return;
        }

        _sequence = sequence;
        // Parola yöneticileri kopyaladıkları parolayı "geçmişe alma" diye işaretler; Windows'un kendi pano geçmişi de bunlara
        // uyar. Eskiden Friday bunları da saklıyordu; sonra "panodaki 2. metin" ile modele ya da telefona gidebiliyordu.
        if (Private())
        {
            return;
        }

        // Parola, anahtar, kart numarası, giriş/sıfırlama bağlantısı ve tek başına doğrulama kodu saklanmaz (bkz. ClipKinds.Sensitive).
        var text = ClipboardText.Get();
        if (!ClipKinds.Sensitive(text))
        {
            Add(text);
        }
    }

    /// <summary>Panodaki içerik geçmişe alınmamak üzere işaretlenmiş mi (parola yöneticileri, gizli pencereler)?</summary>
    private static bool Private() =>
        PrivateFormats.Value.Any(format => format != 0 && NativeMethods.IsClipboardFormatAvailable(format));

    private static readonly Lazy<uint[]> PrivateFormats = new(() =>
    [
        NativeMethods.RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"),
        NativeMethods.RegisterClipboardFormatW("CanIncludeInClipboardHistory"),
        NativeMethods.RegisterClipboardFormatW("Clipboard Viewer Ignore"),
    ]);

    public void Dispose() => Enable(false);

    private static partial class NativeMethods
    {
        [LibraryImport("user32.dll")]
        internal static partial uint GetClipboardSequenceNumber();

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        internal static partial uint RegisterClipboardFormatW(string name);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool IsClipboardFormatAvailable(uint format);
    }
}
