using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Kendi kendine öğrenme: "kendini eğit" turu başlatır, "bu hafta ne öğrendin" durumu söyler.</summary>
public sealed partial class AssistantTools
{
    /// <summary>Niyet modelinin kaçırdıklarını boşta öğrenen servis; yoksa öğrenme kapalıdır.</summary>
    public IntentLearner? Learner { get; set; }

    private QuickReply LearningCommand(string action)
    {
        if (Learner is not { } learner)
        {
            return new QuickReply("Kendi kendine öğrenme bu kurulumda kapalı.");
        }

        if (action != "egit")
        {
            return new QuickReply(learner.Describe());
        }

        if (learner.Busy)
        {
            return new QuickReply($"Zaten öğreniyorum: {learner.Status}. Bitince söylerim.");
        }

        learner.ImportIssues();
        var pending = learner.Store.Pending.Count;
        if (pending == 0)
        {
            return new QuickReply("Öğrenecek yeni söyleyiş yok. Bir isteğinde doğru aracı geç bulursam onu sıraya alırım; boşta kalınca kendiliğimden öğrenirim.");
        }

        _ = learner.LearnAsync(spoken: true, CancellationToken.None);
        var count = Math.Min(pending, IntentLearner.BatchLimit);
        return new QuickReply($"Tamam, {count} söyleyiş üzerinde çalışıyorum: Gemma benzerlerini üretecek, sonra yeni modeli 2.506 cümlelik testte "
                              + "eskisiyle karşılaştıracağım. Daha iyiyse devreye alırım; birkaç dakika sürer, bitince söylerim.");
    }
}
