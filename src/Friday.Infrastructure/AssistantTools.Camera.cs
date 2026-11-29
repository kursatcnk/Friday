using System.Runtime.InteropServices.WindowsRuntime;
using Friday.Core;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

namespace Friday.Infrastructure;

/// <summary>
/// Kameradan tek bir kare: "elimdekine bak", "kameraya tuttuğum soruyu oku", "bu kağıtta ne yazıyor". Kamera yalnızca
/// kullanıcı açıkça isteyince açılır (Windows'un kamera ışığı yanar), tek kare alınıp hemen kapanır; kare yalnızca bellekte
/// tutulur, yerel görme modeline verilir ve atılır. Windows'ta masaüstü uygulamalarının kamera izni kapalıysa söylenir.
/// </summary>
public sealed partial class AssistantTools
{
    private async Task<string> LookThroughCameraAsync(string question, CancellationToken cancellationToken)
    {
        byte[] jpeg;
        try
        {
            jpeg = await CameraFrameAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException)
        {
            return "Kameraya erişimim yok. Windows Ayarları > Gizlilik ve güvenlik > Kamera'da \"Masaüstü uygulamalarının kameraya erişmesine izin ver\"i aç.";
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.COMException or InvalidOperationException or TimeoutException)
        {
            FridayLog.Info("Kamera açılamadı: " + exception.Message);
            return "Kamerayı açamadım; bağlı olmayabilir ya da başka bir uygulama kullanıyor olabilir.";
        }

        if (jpeg.Length == 0)
        {
            return "Kameradan görüntü alamadım.";
        }

        ledger.Record(DataFlow.Local, "Kamera", "tek kare alındı · bellekte işlendi, kaydedilmedi, yerel modele verildi");
        return (await chat.CompleteAsync(
            Settings.VisionModel,
            "Kullanıcının kamerasından alınmış tek bir kareye bakıyorsun; kullanıcı bunu açıkça istedi. Soruyu gördüğüne göre Türkçe, " +
            "kısa ve net cevapla; cevabın sesli okunacak, markdown kullanma. Kullanıcı bir kağıt, kitap ya da ekran tutuyorsa üzerindeki " +
            "yazıyı oku; bir soru ya da problem ise çözümünü adım adım ama kısa anlat. Bir şey tutuyorsa ne olduğunu söyle. Görüntü " +
            "bulanık ya da karanlıksa bunu söyle ve kağıdı kameraya yaklaştırmasını iste. Kişinin görünüşü hakkında yorum yapma; " +
            "görmediğin şeyi uydurma.",
            string.IsNullOrWhiteSpace(question) ? "Kamerada ne görüyorsun?" : question,
            [jpeg],
            "0",
            cancellationToken).ConfigureAwait(false)).Trim();
    }

    /// <summary>Varsayılan kameradan JPEG kare; otomatik pozlama otursun diye açtıktan sonra kısa bir süre beklenir.</summary>
    private static async Task<byte[]> CameraFrameAsync(CancellationToken cancellationToken)
    {
        using var capture = new MediaCapture();
        await capture.InitializeAsync(new MediaCaptureInitializationSettings
        {
            StreamingCaptureMode = StreamingCaptureMode.Video,
        }).AsTask(cancellationToken).WaitAsync(TimeSpan.FromSeconds(8), cancellationToken).ConfigureAwait(false);

        // İlk kareler çoğu kamerada karanlık ya da bulanık gelir.
        await Task.Delay(900, cancellationToken).ConfigureAwait(false);
        using var stream = new InMemoryRandomAccessStream();
        await capture.CapturePhotoToStreamAsync(ImageEncodingProperties.CreateJpeg(), stream).AsTask(cancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(8), cancellationToken).ConfigureAwait(false);

        var bytes = new byte[stream.Size];
        stream.Seek(0);
        await stream.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None).AsTask(cancellationToken).ConfigureAwait(false);
        return bytes;
    }
}
