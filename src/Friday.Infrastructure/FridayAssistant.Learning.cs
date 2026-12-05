using Friday.Core;

namespace Friday.Infrastructure;

/// <summary>Kendi kendine öğrenme: servis açılışta bağlanır, boşta kalınca çalışır, sesle istenen turun sonucu söylenir.</summary>
public sealed partial class FridayAssistant
{
    private void StartLearning(string issuesFile)
    {
        if (_tools.Learner is not { } learner)
        {
            return;
        }

        learner.IssuesFile = issuesFile;
        learner.MayRun = () => State == AssistantState.Idle && RhythmCoach.IdleTime() >= IntentLearner.IdleNeeded;
        learner.Finished += (_, message) => Announce(message);
        learner.Activate();
        learner.Start();
    }
}
