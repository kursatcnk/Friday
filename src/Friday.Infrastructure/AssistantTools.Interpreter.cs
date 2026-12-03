using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>
/// Tercüman modu (bkz. <see cref="Interpreting"/>): canlı altyazının mikrofonla, iki yönlü çeviriyle çalışan hâli. Çeviriyi
/// sesli söyleme işini FridayAssistant yapar (<see cref="LiveCaptioner.Interpreted"/>).
/// </summary>
public sealed partial class AssistantTools
{
    private QuickReply InterpreterCommand(string action, string language)
    {
        if (Captions is not { } captions)
        {
            return new QuickReply("Tercüman şu an kullanılamıyor.");
        }

        if (Simplify(action) is "kapat" or "durdur")
        {
            if (!captions.IsRunning || captions.Translation != CaptionTranslation.Interpret)
            {
                return new QuickReply("Tercüman zaten kapalı.");
            }

            captions.Stop();
            return new QuickReply("Tercümanı kapattım.");
        }

        if (!Settings.Interpreter)
        {
            return new QuickReply("Tercüman modu kapalı. Ayarlar › Akıllı yardımcılar bölümünden açabilirsin.");
        }

        var partner = Interpreting.Find(language) ?? Interpreting.Partner(Settings.InterpreterLanguage);
        try
        {
            captions.Start(CaptionSource.Microphone, CaptionTranslation.Interpret, Settings.OllamaModel, Settings.MicrophoneDevice, partner.Code);
        }
        catch (InvalidOperationException exception)
        {
            FridayLog.Warn($"Tercüman açılamadı: {exception.InnerException?.Message ?? exception.Message}");
            return new QuickReply($"{exception.Message} Tercümanı açamadım.");
        }

        return new QuickReply($"Tercüman açık. Sen Türkçe konuşunca {partner.Name} söylüyorum, karşı taraf {partner.Name} konuşunca Türkçesini. " +
                              "Kapatmak için \"tercümanı kapat\" de.");
    }
}
