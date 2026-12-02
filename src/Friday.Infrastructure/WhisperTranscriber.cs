using System.Text;
using Friday.Core;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace Friday.Infrastructure;

/// <summary>
/// Sesi bilgisayarda, GPU üzerinde (Vulkan) yazıya döker. Ses hiçbir yere gönderilmez. Uzun süre kullanılmazsa
/// GPU'dan boşaltılır; kısayola basılınca kullanıcı konuşurken yeniden yüklenir.
/// </summary>
public sealed class WhisperTranscriber : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private string _modelPath = "";
    private FridaySettings _settings = new();
    private string _prompt = "";

    public string RuntimeLabel { get; private set; } = "";

    public bool IsLoaded => _processor is not null;

    /// <summary>Whisper'a verilen ipucu (bkz. <see cref="HearingVocabulary"/>); boşsa yalnızca asistanın adı.</summary>
    public string Prompt => _prompt.Length > 0 ? _prompt : HearingVocabulary.Prompt(_settings.AssistantName, []);

    /// <summary>
    /// İpucunu değiştirir (kullanıcının dünyasındaki adlar). Model yüklüyse çözümleyici hemen yeni ipucuyla kurulur;
    /// değilse bir sonraki yüklemede kullanılır.
    /// </summary>
    public async Task SetPromptAsync(string prompt)
    {
        if (string.Equals(prompt, _prompt, StringComparison.Ordinal))
        {
            return;
        }

        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            _prompt = prompt;
            if (_factory is not null && _processor is not null)
            {
                _processor.Dispose();
                _processor = Build(_factory);

                // Yeni çözümleyicinin ilk çözümlemesi yavaştır (~0,5 sn); kullanıcının ilk sözünde beklenmesin.
                await foreach (var _ in _processor.ProcessAsync(new float[MicrophoneRecorder.SampleRate / 2]).ConfigureAwait(false))
                {
                }
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Configure(string modelPath, FridaySettings settings)
    {
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException($"Whisper modeli bulunamadı: {modelPath}. setup.ps1'i çalıştırın.");
        }

        _modelPath = modelPath;
        _settings = settings;
    }

    /// <summary>Yüklü değilse modeli GPU'ya yükler ve ısındırır; yüklüyse hemen döner.</summary>
    public async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_processor is not null)
            {
                return;
            }

            await Task.Run(Load, cancellationToken).ConfigureAwait(false);

            // İlk çözümleme GPU çekirdeklerini derler; ilk soruda beklememek için sahte sesle ısındırılır.
            var warmup = new float[MicrophoneRecorder.SampleRate];
            await foreach (var _ in _processor!.ProcessAsync(warmup, cancellationToken).ConfigureAwait(false))
            {
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Modeli GPU'dan boşaltır; bir sonraki kullanımda yeniden yüklenir.</summary>
    public async Task UnloadAsync()
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            _caption?.Dispose();
            _caption = null;
            _processor?.Dispose();
            _factory?.Dispose();
            _processor = null;
            _factory = null;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<string> TranscribeAsync(float[] samples, CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var text = new StringBuilder();
            await foreach (var segment in _processor!.ProcessAsync(samples, cancellationToken).ConfigureAwait(false))
            {
                text.Append(segment.Text);
            }

            var heard = TranscriptFilter.Normalize(text.ToString());

            // Sessizlikte ipucunu "duymak" kullanıcının sözü sayılmaz.
            return HearingVocabulary.IsEcho(heard, Prompt) ? "" : heard;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Canlı altyazı için yazıya döker: komut ipucu yok, dil kendiliğinden bulunur (ya da verilen dil). Aynı model
    /// kullanılır, GPU'ya ikinci kez yüklenmez; yalnızca ayrı bir çözümleyici kurulur. Dönen dil iki harflik koddur.
    /// </summary>
    public async Task<(string Text, string Language)> TranscribeCaptionAsync(float[] samples, string language, CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_processor is null || _factory is null)
            {
                return ("", "");
            }

            if (_caption is null || _captionLanguage != language)
            {
                _caption?.Dispose();
                _caption = _factory.CreateBuilder()
                    .WithLanguage(language)
                    .WithNoContext()
                    .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 2, 8))
                    .Build();
                _captionLanguage = language;
            }

            var text = new StringBuilder();
            var detected = "";
            await foreach (var segment in _caption.ProcessAsync(samples, cancellationToken).ConfigureAwait(false))
            {
                text.Append(segment.Text);
                if (detected.Length == 0 && segment.Language is { Length: > 0 } code)
                {
                    detected = code;
                }
            }

            return (text.ToString().Trim(), detected.Length > 0 ? detected : language == "auto" ? "" : language);
        }
        finally
        {
            _lock.Release();
        }
    }

    private WhisperProcessor? _caption;
    private string _captionLanguage = "";

    private void Load()
    {
        _factory = WhisperFactory.FromPath(_modelPath, new WhisperFactoryOptions
        {
            UseGpu = true,
            UseFlashAttention = true
        });
        RuntimeLabel = RuntimeOptions.LoadedLibrary?.ToString() switch
        {
            "Cuda" => "GPU (CUDA)",
            "Vulkan" => "GPU (Vulkan)",
            _ => "CPU"
        };

        _processor = Build(_factory);
    }

    private WhisperProcessor Build(WhisperFactory factory) =>
        factory.CreateBuilder()
            .WithLanguage(string.IsNullOrWhiteSpace(_settings.Language) ? "auto" : _settings.Language)
            .WithNoContext()
            .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 2, 8))
            .WithBeamSearchSamplingStrategy(strategy => strategy.WithBeamSize(3))
            // Asistanın adı ve kullanıcının dünyasındaki özel adlar önceden duyurulur; doğru yazılırlar.
            .WithPrompt(Prompt)
            .Build();

    public void Dispose()
    {
        _caption?.Dispose();
        _processor?.Dispose();
        _factory?.Dispose();
        _lock.Dispose();
    }
}
