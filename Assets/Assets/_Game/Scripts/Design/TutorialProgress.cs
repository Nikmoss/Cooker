// Keeps the player guidance independent from the simulator, scene and input.
// Tips never gate cooking or serving. A player can skip, review or hide them.
public enum TutorialStep
{
    Pickup, SeasonSteak, SearFirstFace, SearSecondFace, BasteAndRest, CutPotato,
    FryPotato, SeasonAndServe
}

public struct TutorialObservation
{
    public bool pickedFood;
    public bool steakSeasoned;
    public bool steakCooking;
    public bool firstSear;
    public bool bothSeared;
    public bool steakRestingReady;
    public bool potatoCut;
    public bool friesReady;
    public bool served;
}

public sealed class TutorialProgress
{
    public const int StepCount = 8;
    public TutorialStep Step { get; private set; }
    public bool Visible { get; private set; } = true;
    public bool Completed { get; private set; }
    public bool Reviewing { get; private set; }

    public void ToggleVisible()
    {
        if (!Completed) Visible = !Visible;
    }

    public void Next()
    {
        if (Completed) return;
        Reviewing = false;
        if ((int)Step < StepCount - 1) Step = (TutorialStep)((int)Step + 1);
    }

    public void Previous()
    {
        if (Completed || (int)Step == 0) return;
        Step = (TutorialStep)((int)Step - 1);
        Reviewing = true;
    }

    // One guided step per observation. Earlier milestones can be fulfilled
    // out of order: for example a player may season after cooking.
    public bool Observe(TutorialObservation o)
    {
        if (Completed) return false;
        if (o.served)
        {
            Completed = true;
            return true;
        }
        if (Reviewing) return false;
        bool ready = Step switch
        {
            TutorialStep.Pickup => o.pickedFood || o.steakCooking || o.firstSear || o.potatoCut,
            TutorialStep.SeasonSteak => o.steakSeasoned || o.steakCooking || o.firstSear || o.bothSeared,
            TutorialStep.SearFirstFace => o.firstSear || o.bothSeared,
            TutorialStep.SearSecondFace => o.bothSeared,
            TutorialStep.BasteAndRest => o.steakRestingReady,
            TutorialStep.CutPotato => o.potatoCut || o.friesReady,
            TutorialStep.FryPotato => o.friesReady,
            _ => false
        };
        if (ready) Next();
        return ready;
    }
}
