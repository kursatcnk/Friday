using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Friday.Core;

namespace Friday.Desktop;

/// <summary>Haritada bir düğüm: tuvaldeki konumu (sol üst), adı, bilgi sayısı ve bilgileri.</summary>
public sealed record MapNodeView(string Name, string Count, double X, double Y, bool IsSelf, IReadOnlyList<MapFact> Facts);

/// <summary>Merkezden bir düğüme çizgi.</summary>
public sealed record MapLineView(double X1, double Y1, double X2, double Y2);

/// <summary>
/// Hafıza haritası: merkezde "Sen", çevresinde Friday'in tanıdığı kişiler ve her birinin hakkında bildikleri (bkz.
/// <see cref="MemoryMap"/>). Altta her düğümün bilgileri silinebilir kartlarda durur.
/// </summary>
public sealed partial class PanelViewModel
{
    private const double MapWidth = 900;
    private const double MapHeight = 420;
    private const double NodeWidth = 150;
    private const double NodeHeight = 54;

    public ObservableCollection<MapNodeView> MapNodes { get; } = [];

    public ObservableCollection<MapLineView> MapLines { get; } = [];

    /// <summary>Hafıza sayfası liste yerine harita olarak gösteriliyor.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMemoryMap), nameof(ShowMemoryList))]
    private bool _memoryAsMap;

    public bool ShowMemoryMap => IsMemory && MemoryAsMap;

    public bool ShowMemoryList => IsMemory && !MemoryAsMap;

    [ObservableProperty]
    private string _memoryMapSummary = "";

    [RelayCommand]
    private void ToggleMemoryMap() => MemoryAsMap = !MemoryAsMap;

    private void RefreshMemoryMap()
    {
        var nodes = MemoryMap.Build(_allMemories.Select(item => (item.Id, item.Text, MemoryText.ForDisplay(item.Text))));
        MapNodes.Clear();
        MapLines.Clear();
        if (nodes.Count == 0)
        {
            MemoryMapSummary = "Henüz hiçbir şey bilmiyorum.";
            return;
        }

        var (centerX, centerY) = (MapWidth / 2, MapHeight / 2);
        var self = nodes.FirstOrDefault(node => node.Key == MemoryMap.Self);
        var others = nodes.Where(node => node.Key != MemoryMap.Self).Take(12).ToList();
        foreach (var (node, index) in others.Select((node, index) => (node, index)))
        {
            // Çevredeki düğümler bir elips üzerinde eşit aralıklı; ilki üstte.
            var angle = (2 * Math.PI * index / others.Count) - (Math.PI / 2);
            var (x, y) = (centerX + (Math.Cos(angle) * (MapWidth / 2 - NodeWidth / 2 - 10)), centerY + (Math.Sin(angle) * (MapHeight / 2 - NodeHeight / 2 - 6)));
            MapLines.Add(new MapLineView(centerX, centerY, x, y));
            MapNodes.Add(new MapNodeView(node.Name, Count(node.Facts.Count), x - NodeWidth / 2, y - NodeHeight / 2, false, node.Facts));
        }

        MapNodes.Insert(0, new MapNodeView("Sen", Count(self?.Facts.Count ?? 0), centerX - NodeWidth / 2, centerY - NodeHeight / 2, true, self?.Facts ?? []));
        MemoryMapSummary = $"{_allMemories.Count} bilgi, {others.Count} kişi ve şey hakkında. Bir bilgiyi silmek için üzerine gel.";
    }

    private static string Count(int facts) => facts == 1 ? "1 bilgi" : $"{facts} bilgi";
}
