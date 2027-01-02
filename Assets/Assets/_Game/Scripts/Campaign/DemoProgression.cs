using System;
using System.Collections.Generic;
using System.Linq;
using Cooker.Campaign;

namespace Cooker.Demo
{
    // One cumulative mask for the real scene AND runtime supply factories.
    // These are affordances, not cosmetic visibility or recipe requirements.
    [Flags]
    public enum DemoUnlock
    {
        None=0, SteakStation=1, BasicSeasoning=2, PrepCounter=4, Chili=8,
        MixingCounter=16, SweetSourInputs=32, PotatoSupply=64
    }

    public enum DemoOrderKey { IntroSteak, SpicySteak, SweetSourFries }
    public enum DemoPhase { Arriving, Cooking, Judged, Complete }
    public enum DemoTransitionKind { None, ReloadStage, Finish, RestartDemo }

    public readonly struct DemoTransition
    {
        public readonly DemoTransitionKind Kind;
        public readonly int StageIndex;
        public readonly DemoUnlock Unlocks, NewlyUnlocked;
        internal DemoTransition(DemoTransitionKind kind,int stageIndex,DemoUnlock unlocks,DemoUnlock newlyUnlocked)
        { Kind=kind; StageIndex=stageIndex; Unlocks=unlocks; NewlyUnlocked=newlyUnlocked; }
    }

    // Optional real observed state for short, non-blocking hints. Nothing
    // here grants cooking progress, flavor, physics or customer score.
    public readonly struct DemoHintState
    {
        public readonly bool HasHeatedFood, FirstFaceSeared, BothFacesSeared,
            ChiliApplied, SweetInputAdded, SourInputAdded, MixtureCombined, Plated, SaucePlated;
        public DemoHintState(bool hasHeatedFood=false,bool firstFaceSeared=false,bool bothFacesSeared=false,
            bool chiliApplied=false,bool sweetInputAdded=false,bool sourInputAdded=false,
            bool mixtureCombined=false,bool plated=false,bool saucePlated=false)
        {
            HasHeatedFood=hasHeatedFood; FirstFaceSeared=firstFaceSeared; BothFacesSeared=bothFacesSeared;
            ChiliApplied=chiliApplied; SweetInputAdded=sweetInputAdded; SourInputAdded=sourInputAdded;
            MixtureCombined=mixtureCombined; Plated=plated; SaucePlated=saucePlated;
        }
    }

    public sealed class DemoStage
    {
        public int Index { get; }
        public string Customer { get; }
        public string Title { get; }
        public string Request { get; }
        public string UnlockMessage { get; }
        public DemoOrderKey OrderKey { get; }
        public DemoUnlock Unlocks { get; }
        public IReadOnlyList<TasteTarget> TasteTargets { get; }
        public bool HasTasteBrief => TasteTargets.Count>0;
        internal DemoStage(int index,DemoOrderKey orderKey,string customer,string title,string request,
            string unlockMessage,DemoUnlock unlocks,params TasteTarget[] targets)
        {
            Index=index; OrderKey=orderKey; Customer=customer; Title=title; Request=request;
            UnlockMessage=unlockMessage; Unlocks=unlocks;
            TasteTargets=Array.AsReadOnly(targets.ToArray());
        }
        public bool Allows(DemoUnlock flags) => flags != DemoUnlock.None && (Unlocks & flags)==flags;

        // Hints are deliberately advisory. The player can learn by
        // experimenting, then choose to retry or continue after feedback.
        public string Hint(DemoHintState observed)
        {
            if (observed.Plated && OrderKey!=DemoOrderKey.SweetSourFries) return "Check your plate, then serve whenever you're ready.";
            switch (OrderKey)
            {
                case DemoOrderKey.IntroSteak:
                    if (!observed.HasHeatedFood) return "Put the steak in the pan and turn on the heat.";
                    if (!observed.FirstFaceSeared && !observed.BothFacesSeared) return "Watch the first side turn brown, then flip it.";
                    if (!observed.BothFacesSeared) return "Give the other side time to sear.";
                    return "Check the doneness and move the steak onto the plate.";
                case DemoOrderKey.SpicySteak:
                    if (!observed.ChiliApplied) return "The red chili shaker is unlocked. Add heat to the steak; pepper is not chili.";
                    if (!observed.HasHeatedFood) return "Cook the steak in the pan.";
                    if (!observed.BothFacesSeared) return "Sear both sides and check the doneness.";
                    return "Plate the steak. The customer will judge its actual chili heat.";
                case DemoOrderKey.SweetSourFries:
                    if (!observed.SweetInputAdded || !observed.SourInputAdded) return "Try sugar and lemon together in the new mixing area.";
                    if (!observed.MixtureCombined) return "Mix the sweet and sour ingredients into a sauce.";
                    if (!observed.HasHeatedFood) return "Cut the potato, gather fries and drop them into the basket. Start the fryer (K).";
                    if (!observed.Plated) return "Lift the basket by its handle, aim at the plate and tap SPACE to tip the golden fries.";
                    if (!observed.SaucePlated) return "Fries plated! Hold G over the mixed bowl, then tap SPACE over the plate.";
                    return "Check your plate, then serve whenever you're ready.";
                default: return "";
            }
        }
    }

    public static class DemoCatalog
    {
        const DemoUnlock First=DemoUnlock.SteakStation;
        const DemoUnlock Second=First|DemoUnlock.BasicSeasoning|DemoUnlock.PrepCounter|DemoUnlock.Chili;
        const DemoUnlock Third=Second|DemoUnlock.MixingCounter|DemoUnlock.SweetSourInputs|DemoUnlock.PotatoSupply;
        public static readonly IReadOnlyList<DemoStage> Stages=Array.AsReadOnly(new[]
        {
            new DemoStage(0,DemoOrderKey.IntroSteak,"Theo","First service",
                "Just a nicely seared steak, please. Take your time.",
                "Your first counter is open.",First),
            new DemoStage(1,DemoOrderKey.SpicySteak,"Alex","Turn up the heat",
                "I'd love a fiery steak. Really spicy, but still nicely cooked.",
                "A prep counter and seasonings are now open.",Second,
                new TasteTarget(TasteAxis.ChiliHeat,65,92)),
            new DemoStage(2,DemoOrderKey.SweetSourFries,"Maya","A little sweet, a little sour",
                "Golden fries with a sweet-and-sour sauce. Surprise me with your balance.",
                "The mixing counter, potato, sugar and lemon are now open.",Third,
                new TasteTarget(TasteAxis.Sweet,45,80),new TasteTarget(TasteAxis.Sour,45,80))
        });
    }

    // Adapter creates this from an actual immutable PlateResult and maps
    // the currently served order. No cooking or tasting is simulated here.
    public sealed class DemoServeResult
    {
        public DemoOrderKey OrderKey { get; }
        public bool HasFood { get; }
        public int Score { get; }
        public string Feedback { get; }
        public TasteAssessment Taste { get; }
        public IReadOnlyList<TechniqueEvidence> Evidence { get; }
        public DemoServeResult(DemoOrderKey orderKey,bool hasFood,int score,string feedback,
            TasteAssessment taste=null,IEnumerable<TechniqueEvidence> evidence=null)
        {
            if (!Enum.IsDefined(typeof(DemoOrderKey),orderKey)) throw new ArgumentOutOfRangeException(nameof(orderKey));
            if (score<0 || score>100) throw new ArgumentOutOfRangeException(nameof(score));
            OrderKey=orderKey; HasFood=hasFood; Score=score; Feedback=feedback??""; Taste=taste;
            // Keep factual observations immutable and do not infer deliberate
            // misinformation from mistakes in this first playable demo.
            Evidence=Array.AsReadOnly((evidence??Array.Empty<TechniqueEvidence>()).Where(e=>e!=null)
                .Select(e=>new TechniqueEvidence(e.Ingredient,e.Technique)).ToArray());
        }
    }

    public sealed class DemoSession
    {
        readonly List<DemoServeResult> completed=new();
        public int StageIndex { get; private set; }
        public int StageCount => DemoCatalog.Stages.Count;
        public DemoStage Stage => DemoCatalog.Stages[StageIndex];
        public DemoUnlock Unlocks => Stage.Unlocks;
        public DemoPhase Phase { get; private set; }=DemoPhase.Arriving;
        public DemoServeResult CurrentResult { get; private set; }
        public IReadOnlyList<DemoServeResult> CompletedResults => completed.AsReadOnly();
        public int RetryCount { get; private set; }
        public int AverageScore => completed.Count==0?0:(int)Math.Round(completed.Average(r=>r.Score));

        public bool BeginCooking()
        {
            if(Phase!=DemoPhase.Arriving)return false;
            Phase=DemoPhase.Cooking;return true;
        }

        static bool MatchesTargets(DemoStage stage,TasteAssessment taste)
        {
            if (!stage.HasTasteBrief) return taste==null||!taste.Applicable;
            if (taste==null||!taste.HasFood||!taste.Applicable||taste.Results.Count!=stage.TasteTargets.Count) return false;
            foreach(var t in stage.TasteTargets)
            {
                if(!taste.Results.Any(r=>r.Target.Axis==t.Axis&&r.Target.Min==t.Min&&r.Target.Max==t.Max&&
                    r.Target.MinimumCoverage==t.MinimumCoverage))return false;
            }
            return true;
        }

        public bool Submit(DemoServeResult result)
        {
            if(Phase!=DemoPhase.Cooking || result==null || !result.HasFood ||
                result.OrderKey!=Stage.OrderKey || !MatchesTargets(Stage,result.Taste))return false;
            CurrentResult=result;Phase=DemoPhase.Judged;return true;
        }

        public bool TryAdvance(bool playerHolding,out DemoTransition transition)
        {
            transition=default;
            if(playerHolding||Phase!=DemoPhase.Judged||CurrentResult==null)return false;
            var old=Unlocks;
            completed.Add(CurrentResult);
            CurrentResult=null;
            if(StageIndex+1==StageCount)
            {
                Phase=DemoPhase.Complete;
                transition=new DemoTransition(DemoTransitionKind.Finish,StageIndex,Unlocks,DemoUnlock.None);
            }
            else
            {
                StageIndex++;Phase=DemoPhase.Arriving;
                transition=new DemoTransition(DemoTransitionKind.ReloadStage,StageIndex,Unlocks,Unlocks&~old);
            }
            return true;
        }

        // Retry the current customer without awarding an unlock or adding a
        // second score/evidence record; explicit full restart clears the run.
        public bool TryRetry(bool playerHolding,out DemoTransition transition)
        {
            transition=default;
            if(playerHolding||Phase==DemoPhase.Complete)return false;
            CurrentResult=null;Phase=DemoPhase.Arriving;RetryCount++;
            transition=new DemoTransition(DemoTransitionKind.ReloadStage,StageIndex,Unlocks,DemoUnlock.None);
            return true;
        }

        public bool TryRestart(bool playerHolding,out DemoTransition transition)
        {
            transition=default;
            if(playerHolding)return false;
            completed.Clear();StageIndex=0;CurrentResult=null;RetryCount=0;Phase=DemoPhase.Arriving;
            transition=new DemoTransition(DemoTransitionKind.RestartDemo,StageIndex,Unlocks,DemoUnlock.None);
            return true;
        }

        // Only after the last accepted ticket. Specific observations are
        // factual from the finalized plates, never invented from low scores.
        public string FinishHook
        {
            get
            {
                if(Phase!=DemoPhase.Complete)return "";
                var facts=completed.SelectMany(r=>r.Evidence).ToArray();
                var fact=facts.FirstOrDefault(e=>e.IsMistake)??facts.FirstOrDefault();
                return fact==null?"One of today's customers left a note. Someone wants to see more of your cooking.":
                    $"Someone left a note about {fact.Description}. Strange… who is studying your kitchen?";
            }
        }
    }
}
