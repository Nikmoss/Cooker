using System;
using System.Collections.Generic;
using System.Linq;
using Cooker.Campaign;
using Cooker.Demo;

static class Program
{
    static int checks;
    static void Check(bool success,string label)
    {
        if(!success)throw new Exception("FAIL: "+label);
        checks++;
    }
    static TasteAssessment Taste(DemoStage stage,bool good=true)
    {
        if(!stage.HasTasteBrief)return null;
        var load=good?(stage.OrderKey==DemoOrderKey.SpicySteak?new TasteLoad(chiliHeat:240):
            new TasteLoad(sweet:140,sour:140)):default;
        return TasteModel.Assess(new[]{new TastePortion(100,load)},stage.TasteTargets);
    }
    static DemoServeResult Result(DemoStage stage,int score=100,bool goodTaste=true,bool hasFood=true,
        params TechniqueEvidence[] evidence)
        =>new DemoServeResult(stage.OrderKey,hasFood,score,"Actual judge fixture",Taste(stage,goodTaste),evidence);
    static void Start(DemoSession session)
    {
        Check(session.Phase==DemoPhase.Arriving&&session.BeginCooking(),"arriving to cooking");
        Check(!session.BeginCooking(),"arrival idempotent");
    }
    static void Serve(DemoSession session,int score=100,bool goodTaste=true,params TechniqueEvidence[] evidence)
    {
        Start(session);
        var result=Result(session.Stage,score,goodTaste,true,evidence);
        Check(session.Submit(result),"real fixture accepted");
        Check(session.CurrentResult==result&&session.Phase==DemoPhase.Judged,"immutable current judgment");
        Check(!session.Submit(result),"duplicate submit rejected");
    }
    static void Tutorial()
    {
        var first=new DemoTutorialProgress(0);
        Check(first.Step==DemoTutorialStep.Pickup&&first.Count==8&&first.Visible&&!first.Reviewing,"intro coach begins at pickup");
        Check(!first.Steps.Contains(DemoTutorialStep.SeasonSteak)&&!first.Steps.Contains(DemoTutorialStep.CutPotato)&&!first.Steps.Contains(DemoTutorialStep.Taste),"intro never teaches locked seasonings, knife or taste");
        Check(first.Observe(new DemoTutorialObservation{Picked=true})&&first.Step==DemoTutorialStep.HeatSkillet,"pickup real observation");
        first.Observe(new DemoTutorialObservation{Heated=true});Check(first.Step==DemoTutorialStep.SearFirst,"heat real observation");
        first.Observe(new DemoTutorialObservation{FirstSear=true});Check(first.Step==DemoTutorialStep.FlipSear,"first sear observation");
        first.Observe(new DemoTutorialObservation{BothSeared=true});Check(first.Step==DemoTutorialStep.Baste,"second sear observation");
        first.Observe(new DemoTutorialObservation{Basted=true});Check(first.Step==DemoTutorialStep.Rest,"actual baste gesture");
        first.Observe(new DemoTutorialObservation{Rested=true});Check(first.Step==DemoTutorialStep.PlateSteak,"rested actual ready mass");
        first.Observe(new DemoTutorialObservation{MainPlated=true});Check(first.Step==DemoTutorialStep.Serve&&!first.Completed,"serve remains advisory");
        first.Observe(new DemoTutorialObservation{Served=true});Check(first.Completed&&!first.Reviewing,"real judged plate completes tutorial");
        var skip=new DemoTutorialProgress(0);
        skip.Observe(new DemoTutorialObservation{BothSeared=true,Rested=true,MainPlated=true});
        Check(skip.Step==DemoTutorialStep.Serve&&skip.Observed(DemoTutorialStep.Baste),"dry-cooked finished steak can skip optional butter and prior tips");
        skip.Observe(default);Check(skip.Step==DemoTutorialStep.Serve,"observed milestones never regress on movement");
        skip.Previous();Check(skip.Reviewing&&skip.Step==DemoTutorialStep.PlateSteak,"manual review earlier tip");
        skip.ToggleVisible();Check(!skip.Visible&&skip.Reviewing,"hide preserves review");
        skip.Next();Check(!skip.Reviewing&&skip.Step==DemoTutorialStep.Serve,"next resumes actual progress");
        skip.ToggleVisible();Check(skip.Visible,"show restores coach");
        var middle=new DemoTutorialProgress(1);
        Check(middle.Step==DemoTutorialStep.SeasonSteak&&middle.Steps.Contains(DemoTutorialStep.Taste)&&!middle.Steps.Contains(DemoTutorialStep.CutPotato),"second ticket teaches only unlocked seasonings and real tasting");
        middle.Observe(new DemoTutorialObservation{BothSeared=true,Rested=true,MainPlated=true});
        Check(middle.Step==DemoTutorialStep.SeasonSteak,"steak cooked first may season afterward");
        middle.Observe(new DemoTutorialObservation{SteakSeasoned=true});Check(middle.Step==DemoTutorialStep.Taste,"out-of-order seasoning completes only its own tip");
        middle.Observe(new DemoTutorialObservation{Tasted=true});Check(middle.Step==DemoTutorialStep.Serve,"actual taste preview advances");
        var late=new DemoTutorialProgress(2);Check(late.Step==DemoTutorialStep.CutPotato&&late.Count==10,"third ticket starts potato and basket progression");
        late.Observe(new DemoTutorialObservation{SauceCombined=true,SauceCollected=true,SaucePlated=true});
        Check(late.Step==DemoTutorialStep.CutPotato&&late.Observed(DemoTutorialStep.PlateSauce),"prepare sauce first without switching away from uncooked fries");
        late.Observe(new DemoTutorialObservation{PotatoCut=true});Check(late.Step==DemoTutorialStep.LoadBasket,"cut actual potatoes");
        late.Observe(new DemoTutorialObservation{BasketLoaded=true});Check(late.Step==DemoTutorialStep.FryPotato,"actual basket loading");
        late.Observe(new DemoTutorialObservation{FriesReady=true,BasketLifted=true});Check(late.Step==DemoTutorialStep.TipBasket,"lifted but not plated isn't a completed tip");
        late.Observe(new DemoTutorialObservation{MainPlated=true});Check(late.Step==DemoTutorialStep.ReturnBasket,"real settled plating");
        late.Observe(new DemoTutorialObservation{BasketReturned=true});Check(late.Step==DemoTutorialStep.SeasonFries,"basket restored");
        late.Observe(new DemoTutorialObservation{FriesSeasoned=true});Check(late.Step==DemoTutorialStep.Taste,"previously plated sauce tips skipped correctly");
        late.Observe(new DemoTutorialObservation{Tasted=true});Check(late.Step==DemoTutorialStep.Serve,"third real taste");
        var direct=new DemoTutorialProgress(2);
        direct.Observe(new DemoTutorialObservation{MainPlated=true,BasketReturned=true,FriesSeasoned=true,SauceCombined=true});
        Check(direct.Step==DemoTutorialStep.PlateSauce,"real hand-plated fries can skip basket steps; mixed but unplated sauce needs guidance");
        direct.Observe(new DemoTutorialObservation{SaucePlated=true});Check(direct.Step==DemoTutorialStep.Taste,"direct bowl plating also completes sauce step");
        var review=new DemoTutorialProgress(2);review.Next();Check(review.Reviewing&&review.Step==DemoTutorialStep.LoadBasket,"manual skip only changes review, not observations");
        review.Observe(new DemoTutorialObservation{PotatoCut=true});Check(review.AutomaticIndex==1&&review.Reviewing,"real observations continue during manual review");
        review.FollowAutomatic();Check(!review.Reviewing&&review.Step==DemoTutorialStep.LoadBasket,"follow actual observations again");
        var early=new DemoTutorialProgress(0);early.Observe(new DemoTutorialObservation{Served=true});Check(early.Completed&&early.ObservedCount==1,"valid actual serve never gated by tutorial");
        var session=new DemoSession();session.BeginCooking();
        Check(session.TryRetry(false,out _)&&session.StageIndex==0,"retry same stage");
        var retry=new DemoTutorialProgress(session.StageIndex);
        Check(retry.Step==DemoTutorialStep.Pickup&&retry.Visible&&!retry.Reviewing&&retry.ObservedCount==0,"retry fresh real observations");
        Check(session.TryRestart(false,out _)&&new DemoTutorialProgress(session.StageIndex).Step==DemoTutorialStep.Pickup,"restart fresh introductory coach");
    }
    static void Main()
    {
        Tutorial();
        var stages=DemoCatalog.Stages;
        Check(stages.Count==3,"three short customer stages");
        var first=DemoUnlock.SteakStation;
        var second=first|DemoUnlock.BasicSeasoning|DemoUnlock.PrepCounter|DemoUnlock.Chili;
        var third=second|DemoUnlock.MixingCounter|DemoUnlock.SweetSourInputs|DemoUnlock.PotatoSupply;
        Check(stages[0].Unlocks==first,"start steak only");
        Check(stages[1].Unlocks==second,"seasoning/prep/chili stage");
        Check(stages[2].Unlocks==third,"mixing/sweet sour/potato stage");
        Check(!stages[0].Allows(DemoUnlock.Chili)&&!stages[0].Allows(DemoUnlock.PrepCounter),"locked counter and supply");
        Check(stages[1].Allows(DemoUnlock.BasicSeasoning|DemoUnlock.Chili)&&!stages[1].Allows(DemoUnlock.MixingCounter),"middle stage supports chili only");
        Check(stages[2].Allows(third)&&!stages[2].Allows(DemoUnlock.None)&&!stages[2].Allows((DemoUnlock)128),"strict mask checks");
        Check(!stages[0].HasTasteBrief&&stages[1].TasteTargets.Count==1&&stages[2].TasteTargets.Count==2,"no locked taste requirement initially");
        Check(stages[1].TasteTargets[0].Axis==TasteAxis.ChiliHeat&&stages[1].TasteTargets[0].Min==65,"real chili target");
        Check(stages[2].TasteTargets.All(t=>t.Min==45&&t.Max==80)&&stages[2].TasteTargets.Any(t=>t.Axis==TasteAxis.Sour)&&stages[2].TasteTargets.Any(t=>t.Axis==TasteAxis.Sweet),"independent sweet and sour");
        Check(stages[0].Hint(default).Contains("pan")&&stages[0].Hint(new DemoHintState(hasHeatedFood:true)).Contains("brown"),"heat hint uses observed state");
        Check(stages[0].Hint(new DemoHintState(hasHeatedFood:true,firstFaceSeared:true)).Contains("other side"),"flip hint");
        Check(stages[0].Hint(new DemoHintState(bothFacesSeared:true,hasHeatedFood:true)).Contains("doneness"),"two sides hint");
        Check(stages[1].Hint(default).Contains("chili")&&stages[1].Hint(new DemoHintState(chiliApplied:true)).Contains("Cook"),"chili hint changes after actual application");
        Check(stages[2].Hint(default).Contains("sugar")&&stages[2].Hint(new DemoHintState(sweetInputAdded:true,sourInputAdded:true)).Contains("Mix"),"mixing hints");
        Check(stages[2].Hint(new DemoHintState(hasHeatedFood:true,plated:true)).Contains("sugar"),"fries plated first retains ingredient guidance");
        Check(stages[2].Hint(new DemoHintState(hasHeatedFood:true,sweetInputAdded:true,sourInputAdded:true,plated:true)).Contains("Mix"),"fries plated first retains mixing guidance");
        Check(stages[2].Hint(new DemoHintState(hasHeatedFood:true,sweetInputAdded:true,sourInputAdded:true,mixtureCombined:true,plated:true)).Contains("SPACE"),"mixed sauce still needs physical plating");
        Check(stages[2].Hint(new DemoHintState(hasHeatedFood:true,sweetInputAdded:true,sourInputAdded:true,mixtureCombined:true,plated:true,saucePlated:true)).Contains("serve"),"advisory serving hint only once sauce physically on plate");

        var session=new DemoSession();
        Check(session.StageIndex==0&&session.Unlocks==first&&session.CompletedResults.Count==0&&session.FinishHook=="","new clean run");
        Check(!session.TryAdvance(false,out _)&&!session.Submit(Result(session.Stage)),"cannot skip arrival");
        Start(session);
        Check(!session.Submit(Result(session.Stage,hasFood:false))&&!session.TryAdvance(false,out _),"empty cannot advance");
        Check(!session.Submit(Result(stages[1])),"wrong order cannot submit");
        var stale=new TechniqueEvidence("steak",Technique.Burnt,ExampleIntent.DeliberatelyMisleading);
        var tentative=Result(session.Stage,30,true,true,stale);
        Check(session.Submit(tentative)&&session.CurrentResult.Evidence[0].Intent==ExampleIntent.Unspecified,"actual fact but no intent inferred");
        Check(!session.TryAdvance(true,out var blocked)&&blocked.Kind==DemoTransitionKind.None&&session.StageIndex==0,"holding prevents unlock");
        Check(!session.TryRetry(true,out _)&&!session.TryRestart(true,out _),"holding prevents reset/retry");
        Check(session.TryRetry(false,out var retry)&&retry.Kind==DemoTransitionKind.ReloadStage&&retry.NewlyUnlocked==DemoUnlock.None,"optional retry reloads same stage");
        Check(session.CurrentResult==null&&session.RetryCount==1&&session.CompletedResults.Count==0,"retry discards tentative result");
        var actual=new TechniqueEvidence("steak",Technique.GoldenCrust);
        Serve(session,90,true,actual);
        Check(session.TryAdvance(false,out var unlock2)&&unlock2.Kind==DemoTransitionKind.ReloadStage&&unlock2.StageIndex==1&&unlock2.Unlocks==second&&unlock2.NewlyUnlocked==(second&~first),"first served unlock once");
        Check(!session.TryAdvance(false,out _)&&session.CompletedResults.Count==1&&session.AverageScore==90,"no duplicate advance");
        Start(session);
        Check(!session.Submit(new DemoServeResult(session.Stage.OrderKey,true,100,"no actual taste")),"missing taste adapter cannot serve");
        Check(!session.Submit(Result(stages[2])),"wrong stage result cannot be replayed");
        var wrongTaste=TasteModel.Assess(new[]{new TastePortion(100,new TasteLoad(chiliHeat:240))},new[]{new TasteTarget(TasteAxis.ChiliHeat,0,15)});
        Check(!session.Submit(new DemoServeResult(session.Stage.OrderKey,true,100,"wrong ranges",wrongTaste)),"wrong taste request cannot be reused");
        var emptyTaste=TasteModel.Assess(Array.Empty<TastePortion>(),session.Stage.TasteTargets);
        Check(!session.Submit(new DemoServeResult(session.Stage.OrderKey,true,100,"no edible portions",emptyTaste)),"empty taste cannot advance");
        var mistake=new TechniqueEvidence("steak",Technique.Undersalted);
        var low=Result(session.Stage,55,false,true,mistake);
        Check(low.Taste.HasFood&&!low.Taste.Passed&&session.Submit(low),"legitimate imperfect meal allowed to progress");
        Check(session.TryAdvance(false,out var unlock3)&&unlock3.StageIndex==2&&unlock3.Unlocks==third&&unlock3.NewlyUnlocked==(third&~second),"second unlock only new flags");
        Check(session.CompletedResults.Count==2,"two finalized records");
        Serve(session,100,true,new TechniqueEvidence("fries",Technique.CorrectDoneness));
        Check(session.TryAdvance(false,out var finish)&&finish.Kind==DemoTransitionKind.Finish&&finish.Unlocks==third&&finish.NewlyUnlocked==DemoUnlock.None,"last customer finishes without reload or extra station");
        Check(session.Phase==DemoPhase.Complete&&session.CompletedResults.Count==3&&session.FinishHook.Contains("undersalting the steak")&&!session.FinishHook.Contains("burning"),"actual finalized evidence hook, no discarded retry fact");
        Check(session.AverageScore==82&&!session.BeginCooking()&&!session.TryRetry(false,out _)&&!session.TryAdvance(false,out _),"completed shift stable and true average");
        Check(!session.TryRestart(true,out _)&&session.CompletedResults.Count==3,"holding prevents full restart");
        Check(session.TryRestart(false,out var restart)&&restart.Kind==DemoTransitionKind.RestartDemo&&restart.Unlocks==first&&session.StageIndex==0&&session.RetryCount==0&&session.CompletedResults.Count==0&&session.FinishHook=="","full replay resets all state");
        for(int i=0;i<3;i++){Serve(session,100);Check(session.TryAdvance(false,out _),"clean replay");}
        Check(session.FinishHook.Contains("left a note")&&!session.FinishHook.Contains("undercook"),"neutral hook with no factual evidence");

        // A randomized deterministic state-machine stress test. Reject blocked
        // transitions and keep phase, ordered ticket, mask and results coherent.
        var random=new Random(23);
        for(int run=0;run<100;run++)
        {
            var s=new DemoSession();
            for(int step=0;step<40;step++)
            {
                var oldStage=s.StageIndex; var oldPhase=s.Phase; var oldMask=s.Unlocks;
                bool held=random.Next(2)==0, accepted; DemoTransition t=default;
                switch(random.Next(5))
                {
                    case 0:s.BeginCooking();break;
                    case 1:s.Submit(Result(s.Stage,random.Next(101),random.Next(2)==0,random.Next(3)>0));break;
                    case 2:
                        accepted=s.TryAdvance(held,out t);
                        Check(!accepted||!held,"held never advances");
                        Check(accepted||s.StageIndex==oldStage&&s.Phase==oldPhase&&s.Unlocks==oldMask,"rejected advance no mutation");
                        if(accepted)Check(t.StageIndex==s.StageIndex&&t.Unlocks==s.Unlocks,"transition matches model");
                        break;
                    case 3:
                        accepted=s.TryRetry(held,out t);
                        Check(!accepted||!held&&s.StageIndex==oldStage&&s.Unlocks==oldMask,"retry preserves unlock");
                        break;
                    case 4:
                        accepted=s.TryRestart(held,out t);
                        Check(!accepted||!held&&s.StageIndex==0&&s.Unlocks==first,"restart to first mask");
                        break;
                }
                Check(s.StageIndex>=0&&s.StageIndex<s.StageCount&&s.Unlocks==stages[s.StageIndex].Unlocks,"valid index/mask invariant");
                Check(s.CompletedResults.Count==(s.Phase==DemoPhase.Complete?3:s.StageIndex),"exactly one finalized result per earlier stage");
                Check((s.CurrentResult!=null)==(s.Phase==DemoPhase.Judged),"pending result only when judged");
            }
        }
        Console.WriteLine($"Demo progression harness: {checks}/{checks} checks passed.");
    }
}
