using Friday.Core;
using Friday.Infrastructure;

namespace Friday.UnitTests;

/// <summary>İndirme izleyicisi gerçek bir dosya sistemi izleyicisiyle, geçici bir klasörde (kullanıcının İndirilenler'i değil).</summary>
public class DownloadWatcherTests
{
    [Fact]
    public async Task FinishedInvoiceDownloadIsOffered()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-downloads-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            using var watcher = new DownloadWatcher();
            var found = new TaskCompletionSource<DownloadOffer>();
            watcher.Found += (_, offer) => found.TrySetResult(offer);
            watcher.Start(folder);

            var due = DateTime.Today.AddDays(20);
            // Tarayıcı gibi: önce yarım dosya, sonra yeniden adlandırma.
            var partial = Path.Combine(folder, "elektrik_faturasi.txt.crdownload");
            await File.WriteAllTextAsync(partial, $"Elektrik faturası. Ödenecek Tutar: 845,30 TL Son Ödeme Tarihi: {due:dd.MM.yyyy}");
            File.Move(partial, Path.Combine(folder, "elektrik_faturasi.txt"));

            var offer = await found.Task.WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Equal("fatura", offer.Kind);
            Assert.Equal(due.AddDays(-1).AddHours(10), offer.ReminderAt);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task OrdinaryDocumentStaysSilent()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "friday-downloads-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            using var watcher = new DownloadWatcher();
            var offered = false;
            watcher.Found += (_, _) => offered = true;
            watcher.Start(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "makale.txt"), "Yenilenebilir enerji hızla büyüyor. Kurulu güç artıyor.");
            await Task.Delay(TimeSpan.FromSeconds(6));
            Assert.False(offered);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
