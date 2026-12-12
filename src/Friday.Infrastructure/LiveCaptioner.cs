using System.Runtime.InteropServices;
using System.Threading.Channels;
using Friday.Core;
using NAudio.Wave;

namespace Friday.Infrastructure;

/// <summary>
/// Canlı altyazı: bilgisayardan çıkan sesi (WASAPI loopback: video, ders, toplantı) ya da mikrofonu dinler, konuşmayı
/// Whisper ile bu bilgisayarda yazıya döker ve istenirse yerel dil modeliyle çevirir. Ses diske yazılmaz, hiçbir yere
/// gönderilmez; döküm yalnızca bellekte durur ("altyazıyı kaydet" denmedikçe). Yalnızca kullanıcı açınca çalışır.
/// </summary>
public sealed class LiveCaptioner(WhisperTranscriber whisper, OllamaChatClient chat, PrivacyLedger ledger) : IDisposable
{
    private static readonly TimeSpan TranslationTimeout = TimeSpan.FromSeconds(20);

    private readonly object _gate = new();
    private IWaveIn? _capture;
    private CancellationTokenSource? _stop;
    private Channel<float[]>? _chunks;
    private CaptionSegmenter? _segmenter;
    private AudioResampler? _resampler;
    private Timer? _silenceTimer;
    private long _lastDataTicks;
    private bool _silenceFed;
    private volatile bool _muted;
    private volatile bool _holding;

    /// <summary>Oturumun dökümü (bellekte).</summary>
    public CaptionTranscript Transcript { get; } = new();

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

    public CaptionSource Source { get; private set; }

    public CaptionTranslation Translation { get; private set; }

    /// <summary>Tercümanda karşı tarafın dili (Whisper kodu).</summary>
    public string Partner { get; private set; } = "en";

    /// <summary>Tercüman modunda bir sözün çevirisi hazır; FridayAssistant onu karşı tarafın diliyle sesli söyler.</summary>
    public event EventHandler<InterpretedLine>? Interpreted;

    /// <summary>Yeni satır geldi ya da bir satırın çevirisi tamamlandı.</summary>
    public event EventHandler<CaptionLine>? LineChanged;

    /// <summary>Altyazı açıldı (true) ya da kapandı (false).</summary>
    public event EventHandler<bool>? RunningChanged;

    /// <summary>
    /// Friday konuşurken altyazı sesi dinlemez: bilgisayar sesi dinlenirken Friday'in kendi cevabı altyazıya düşmesin.
    /// </summary>
    public bool Muted
    {
        get => _muted;
        set => _muted = value;
    }

    /// <summary>Tercüman çeviriyi okurken mikrofon dinlenmez (Friday kendi sesini çevirmesin).</summary>
    public bool Holding
    {
        get => _holding;
        set => _holding = value;
    }

    /// <summary>Altyazıyı başlatır (açıksa önce kapatır); ses aygıtı açılamazsa açıklamasıyla InvalidOperationException.</summary>
    public void Start(CaptionSource source, CaptionTranslation translation, string model, string microphone, string partner = "en")
    {
        Stop(record: false);
        lock (_gate)
        {
            Transcript.Clear(DateTime.Now);
            IWaveIn capture;
            try
            {
                // WasapiLoopbackCapture NAudio 3'te eskimiş sayılıyor ama varsayılan çıkış aygıtının kopyasını alan en yalın yol;
                // yeni WasapiRecorder IWaveIn değil ve aygıtı elle bulmayı gerektiriyor.
#pragma warning disable CS0618
                capture = source == CaptionSource.System
                    ? new WasapiLoopbackCapture()
                    : new WaveIn { DeviceNumber = MicrophoneIndex(microphone), WaveFormat = new WaveFormat(16_000, 16, 1), BufferMilliseconds = 100 };
#pragma warning restore CS0618
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException or NAudio.MmException)
            {
                throw new InvalidOperationException(source == CaptionSource.System ? "Bilgisayarın ses çıkışı dinlenemedi." : "Mikrofon açılamadı.", exception);
            }

            var format = capture.WaveFormat;
            var stop = new CancellationTokenSource();
            var chunks = Channel.CreateBounded<float[]>(new BoundedChannelOptions(3) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
            var lines = Channel.CreateBounded<CaptionLine>(new BoundedChannelOptions(6) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
            _resampler = new AudioResampler(format.SampleRate, format.Channels);
            _segmenter = new CaptionSegmenter(silenceToCut: translation == CaptionTranslation.Interpret ? CaptionSegmenter.ConversationSilenceToCut : CaptionSegmenter.SilenceToCut);
            _chunks = chunks;
            _stop = stop;
            Source = source;
            Translation = translation;
            Partner = partner;
            _holding = false;
            capture.DataAvailable += (_, e) => OnData(e.Buffer, e.BytesRecorded, format);
            capture.RecordingStopped += (_, e) =>
            {
                if (e.Exception is { } problem)
                {
                    FridayLog.Warn($"Canlı altyazı: ses kesildi ({problem.Message})");
                }
            };
            try
            {
                capture.StartRecording();
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException or NAudio.MmException)
            {
                capture.Dispose();
                stop.Dispose();
                _chunks = null;
                _stop = null;
                throw new InvalidOperationException(source == CaptionSource.System ? "Bilgisayarın ses çıkışı dinlenemedi." : "Mikrofon açılamadı.", exception);
            }

            _capture = capture;
            _lastDataTicks = DateTime.UtcNow.Ticks;
            // Bilgisayar sesi kesilince (video durdu) loopback hiç veri vermez; yarım kalan son cümle beklemede kalmasın
            // diye bir kez sessizlik verilir.
            _silenceTimer = new Timer(_ => FridayLog.Guard("Canlı altyazı", FeedSilence), null, TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(400));
            _ = Task.Run(() => TranscribeLoopAsync(chunks.Reader, lines.Writer, stop.Token));
            _ = Task.Run(() => TranslateLoopAsync(lines.Reader, model, stop.Token));
            if (translation == CaptionTranslation.Interpret)
            {
                // Çeviri yönergesi önceden bir kez işlenir: ölçümde ilk çeviri 18 sn, sonrakiler ~0,2 sn sürüyordu.
                _ = Task.Run(() => WarmTranslationAsync(model, partner, stop.Token));
            }
        }

        ledger.Record(DataFlow.Local, "Canlı altyazı",
            $"{(source == CaptionSource.System ? "Bilgisayar sesi" : "Mikrofon")} bu bilgisayarda yazıya dökülüyor"
            + (translation == CaptionTranslation.None ? "" : " · çeviri yerel dil modelinde")
            + (translation == CaptionTranslation.Interpret ? " · tercüman: çeviri yerel sesle okunuyor" : "")
            + " · ses kaydedilmiyor");
        RunningChanged?.Invoke(this, true);
    }

    /// <summary>Altyazıyı kapatır; döküm yeni oturuma kadar bellekte kalır.</summary>
    public void Stop() => Stop(record: true);

    private void Stop(bool record)
    {
        bool wasRunning;
        lock (_gate)
        {
            wasRunning = _capture is not null;
            _silenceTimer?.Dispose();
            _silenceTimer = null;
            if (_capture is { } capture)
            {
                try
                {
                    capture.StopRecording();
                }
                catch (Exception exception) when (exception is COMException or InvalidOperationException or NAudio.MmException)
                {
                    // Aygıt zaten gitmiş olabilir (kulaklık çıkarıldı).
                }

                capture.Dispose();
            }

            _capture = null;
            _chunks?.Writer.TryComplete();
            _chunks = null;
            _stop?.Cancel();
            _stop?.Dispose();
            _stop = null;
        }

        if (wasRunning)
        {
            if (record)
            {
                ledger.Record(DataFlow.Local, "Canlı altyazı", $"Kapatıldı · {Transcript.Count} satır yalnızca bellekte");
            }

            RunningChanged?.Invoke(this, false);
        }
    }

    private void OnData(byte[] buffer, int bytes, WaveFormat format)
    {
        Interlocked.Exchange(ref _lastDataTicks, DateTime.UtcNow.Ticks);
        if (_muted || _holding || bytes <= 0)
        {
            return;
        }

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
        else if (format.BitsPerSample == 32)
        {
            samples = new float[bytes / 4];
            for (var index = 0; index < samples.Length; index++)
            {
                samples[index] = BitConverter.ToInt32(buffer, index * 4) / 2147483648f;
            }
        }
        else
        {
            return;
        }

        Feed(samples, resample: true);
    }

    private void Feed(float[] samples, bool resample)
    {
        lock (_gate)
        {
            if (_segmenter is not { } segmenter || _resampler is not { } resampler || _chunks is not { } chunks)
            {
                return;
            }

            if (resample)
            {
                _silenceFed = false;
            }

            var mono = resample ? resampler.Process(samples) : samples;
            foreach (var chunk in segmenter.Push(mono))
            {
                chunks.Writer.TryWrite(chunk);
            }
        }
    }

    private void FeedSilence()
    {
        var quiet = DateTime.UtcNow - new DateTime(Interlocked.Read(ref _lastDataTicks), DateTimeKind.Utc);
        if (quiet < TimeSpan.FromMilliseconds(700) || _silenceFed)
        {
            return;
        }

        _silenceFed = true;
        Feed(new float[16_000], resample: false);
    }

    private async Task TranscribeLoopAsync(ChannelReader<float[]> chunks, ChannelWriter<CaptionLine> lines, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var chunk in chunks.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                var (raw, language) = await whisper.TranscribeCaptionAsync(chunk, "auto", cancellationToken).ConfigureAwait(false);
                var text = CaptionText.Clean(raw);
                if (text.Length == 0)
                {
                    continue;
                }

                if (Translation == CaptionTranslation.Interpret && Interpreting.IsForFriday(text))
                {
                    // "Hey Friday", "tercümanı kapat": Friday'e söylenen söz çevrilip okunmaz.
                    continue;
                }

                var target = CaptionText.Target(Translation, language, Partner);
                if (Transcript.Add(text, language, DateTime.Now, pending: target is not null) is not { } line)
                {
                    continue;
                }

                LineChanged?.Invoke(this, line);
                if (target is not null)
                {
                    lines.TryWrite(line);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or ObjectDisposedException or FileNotFoundException)
        {
            FridayLog.Warn($"Canlı altyazı: yazıya dökülemedi ({exception.Message})");
        }
        finally
        {
            lines.TryComplete();
        }
    }

    private async Task TranslateLoopAsync(ChannelReader<CaptionLine> lines, string model, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var line in lines.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                if (CaptionText.Target(Translation, line.Language, Partner) is not { } target)
                {
                    continue;
                }

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TranslationTimeout);
                string translation;
                try
                {
                    var answer = await chat.CompleteAsync(model, Translation == CaptionTranslation.Interpret ? Interpreting.TranslationPrompt(target) : CaptionText.TranslationPrompt(target),
                        CaptionText.TranslationInput(line.Text, Transcript.Before(line.Id)), null, null, timeout.Token).ConfigureAwait(false);
                    translation = CaptionText.TranslationOutput(answer);
                }
                catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
                {
                    FridayLog.Warn($"Canlı altyazı: çevrilemedi ({exception.Message})");
                    translation = "";
                }

                if (Transcript.Translate(line.Id, translation) is { } done)
                {
                    LineChanged?.Invoke(this, done);
                    if (Translation == CaptionTranslation.Interpret && done.Translation.Length > 0)
                    {
                        Interpreted?.Invoke(this, new InterpretedLine(done, target));
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task WarmTranslationAsync(string model, string partner, CancellationToken cancellationToken)
    {
        try
        {
            await chat.CompleteAsync(model, Interpreting.TranslationPrompt(partner), CaptionText.TranslationInput("Merhaba.", ""), null, null, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            // İlk gerçek çeviri biraz bekler; o kadar.
        }
    }

    /// <summary>Ayarda seçili mikrofon; seçilmediyse Windows'un varsayılanı (-1).</summary>
    private static int MicrophoneIndex(string preference) =>
        string.IsNullOrWhiteSpace(preference) ? -1 : MicrophoneRecorder.Devices(preference).FirstOrDefault(-1);

    public void Dispose() => Stop(record: false);
}
