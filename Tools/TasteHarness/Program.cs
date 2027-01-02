using System;
using System.Collections.Generic;

static class Program
{
    static int checks, failures;
    static void Check(bool success, string label)
    {
        checks++;
        if (!success) { failures++; Console.Error.WriteLine("FAIL: " + label); }
    }
    static void Close(double a, double b, string name, double tolerance = 1e-4) =>
        Check(Math.Abs(a-b) <= tolerance, name + $" ({a:g6} vs {b:g6})");
    static void Throws(Action action, string label)
    {
        try { action(); Check(false, label); }
        catch (ArgumentException) { Check(true, label); }
    }
    static TasteAssessment Assess(TastePortion portion, params TasteTarget[] targets) =>
        TasteModel.Assess(new[] { portion }, targets);
    static MixBatch Mix(params (MixIngredient kind, float grams)[] ingredients)
    {
        var b = new MixBatch(500);
        foreach (var item in ingredients) b.Add(item.kind,item.grams);
        return b;
    }
    static void Same(TastePortion a, TastePortion b, string label)
    {
        foreach (var axis in TasteModel.Axes) Close(a.Intensity(axis),b.Intensity(axis),label + " " + axis);
    }
    static int Main()
    {
        var sweet = new TasteTarget(TasteAxis.Sweet, 45, 80);
        var sour = new TasteTarget(TasteAxis.Sour, 45, 80);
        var spicy = new TasteTarget(TasteAxis.ChiliHeat, 65, 92);
        var mild = new TasteTarget(TasteAxis.ChiliHeat, 0, 15, 1);
        var salt = new TasteTarget(TasteAxis.Salty, 30, 65);
        var sweetSour = TasteMix.Snapshot(Mix((MixIngredient.Sugar, 10), (MixIngredient.Acid, 16), (MixIngredient.Water, 74)));
        Check(Assess(sweetSour,sweet,sour).Passed,"sweet-and-sour actual sugar and acid");
        var justSweet = TasteMix.Snapshot(Mix((MixIngredient.Sugar,10),(MixIngredient.Water,90)));
        var justSour = TasteMix.Snapshot(Mix((MixIngredient.Acid,16),(MixIngredient.Water,84)));
        Check(!Assess(justSweet,sweet,sour).Passed,"sweet not sufficient");
        Check(!Assess(justSour,sweet,sour).Passed,"sour not sufficient");
        Check(Assess(justSweet,sweet,sour).Results[1].Miss == TasteMiss.TooLow,"missing acid explains failure");
        var water = TasteMix.Snapshot(Mix((MixIngredient.Water,100)));
        foreach (var axis in TasteModel.Axes) Close(water.Intensity(axis),0,"water neutral "+axis);
        Check(!Assess(water,sweet,sour).Passed,"water not sweet&sour");
        Check(Assess(sweetSour.Combine(water),sweet,sour).Score < Assess(sweetSour,sweet,sour).Score,"dilution reduces satisfaction");
        var hotWater = Mix((MixIngredient.Water,100)); hotWater.RecordCookedState(100,0,0);
        Check(!Assess(TasteMix.Snapshot(hotWater),spicy).Passed,"hot temperature is not heat flavor");
        var pepper = TasteMix.Snapshot(Mix((MixIngredient.Pepper,5),(MixIngredient.Water,95)));
        Check(!Assess(pepper,spicy).Passed,"black pepper is not chili");
        // A physically transferred chili ingredient is independent of
        // salt, black pepper, and cooking heat. Check the append-only IDs
        // referenced by the authored SeasoningData assets.
        Check((int)MixIngredient.Flour==0&&(int)MixIngredient.Salt==11&&(int)MixIngredient.Pepper==12&&
            (int)MixIngredient.Chili==13,"existing ingredient IDs stable; chili appended");
        var chiliBatch=Mix((MixIngredient.Chili,.75f),(MixIngredient.Water,99.25f));
        var realChili=TasteMix.Snapshot(chiliBatch);
        Check(Assess(realChili,spicy).Passed,"actual MixBatch chili succeeds on spicy order");
        Close(realChili.Load.ChiliHeat,.75*320,"actual chili coefficient");
        Close(realChili.Load.Salty,0,"actual chili not salt");
        Close(realChili.Load.Bitter,0,"actual chili not black pepper");
        Close(chiliBatch.TransferTo(new MixBatch(.0001f),.1f),0,"tiny rejected transfer does not consume chili");
        Close(chiliBatch[MixIngredient.Chili],.75,"source chili unchanged on rejection");
        var recipient=new MixBatch(25);
        Close(chiliBatch.TransferTo(recipient,60),25,"chili mixture destination capacity");
        Close(recipient[MixIngredient.Chili]+chiliBatch[MixIngredient.Chili],.75,"chili conserved through measured partial transfer");
        Same(realChili,TasteMix.Snapshot(chiliBatch).Combine(TasteMix.Snapshot(recipient)),"chili flavor conserved through transfer");
        var beforeHeat=TasteMix.Snapshot(recipient);
        for(int i=0;i<130;i++)recipient.AdvanceCooking(1,180,0,true);
        var afterHeat=TasteMix.Snapshot(recipient);
        Close(beforeHeat.Load.ChiliHeat,afterHeat.Load.ChiliHeat,"heating does not lose or create chili load");
        Check(afterHeat.Grams<beforeHeat.Grams&&afterHeat.Intensity(TasteAxis.ChiliHeat)>beforeHeat.Intensity(TasteAxis.ChiliHeat),
            "evaporating water concentrates real chili");
        var chili = new TastePortion(.75,TasteMix.ChiliPerGram.Scale(.75));
        var hot = new TastePortion(99.25, default).Combine(chili);
        Check(Assess(hot,spicy).Passed,"very hot actual chili");
        Check(!Assess(hot,mild).Passed,"very hot fails mild customer");
        Check(TasteModel.Describe(Assess(hot,mild).Results[0])=="too spicy","specific spicy feedback");
        Check(TasteModel.Describe(Assess(water,spicy).Results[0])=="not spicy enough","specific mild feedback");
        Check(!Assess(hot.Combine(water),spicy).Passed,"diluted hot dish now too mild");
        var over = new TastePortion(96,default).Combine(new TastePortion(4,TasteMix.ChiliPerGram.Scale(4)));
        Check(!Assess(over,spicy).Passed,"overspicing above customer target");
        Check(Assess(hot).HasFood && !Assess(hot).Applicable && Assess(hot).Score==100,"no taste brief bypass");
        Check(!TasteModel.Assess(Array.Empty<TastePortion>(),Array.Empty<TasteTarget>()).Passed,"no food cannot pass");
        Check(Assess(default(TastePortion),mild).Results[0].Miss==TasteMiss.NoFood,"empty cannot satisfy mild");
        var saltOne = TasteMix.Snapshot(Mix((MixIngredient.Salt,1),(MixIngredient.Water,99)));
        var saltFour = TasteMix.Snapshot(Mix((MixIngredient.Salt,4),(MixIngredient.Water,96)));
        Close(saltOne.Intensity(TasteAxis.Salty),50,"one gram salt reference");
        Check(Assess(saltOne,salt).Passed,"good salt");
        Check(Assess(saltFour,salt).Results[0].Miss==TasteMiss.TooHigh,"oversalted");
        Check(Assess(saltFour,sweet).Results.Count==1,"unspecified salt axis not scored");
        var butter = TasteMix.Snapshot(Mix((MixIngredient.Butter,18),(MixIngredient.Water,82)));
        Check(butter.Intensity(TasteAxis.Richness)>50,"butter richness");
        var egg = Mix((MixIngredient.Yolk,50),(MixIngredient.White,50));
        var raw = TasteMix.Snapshot(egg);
        egg.RecordCookedState(70,1,.8f);
        var browned = TasteMix.Snapshot(egg);
        Check(browned.Intensity(TasteAxis.Umami)>raw.Intensity(TasteAxis.Umami),"browning savory");
        egg.RecordCookedState(140,1,1.6f);
        var burnt=TasteMix.Snapshot(egg);
        Check(burnt.Intensity(TasteAxis.Bitter)>70,"burnt bitterness");
        Close(burnt.Intensity(TasteAxis.ChiliHeat),0,"burn not spicy");
        var pooled = TasteModel.Assess(new[]{hot.Fraction(.3),hot.Fraction(.7)},new[]{spicy});
        Same(hot,pooled.Plate,"cutting homogeneous portion");
        Close(pooled.Score,Assess(hot,spicy).Score,"cutting score");
        var hotspot = new TastePortion(10,TasteMix.ChiliPerGram.Scale(.8));
        var bland = new TastePortion(90,default);
        var uneven = TasteModel.Assess(new[]{hotspot,bland},new[]{new TasteTarget(TasteAxis.ChiliHeat,65,95,.7)});
        Check(uneven.Results[0].Miss==TasteMiss.Uneven,"plate average cannot hide concentrated hot spot");
        Close(uneven.Results[0].InRangeMassFraction,0,"overhot and bland pieces both outside");
        Check(uneven.Results[0].HighestPortion>95&&uneven.Results[0].LowestPortion==0,"hotspot range");
        var samePlate = TasteModel.Assess(new[]{hotspot.Combine(bland)},new[]{new TasteTarget(TasteAxis.ChiliHeat,65,95,.7)});
        Check(samePlate.Passed,"actually mixed same load satisfies");
        Same(uneven.Plate,samePlate.Plate,"mix changes distribution not flavor");
        var batch=Mix((MixIngredient.Sugar,10),(MixIngredient.Acid,11),(MixIngredient.Salt,.5f),(MixIngredient.Water,78.5f));
        var initial=TasteMix.Snapshot(batch);
        var receiver=new MixBatch(22);
        Close(batch.TransferTo(receiver,80),22,"actual capped transfer");
        var transferred=TasteMix.Snapshot(receiver);
        Same(initial,transferred,"actual transfer preserves concentration");
        Same(initial,TasteMix.Snapshot(batch).Combine(transferred),"all remaining plus transferred");
        Close(initial.Grams,batch.Mass+receiver.Mass,"mass preserved");
        foreach(var axis in TasteModel.Axes) Close(initial.Load[axis],TasteMix.Snapshot(batch).Load[axis]+transferred.Load[axis],"flavor load conserved "+axis);
        var reduction=Mix((MixIngredient.Sugar,10),(MixIngredient.Acid,10),(MixIngredient.Water,80));
        var before=TasteMix.Snapshot(reduction);
        for(int i=0;i<120;i++) reduction.AdvanceCooking(1,180,0,true);
        var after=TasteMix.Snapshot(reduction);
        Check(reduction.EvaporatedWater>0&&after.Grams<before.Grams,"real evaporation occurred");
        Close(before.Load.Sweet,after.Load.Sweet,"sugar load retained");
        Close(before.Load.Sour,after.Load.Sour,"acid load retained");
        Check(after.Intensity(TasteAxis.Sweet)>before.Intensity(TasteAxis.Sweet),"evaporation concentrates sweetness");
        Check(after.Intensity(TasteAxis.Sour)>before.Intensity(TasteAxis.Sour),"evaporation concentrates sourness");
        var authored=TasteMix.Snapshot(Mix((MixIngredient.Sugar,8),(MixIngredient.Water,92)),ingredient=>ingredient==MixIngredient.Sugar?new TasteLoad(sweet:25):default);
        Check(authored.Intensity(TasteAxis.Sweet)>60,"authorable mix coefficient");
        Throws(()=>new TasteLoad(sweet:double.NaN),"NaN rejected");
        Throws(()=>new TastePortion(-1,default),"negative mass rejected");
        Throws(()=>new TastePortion(0,new TasteLoad(sour:1)),"massless load rejected");
        Throws(()=>new TasteTarget(TasteAxis.Sweet,80,40),"inverted ranges rejected");
        Throws(()=>new TasteTarget(TasteAxis.Sweet,0,100,1.1),"bad coverage rejected");
        Throws(()=>Assess(water,sweet,sweet),"duplicate target rejected");
        Throws(()=>hot.Fraction(1.1),"invalid portion fraction rejected");
        for(int i=1;i<=200;i++)
        {
            double ratio=i/201.0;
            var combined=hot.Fraction(ratio).Combine(hot.Fraction(1-ratio));
            Same(hot,combined,"split/recombine invariant "+i);
        }
        Console.WriteLine($"Taste harness: {checks-failures}/{checks} checks passed.");
        return failures==0?0:1;
    }
}
