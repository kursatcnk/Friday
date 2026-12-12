using System.Runtime.InteropServices;
using Friday.Core;
using NAudio.Wave;

namespace Friday.Infrastructure;

/// <summary>
/// Geri sar (bkz. <see cref="Rewind"/>): bilgisayardan çıkan sesi (WASAPI loopback) sürekli dinler ve son iki dakikasını
/// 16 kHz mono olarak yalnızca bellekte tutar (~7,5 MB). Ses diske yazılmaz; sorulunca Whisper ile bu bilgisayarda yazıya
/// dökülür. Friday konuşurken tampona sessizlik yazılır: kendi cevabı "videoda ne dedi" sorusuna karışmasın.
/// </summary>
public sealed class AudioRewind(WhisperTranscriber whisper, PrivacyLedger ledger) : IDisposable
{
    private const int Rate = 16_000;

    private readonly AudioRing _ring = new(Rate * Rewind.MaxSeconds);
    private readonly object _gate = new();
    private IWaveIn? _capture;
    private AudioResampler? _resampler;
    private long _lastTicks;
    private volatile bool _muted;
    private bool _disposed;
    private Timer? _restart;

    /// <summary>Friday konuşurken tampon sessizlik alır.</summary>
    public bool Muted
    {
        get => _muted;
        set => _muted = value;
    }

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _capture is not null;
            }
        }
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _capture is not null)
            {
                return;
            }

            try
            {
#pragma warning disable CS0618 // bkz. LiveCaptioner: varsayılan çıkış aygıtının kopyasını alan en yalın yol.
                var capture = new WasapiLoopbackCapture();
#pragma warning restore CS0618
                var format = capture.WaveFormat;
                _resampler = new AudioResampler(format.SampleRate, format.Channels);
                capture.DataAvailable += (_, e) => OnData(e.Buffer, e.BytesRecorded, format);
                capture.RecordingStopped += (_, e) => OnStopped(e.Exception);
                capture.StartRecording();
                _capture = capture;
                _lastTicks = DateTime.UtcNow.Ticks;
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException or NAudio.MmException)
            {
                FridayLog.Warn($"Geri sar: bilgisayar sesi dinlenemedi ({exception.Message})");
                ScheduleRestart();
                return;
            }
        }

        ledger.Record(DataFlow.Local, "Geri sar", "Bilgisayar sesinin son 2 dakikası yalnızca bellekte tutuluyor · diske yazılmıyor, gönderilmiyor");
    }

    public void Stop()
    {
        lock (_gate)
        {
            _restart?.Dispose();
            _restart = null;
            StopCapture();
            _ring.Clear();
        }
    }

    /// <summary>Son <paramref name="seconds"/> saniyede duyulanın dökümü, araca dönecek cümleyle.</summary>
    public async Task<string> TranscribeAsync(int seconds, CancellationToken cancellationToken)
    {
        if (!IsRunning)
        {
            return "[Geri sarılamadı] Bilgisayarın ses çıkışı dinlenemiyor; duyulmuş bir konuşma yok. Kullanıcıya bunu söyle, bir şey uydurma.";
        }

        seconds = Math.Clamp(seconds, 5, Rewind.MaxSeconds);
        PadSilence();
        var samples = _ring.Last(seconds * Rate);
        if (samples.Length < Rate || Rewind.Loudness(samples) < 0.002)
        {
            return $"[Sessizlik] Son {seconds} saniyede bilgisayardan hiç ses gelmedi; söylenen bir şey yok, uydurma.";
        }

        var (raw, language) = await whisper.TranscribeCaptionAsync(samples, "auto", cancellationToken).ConfigureAwait(false);
        ledger.Record(DataFlow.Local, "Geri sar", $"Son {seconds} saniye bu bilgisayarda yazıya döküldü");
        return Rewind.Result(seconds, language, CaptionText.Clean(raw));
    }

    private void OnData(byte[] buffer, int bytes, WaveFormat format)
    {
        if (bytes <= 0 || _resampler is not { } resampler)
        {
            return;
        }

        PadSilence();
        Interlocked.Exchange(ref _lastTicks, DateTime.UtcNow.Ticks);
        float[] samples;
        if (format.Encoding == WaveFormatEncoding.IeeeFloat && format.BitsPerSample == 32)
        {
            samples = MemoryMarshal.Cast<byte, float>(buffer.AsSpan(0, bytes - (bytes % 4))).ToArray();
        }
        else if (format.BitsPerSample == 16)
        {
            samples = new float[bytes / 2];
            for (var index = 0; index < samples.Length; index++)
            {
                samples[index] = BitConverter.ToInt16(buffer, index * 2) / 32768f;
            }
        }
        else
        {
            return;
        }

        var mono = resampler.Process(samples);
        if (_muted)
        {
            _ring.WriteSilence(mono.Length);
        }
        else
        {
            _ring.Write(mono);
        }
    }

    /// <summary>Loopback ses yokken hiç veri vermez; o süre tampona sessizlik olarak eklenir ki "son 30 saniye" doğru kalsın.</summary>
    private void PadSilence()
    {
        var last = Interlocked.Read(ref _lastTicks);
        var gap = DateTime.UtcNow - new DateTime(last, DateTimeKind.Utc);
        if (gap > TimeSpan.FromMilliseconds(300) && Interlocked.CompareExchange(ref _lastTicks, DateTime.UtcNow.Ticks, last) == last)
        {
            _ring.WriteSilence((int)Math.Min(gap.TotalSeconds, Rewind.MaxSeconds) * Rate);
        }
    }

    private void OnStopped(Exception? problem)
    {
        if (problem is null)
        {
            return;
        }

        // Kulaklık takıldı ya da çıkarıldı: varsayılan çıkış aygıtı değişti. Birkaç saniye sonra yenisi dinlenir.
        FridayLog.Warn($"Geri sar: ses kesildi ({problem.Message}); yeniden bağlanılacak");
        lock (_gate)
        {
            StopCapture();
            ScheduleRestart();
        }
    }

    private void ScheduleRestart()
    {
        _restart?.Dispose();
        _restart = new Timer(_ => FridayLog.Guard("Ses geri sarma", Start), null, TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan);
    }

    private void StopCapture()
    {
        if (_capture is { } capture)
        {
            try
            {
                capture.StopRecording();
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException or NAudio.MmException)
            {
                // Aygıt zaten gitmiş olabilir.
            }

            capture.Dispose();
        }

        _capture = null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
        }

        Stop();
    }
}
