using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cooker.Campaign;
using UnityEngine;

static class Program
{
    static int checks;
    static readonly SeasoningData salt=new(){name="Salt"}, pepper=new(){name="Pepper"};
    static readonly IngredientData steakData=new(){name="SteakData"}, potato=new(){name="PotatoData"}, butter=new(){name="Butter"};
    static readonly Requirement steakReq=new(){ingredient=steakData,minAmount=280,minCore=58,maxCore=68,minCrust=.6f,maxCrust=1.3f,bothSides=true,
        seasonings=new[]{new SeasoningNeed{seasoning=salt,min=2,max=5},new SeasoningNeed{seasoning=pepper,min=1.5f,max=3}}};
    static readonly Requirement fryReq=new(){ingredient=potato,minAmount=80,minCore=88,maxCore=100,minCrust=.5f,maxCrust=1.3f,
        seasonings=new[]{new SeasoningNeed{seasoning=salt,min=.5f,max=1.5f},new SeasoningNeed{seasoning=pepper,min=.5f,max=1.5f}}};
    static readonly Order alex=new(){customerName="Alex",dishName="Steak & fries",items=new[]{steakReq,fryReq}};
    static readonly Order maya=new(){customerName="Maya",dishName="Crispy fries",items=new[]{fryReq}};
    static readonly Order theo=new(){customerName="Theo",dishName="Medium-well steak",items=new[]{steakReq}};
    static void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);++checks;Console.WriteLine("PASS: "+name);}
    static FoodState Food(IngredientData data,float amount,float core,float crust,float saltDose,float pepperDose,bool both)
    {
        var f=new GameObject().Add(new FoodState());
        f.data=data;f.amount=amount;f.core=core;f.browning[0]=f.browning[1]=crust;
        f.AddSeasoning(salt,saltDose,0);f.AddSeasoning(pepper,pepperDose,0);
        if(both){f.AddSeasoning(salt,saltDose,1);f.AddSeasoning(pepper,pepperDose,1);}
        return f;
    }
    static FoodState Steak(float core=62,float crust=.8f,float saltDose=3,float pepperDose=2)=>Food(steakData,350,core,crust,saltDose,pepperDose,true);
    static FoodState[] Fries(float core=93,float crust=.8f,float saltDose=1,float pepperDose=1)=>Enumerable.Range(0,4).Select(_=>Food(potato,25,core,crust,saltDose,pepperDose,false)).ToArray();
    static bool Has(PlateResult r,string ingredient,Technique t)=>r.Evidence.Any(e=>e.Ingredient==ingredient&&e.Technique==t);
    static string Lines(params string[] lines)=>string.Join(Environment.NewLine,lines);
    static void Main()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var steak=Steak();var fries=Fries();var meal=fries.Append(steak).ToArray();
        var perfect=PlateJudge.Evaluate(alex,meal);
        Check(perfect.Score==100&&perfect.HasFood,"ordinary first ticket still scores 100");
        Check(perfect.Feedback==Lines("Steak: 350g (correct), 1 pc","  Doneness: 1 ready / 0 under / 0 over","  Serving core: 62°C","  Crust: 1 good / 0 pale / 0 dark / 0 burnt","  Salt: face 1 correct / face 2 correct","  Pepper: face 1 correct / face 2 correct","Potato: 100g (correct), 4 pc","  Doneness: 4 ready / 0 under / 0 over","  Serving core: 93°C","  Crust: 4 good / 0 pale / 0 dark / 0 burnt","  Salt: correct","  Pepper: correct"),"perfect ticket feedback exactly matches baseline");
        Check(Has(perfect,"steak",Technique.GoldenCrust)&&Has(perfect,"fries",Technique.BalancedSalt)&&Has(perfect,"steak",Technique.CorrectDoneness),"actual positive evidence from valid recipe criteria");
        Check(perfect.Evidence.All(e=>!e.IsMistake&&e.Intent==ExampleIntent.Unspecified),"perfect plate has no mistakes or intent");
        var badlyCooked=PlateJudge.Evaluate(alex,Fries(saltDose:2).Append(Steak(core:40)).ToArray());
        Check(badlyCooked.Score==78,"under-core and oversalt keep original score 78");
        Check(badlyCooked.Feedback==Lines("Steak: 350g (correct), 1 pc","  Doneness: 0 ready / 1 under / 0 over","  Serving core: 40°C","  Crust: 1 good / 0 pale / 0 dark / 0 burnt","  Salt: face 1 correct / face 2 correct","  Pepper: face 1 correct / face 2 correct","Potato: 100g (correct), 4 pc","  Doneness: 4 ready / 0 under / 0 over","  Serving core: 93°C","  Crust: 4 good / 0 pale / 0 dark / 0 burnt","  Salt: high on 100 %","  Pepper: correct"),"mistake feedback exactly matches baseline");
        Check(Has(badlyCooked,"steak",Technique.Undercooked)&&Has(badlyCooked,"fries",Technique.Oversalted),"actual salt and doneness mistakes are typed and named");
        Check(Has(badlyCooked,"steak",Technique.GoldenCrust)&&!Has(badlyCooked,"steak",Technique.CorrectDoneness)&&!Has(badlyCooked,"fries",Technique.BalancedSalt),"same plate can show success and mistake without false positives");
        Check(badlyCooked.Evidence.Take(2).All(e=>e.IsMistake),"mistakes precede positive facts in a reveal");
        var uneven=Fries();uneven[0].AddSeasoning(salt,-1,0);uneven[1].AddSeasoning(salt,1,0);
        var mixed=PlateJudge.Evaluate(maya,uneven);
        Check(mixed.Score==95&&mixed.Feedback.Contains("uneven (low & high)"),"uneven salt still scores 95 with original feedback");
        Check(Has(mixed,"fries",Technique.Oversalted)&&Has(mixed,"fries",Technique.Undersalted)&&!Has(mixed,"fries",Technique.BalancedSalt),"uneven pieces retain both true salt observations");
        var pepperOnly=PlateJudge.Evaluate(maya,Fries(pepperDose:9));
        Check(Has(pepperOnly,"fries",Technique.BalancedSalt)&&!Has(pepperOnly,"fries",Technique.Oversalted),"pepper mistake cannot become an oversalt claim");
        var face=Steak();face.AddSeasoning(salt,4,1);
        var faceResult=PlateJudge.Evaluate(alex,new[]{face});
        Check(Has(faceResult,"steak",Technique.Oversalted),"both-side recipe catches excess salt on evaluated second face");
        var badCrust=Fries();badCrust[0].browning[2]=1.7f;badCrust[1].browning[0]=badCrust[1].browning[1]=.1f;
        var crust=PlateJudge.Evaluate(maya,badCrust);
        Check(Has(crust,"fries",Technique.Burnt)&&Has(crust,"fries",Technique.PaleCrust)&&!Has(crust,"fries",Technique.GoldenCrust),"burnt and pale observations follow actual scoring predicates");
        var tooDark=PlateJudge.Evaluate(maya,Fries(crust:1.4f));
        Check(!Has(tooDark,"fries",Technique.GoldenCrust)&&!Has(tooDark,"fries",Technique.Burnt),"dark but unburnt food is not invented as burnt or golden");
        var empty=PlateJudge.Evaluate(alex,Array.Empty<FoodState>());
        var extraOnly=PlateJudge.Evaluate(alex,new[]{Food(butter,90,20,0,9,0,false)});
        Check(!empty.HasFood&&empty.Score==0&&empty.Evidence.Count==0&&empty.Feedback=="Put food on the plate before serving.","empty plate has no factual evidence and exact feedback");
        Check(extraOnly.HasFood&&extraOnly.Score==0&&extraOnly.Evidence.Count==0,"accepted wrong ingredient alone yields no cooking facts");
        Check(PlateJudge.Evaluate(null,meal).Evidence.Count==0,"unconfigured order yields no evidence");
        Check(PlateJudge.Evaluate(maya,meal).Score==80,"extra ingredient penalty unchanged");
        steak.core=20;Check(perfect.Evidence.Any(e=>e.Technique==Technique.CorrectDoneness),"stored observation unaffected by later food mutation");

        var session=new ServiceSession(3,enableCampaign:true);var spy=session.Campaign;
        Check(spy!=null&&spy.Stage==StoryStage.Unrevealed,"campaign session starts one hidden run");
        var first=session.BeginCampaignTicket(alex.customerName,alex.dishName);
        Check(!first.IsReveal&&ReferenceEquals(first,session.BeginCampaignTicket(alex.customerName,alex.dishName)),"same ticket arrival is idempotent");
        Check(!session.Submit(badlyCooked)&&spy.Tickets.Count==0,"cannot record before actual arrival");
        Check(session.Arrive()&&!session.Submit(empty)&&spy.Tickets.Count==0,"empty submit records neither score nor fact");
        Check(session.Submit(badlyCooked)&&session.LastResult==badlyCooked&&session.LastResult.Score==78&&spy.Tickets.Count==1,"accepted first ticket snapshots both original grade and evidence");
        Check(!session.Submit(perfect)&&spy.Tickets.Count==1&&spy.Observations.Count==badlyCooked.Evidence.Count,"repeated Enter cannot duplicate or replace observation");
        Check(session.Advance()&&session.CampaignArrival==null&&session.OrderIndex==1,"next ticket clears stale arrival before scene carry");
        // Plate's pendingNext carries this exact session object on a clean reload.
        var carried=session;var second=carried.BeginCampaignTicket(maya.customerName,maya.dishName);
        Check(ReferenceEquals(carried.Campaign,spy)&&second.IsReveal&&spy.Stage==StoryStage.Revealed,"scene-carried session reveals on the next arrival");
        Check(second.Dialogue.Contains("undercooking the steak")&&second.Dialogue.Contains("oversalting the fries")&&second.Dialogue.Contains("Steak & fries"),"owner quotes exact prior mistakes, not aggregate score");
        Check(second.RevealedObservations.All(o=>o.TicketIndex==0&&o.Customer=="Alex"),"second reveal contains only first accepted plate facts");
        Check(ReferenceEquals(second,carried.BeginCampaignTicket(maya.customerName,maya.dishName)),"recreating view cannot reveal twice");
        Check(carried.Arrive()&&carried.Submit(mixed)&&spy.Stage==StoryStage.CookOffReady&&spy.Ending==EndingLead.ConventionalCookOff,"second observed completion reaches cook-off lead");
        int before=spy.Observations.Count;
        Check(carried.Advance()&&!carried.BeginCampaignTicket(theo.customerName,theo.dishName).IsReveal&&carried.Arrive(),"third ordinary customer arrives without another reveal");
        var badTheo=PlateJudge.Evaluate(theo,new[]{Steak(core:20,saltDose:9)});
        Check(carried.Submit(badTheo)&&spy.Observations.Count==before&&spy.Tickets.Last().Observations.Count==0,"ordinary Theo contributes score, not spy evidence");
        Check(!carried.Advance()&&carried.Phase==ServicePhase.Finished&&carried.Results.Count==3,"ordinary service reaches same finished state");
        Check(spy.MisleadingTicketCount==0&&spy.Observations.All(o=>o.Evidence.Intent==ExampleIntent.Unspecified),"unintentional mistakes do not unlock alternate lead");

        var noEvidence=new ServiceSession(3,enableCampaign:true);
        noEvidence.BeginCampaignTicket(alex.customerName,alex.dishName);noEvidence.Arrive();noEvidence.Submit(extraOnly);noEvidence.Advance();
        Check(!noEvidence.BeginCampaignTicket(maya.customerName,maya.dishName).IsReveal&&noEvidence.Campaign.Observations.Count==0,"no reveal invented when first accepted score has no identified evidence");
        var explicitIntent=new ServiceSession(2,enableCampaign:true);
        explicitIntent.BeginCampaignTicket("Alex","Steak");explicitIntent.Arrive();
        explicitIntent.Submit(new PlateResult("Steak",0,"fixture",true,new[]{new TechniqueEvidence("steak",Technique.Oversalted,ExampleIntent.DeliberatelyMisleading)}));
        Check(explicitIntent.Campaign.MisleadingTicketCount==0&&explicitIntent.Campaign.Observations[0].Evidence.Intent==ExampleIntent.Unspecified,"integration strips even fixture-supplied intent");
        var ordinary=new ServiceSession(3);
        Check(ordinary.Campaign==null&&ordinary.BeginCampaignTicket("Alex","Steak")==null&&ordinary.Arrive()&&ordinary.Submit(perfect),"ordinary service uses original path without campaign state");
        var fresh=new ServiceSession(3,enableCampaign:true);
        Check(fresh.Campaign!=spy&&fresh.Campaign.Observations.Count==0&&fresh.Results.Count==0&&!fresh.BeginCampaignTicket("Alex","Steak").IsReveal,"new shift/reset instance is completely clean");
        Console.WriteLine($"Campaign integration: {checks}/{checks} checks passed");
    }
}
