using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>Pano sayfasında bir kayıt.</summary>
public sealed record ClipView(string Text, string Preview, string Kind, string When, bool IsLink);

/// <summary>"Pano" sayfası: kopyalanan son metinler (yalnızca bellekte), arama, kopyala / not al / aç / sil.</summary>
public sealed partial class PanelViewModel
{
    public ObservableCollection<ClipView> Clips { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle), nameof(PageSubtitle))]
    private bool _isClipboard;

    [ObservableProperty]
    private string _clipQuery = "";

    [ObservableProperty]
    private string _clipMessage = "";

    [ObservableProperty]
    private bool _clipsEmpty = true;

    partial void OnIsClipboardChanged(bool value)
    {
        if (value)
        {
            ClipMessage = "";
            RefreshClips();
        }
    }

    partial void OnClipQueryChanged(string value) => RefreshClips();

    partial void OnClipboardHistoryEnabledChanged(bool value)
    {
        if (IsClipboard)
        {
            RefreshClips();
        }
    }

    /// <summary>Pano geçmişi değişti; sayfa açıksa liste yenilenir.</summary>
    public void RefreshClips()
    {
        if (!IsClipboard)
        {
            return;
        }

        var now = DateTime.Now;
        var entries = _actions.Clips().Where(entry => ClipKinds.Matches(entry, ClipQuery)).ToList();
        Fill(Clips, entries.Select(entry => new ClipView(entry.Text, ClipKinds.Preview(entry.Text), ClipKinds.Label(entry.Kind), ClipKinds.Ago(entry.At, now),
            entry.Kind == ClipKind.Link)));
        ClipsEmpty = Clips.Count == 0;
    }

    [RelayCommand]
    private void CopyClip(string text)
    {
        _actions.CopyClip(text);
        ClipMessage = "Panoya kopyalandı; istediğin yere Ctrl+V ile yapıştırabilirsin.";
    }

    [RelayCommand]
    private void NoteClip(string text)
    {
        var link = ClipKinds.Of(text) == ClipKind.Link || ClipKinds.Extract(text, ClipKind.Link) is not null && text.Trim().Length < 300;
        _actions.AddNote(text.Trim());
        ClipMessage = link ? "Bağlantı notlarına eklendi." : "Notlarına eklendi.";
    }

    [RelayCommand]
    private void PhoneClip(string text)
    {
        ClipMessage = _actions.ShareToPhone(text);
    }

    [RelayCommand]
    private void OpenClip(string text)
    {
        ClipMessage = _actions.OpenClipLink(text) ? "Bağlantı tarayıcıda açıldı." : "Bu kayıtta açılacak bir web bağlantısı yok.";
    }

    [RelayCommand]
    private void RemoveClip(string text)
    {
        _actions.RemoveClip(text);
        RefreshClips();
    }

    [RelayCommand]
    private void ClearClips()
    {
        var count = _actions.ClearClips();
        ClipMessage = count > 0 ? $"{count} kayıt silindi." : "";
        RefreshClips();
    }

    [RelayCommand]
    private void EnableClipboardHistory() => ClipboardHistoryEnabled = true;
}
