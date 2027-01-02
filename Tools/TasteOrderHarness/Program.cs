using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class Program
{
    static int checks;
    static readonly IngredientData steak = new(){name="SteakData"}, sauce=new(){name="SauceData"};
    static FoodState Food(IngredientData data, float amount=100,float core=62,float crust=.8f)
    {
        var f=new GameObject().Add(new FoodState());
        f.data=data; f.amount=amount; f.core=core; f.browning[0]=f.browning[1]=crust;
        return f;
    }
    static Order OrderWith(params TasteNeed[] taste) => new(){
        dishName="Steak",customerName="Guest",request="A nicely seared steak, please.",
        items=new[]{new Requirement{ingredient=steak,minAmount=100,minCore=58,maxCore=68,minCrust=.6f,maxCrust=1.3f,bothSides=true}},
        tasteNeeds=taste
    };
    static TasteNeed Need(TasteAxis axis,float min,float max,float coverage=0)=>new(){axis=axis,min=min,max=max,minimumCoverage=coverage};
    static TastePortion Portion(double grams,double sweet=0,double sour=0,double chili=0)
        =>new TastePortion(grams,new TasteLoad(sweet:sweet,sour:sour,chiliHeat:chili));
    static void Check(bool success,string label)
    {
        if(!success)throw new Exception("FAIL: "+label);
        checks++;Console.WriteLine("PASS: "+label);
    }
    static void Main()
    {
        var spicy=OrderWith(Need(TasteAxis.ChiliHeat,65,92));
        var mild=OrderWith(Need(TasteAxis.ChiliHeat,0,15,1));
        var sweetSour=OrderWith(Need(TasteAxis.Sweet,45,80),Need(TasteAxis.Sour,45,80));
        var legacy=OrderWith(); var goodFood=new[]{Food(steak)};
        var hot=new[]{Portion(100,chili:240)};
        var bland=new[]{Portion(100)};
        var sweet=new[]{Portion(100,sweet:140)};
        var sour=new[]{Portion(100,sour:140)};
        var both=new[]{Portion(100,sweet:140,sour:140)};
        int calls=0;
        PlateJudge.CaptureTasteSnapshot=plated=>{calls++;return hot;};
        var legacyResult=PlateJudge.Evaluate(legacy,goodFood);
        Check(legacyResult.Score==100&&legacyResult.Taste==null&&calls==0,"legacy unchanged, never invokes new snapshot");
        Check(legacy.DisplayRequest==legacy.request&&legacy.TasteBrief=="","legacy ticket exact");
        var fromProvider=PlateJudge.Evaluate(spicy,goodFood);
        Check(calls==1&&fromProvider.Taste.Passed&&fromProvider.Score==100,"real entry point invokes registered snapshot exactly once");
        Check(spicy.DisplayRequest.Contains("very spicy"),"spicy ticket visible text");
        Check(sweetSour.DisplayRequest.Contains("sweet and sour"),"two-axis ticket text");
        Check(mild.DisplayRequest.Contains("mild")&&mild.DisplayRequest.Contains("throughout"),"mild and coverage visible");
        var sweetOnly=PlateJudge.Evaluate(sweetSour,goodFood,sweet);
        Check(sweetOnly.Score<75&&!sweetOnly.Taste.Passed&&sweetOnly.Feedback.Contains("not enough sour"),"sweet only cannot meet sweet-and-sour");
        Check(PlateJudge.Evaluate(sweetSour,goodFood,sour).Feedback.Contains("not enough sweet"),"sour only cannot meet sweet-and-sour");
        var bothResult=PlateJudge.Evaluate(sweetSour,goodFood,both);
        Check(bothResult.Score==100&&bothResult.Taste.Passed&&bothResult.Feedback.StartsWith("Taste: matched"),"sweet and sour both met");
        var spicyFail=PlateJudge.Evaluate(spicy,goodFood,bland);
        Check(spicyFail.Score<75&&spicyFail.Feedback.Contains("not spicy enough")&&spicyFail.RecipeScore==100,"too mild, raw recipe score retained");
        Check(PlateJudge.Evaluate(mild,goodFood,bland).Score==100,"mild request satisfied");
        Check(PlateJudge.Evaluate(mild,goodFood,hot).Feedback.Contains("too spicy"),"mild request rejects chili");
        Check(PlateJudge.Evaluate(spicy,goodFood,new[]{Portion(100,chili:1210)}).Score<75,"overheat rejects even a very-spicy request");
        var raw=PlateJudge.Evaluate(spicy,new[]{Food(steak,core:40)},hot);
        Check(raw.Score<=49&&raw.Taste.Passed&&raw.Feedback.Contains("1 under"),"perfect taste cannot rescue raw required ingredient");
        var burnt=PlateJudge.Evaluate(spicy,new[]{Food(steak,crust:1.6f)},hot);
        Check(burnt.Score<=49&&burnt.Taste.Passed&&burnt.Feedback.Contains("1 burnt"),"perfect taste cannot rescue burnt required ingredient");
        var wrong=PlateJudge.Evaluate(spicy,new[]{Food(sauce)},hot);
        Check(wrong.Score==0&&wrong.Feedback.Contains("MISSING"),"wrong ingredient cannot earn score from taste");
        Check(!PlateJudge.Evaluate(spicy,Array.Empty<FoodState>(),hot).HasFood,"empty physical plate cannot submit even with test snapshot");
        Check(!PlateJudge.Evaluate(spicy,goodFood,Array.Empty<TastePortion>()).HasFood,"nonedible or empty taste snapshot cannot submit");
        PlateJudge.CaptureTasteSnapshot=null;
        Check(!PlateJudge.Evaluate(spicy,goodFood).HasFood,"missing live adapter fails closed rather than fake taste");
        var invalid=OrderWith(Need(TasteAxis.Sweet,80,40));
        Check(!invalid.TryTasteTargets(out _)&&!PlateJudge.Evaluate(invalid,goodFood,hot).HasFood,"invalid ranges fail closed");
        var duplicate=OrderWith(Need(TasteAxis.Sweet,20,60),Need(TasteAxis.Sweet,10,50));
        Check(!duplicate.TryTasteTargets(out _)&&!PlateJudge.Evaluate(duplicate,goodFood,both).HasFood,"duplicate axis fails closed");
        var permitted=OrderWith(Need(TasteAxis.ChiliHeat,65,92));permitted.permittedTasteExtras=new[]{sauce};
        var sauced=new[]{Food(steak),Food(sauce,20)};
        var saucedTaste=new[]{Portion(100,chili:240),Portion(20,chili:40)};
        Check(PlateJudge.Evaluate(permitted,sauced,saucedTaste).Score==100,"explicit optional sauce not penalized");
        Check(PlateJudge.Evaluate(spicy,sauced,saucedTaste).Score==98,"unpermitted extra still penalized");
        legacy.permittedTasteExtras=new[]{sauce};
        Check(PlateJudge.Evaluate(legacy,sauced).Score==98,"legacy extra penalty unchanged despite optional array");
        // A runtime mixture cannot be permitted through an authored asset
        // reference; the opt-in actual component predicate handles only it.
        var composed=OrderWith(Need(TasteAxis.ChiliHeat,65,92));
        composed.permitCompositionalTasteExtras=true;
        PlateJudge.IsCompositionalTasteExtra = f=>f.data==sauce;
        Check(PlateJudge.Evaluate(composed,sauced,saucedTaste).Score==100,"opt-in runtime composition is a permitted extra");
        Check(PlateJudge.Evaluate(spicy,sauced,saucedTaste).Score==98,"ordinary taste order does not exempt runtime composition");
        legacy.permitCompositionalTasteExtras=true;
        Check(PlateJudge.Evaluate(legacy,sauced).Score==98,"legacy score never uses dynamic taste extras");
        PlateJudge.IsCompositionalTasteExtra = null;
        Check(PlateJudge.Evaluate(composed,sauced,saucedTaste).Score==98,"missing native classifier does not exempt unknown food");
        var evenlyHot=OrderWith(Need(TasteAxis.ChiliHeat,65,95,.7f));
        var extremeSplit=new[]{Portion(10,chili:240),Portion(90)};
        Check(PlateJudge.Evaluate(evenlyHot,goodFood,extremeSplit).Taste.Results[0].Miss==TasteMiss.Uneven,"uneven heat detected");
        Check(PlateJudge.Evaluate(evenlyHot,goodFood,extremeSplit).Feedback.Contains("uneven across the plate"),"uneven heat specific feedback");
        Check(fromProvider.Evidence.Select(e=>(e.Ingredient,e.Technique,e.Intent)).SequenceEqual(legacyResult.Evidence.Select(e=>(e.Ingredient,e.Technique,e.Intent))),"taste does not invent or remove factual recipe evidence");
        var session=new ServiceSession(1,enableCampaign:false);
        Check(session.Arrive()&&session.Submit(fromProvider)&&session.LastResult.Taste.Passed,"service stores immutable taste result");
        var demoService=new ServiceSession(3,enableCampaign:false);
        Check(demoService.Arrive()&&demoService.Submit(legacyResult),"demo accepts first actual-score fixture");
        Check(demoService.Advance()&&demoService.OrderIndex==1,"demo next ticket keeps first result");
        Check(demoService.Arrive()&&demoService.Submit(spicyFail)&&demoService.RetryDemoCurrent(),"demo judged retry clears only the current result");
        Check(demoService.Results.Count==1&&demoService.OrderIndex==1&&demoService.Phase==ServicePhase.Arriving,"previous finalized grade survives retry");
        Check(demoService.Arrive()&&demoService.RetryDemoCurrent()&&demoService.Results.Count==1,"demo cooking retry keeps completed grades");
        Check(!new ServiceSession(3,enableCampaign:true).RetryDemoCurrent(),"legacy storyteller cannot use the demo retry");
        for(int i=0;i<100;i++)
        {
            float core=40+i*.5f;
            float crust=.1f+i*.017f;
            var foods=new[]{Food(steak,100,core,crust)};
            var old=PlateJudge.Evaluate(legacy,foods);
            var revised=PlateJudge.Evaluate(spicy,foods,hot);
            Check(revised.Score<=old.Score&&revised.RecipeScore==old.Score,"taste cannot raise recipe score #"+i);
        }
        Console.WriteLine($"Taste order harness: {checks}/{checks} checks passed.");
    }
}
