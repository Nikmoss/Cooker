using System;
static class Program
{
    static int checks;
    static void Check(bool v,string name) { if(!v) throw new Exception("FAIL: "+name); checks++; Console.WriteLine("PASS: "+name); }
    static bool Near(float a,float b,float tolerance=.001f)=>Math.Abs(a-b)<tolerance;
    static void Heat(EggCookingModel e,EggHeatMode m,float temp,float seconds,float immersion=1,bool top=false,bool stir=false,float step=1f/60f)
    { int n=(int)Math.Ceiling(seconds/step); for(int i=0;i<n;i++)e.Advance(m,temp,immersion,top,stir,Math.Min(step,Math.Max(0,seconds-i*step))); }
    static void Main()
    {
        var egg=EggCookingModel.NewShell();
        Check(Near(egg.TotalGrams,60)&&Near(egg.EdibleGrams,54)&&Near(egg.ShellGrams,6),"whole shell mass explicit");
        Check(!egg.CanPeel&&egg.CanCrack,"raw egg cracks but cannot peel as boiled");
        Check(!egg.Peel()&&Near(egg.TotalGrams,60),"failed peel retains shell and edible mass");
        float[] steps={1f/30f,1f/60f,1f/120f};
        float previous=0;
        foreach(float step in steps)
        {
            var soft=EggCookingModel.NewShell();
            Heat(soft,EggHeatMode.Boil,100,32,step:step);
            Console.WriteLine($"BOIL soft {soft.WhiteSet:P0}/{soft.YolkSet:P0}; {soft.YolkTemperature:F1}C");
            Check(soft.CanPeel&&soft.Stage=="Soft-boiled"&&!soft.CanCrack,"boiled white sets while yolk remains soft");
            if(previous>0)Check(Near(soft.YolkSet,previous,.002f),"boiling is stable across frame rates");
            previous=soft.YolkSet;
            Check(soft.Peel()&&Near(soft.EdibleGrams,54)&&Near(soft.TotalGrams+soft.DiscardedShellGrams,60),
                "peeling removes only the 6g shell");
            var a=soft.Half();var b=soft.Half();
            Check(a.Form==EggForm.BoiledHalf&&Near(a.TotalGrams+b.TotalGrams,54)&&
                Near(a.DiscardedShellGrams+b.DiscardedShellGrams,6)&&Near(a.YolkSet,soft.YolkSet),
                "halves conserve edible/waste mass and internal doneness");
            float old=soft.YolkSet;
            Heat(soft,EggHeatMode.Rest,20,20,step:step);
            Check(soft.YolkSet>=old&&soft.WhiteSet>=.91f,"carry-over/rest preserves coagulation");
            var medium=EggCookingModel.NewShell();Heat(medium,EggHeatMode.Boil,100,50,step:step);
            Check(medium.Stage=="Medium-boiled","longer boiling creates distinct medium yolk");
            var hard=EggCookingModel.NewShell();Heat(hard,EggHeatMode.Boil,100,67,step:step);
            Check(hard.Stage=="Hard-boiled"&&hard.YolkSet>.9f,"extended boil reaches firm hard yolk");
            var partial=EggCookingModel.NewShell();Heat(partial,EggHeatMode.Boil,100,32,.48f,step:step);
            Check(!partial.CanPeel,"limited water contact delays coagulation");
            var dry=EggCookingModel.NewShell();Heat(dry,EggHeatMode.DryShell,200,40,step:step);
            Check(dry.Burnt&&!dry.CanPeel,"dry hot shell cannot masquerade as boiled");

            var fry=EggCookingModel.NewShell();
            Check(fry.Crack(EggForm.Fried)&&Near(fry.TotalGrams,54)&&Near(fry.DiscardedShellGrams,6)&&!fry.CanPickup,
                "cracking retains edible mass; raw unbound egg cannot be picked up");
            Heat(fry,EggHeatMode.Fry,155,31,step:step);
            Check(fry.CanPickup&&fry.Stage=="Sunny-side up"&&fry.YolkSet<.43f&&fry.Spread==1f,"sunny white set, yolk runny, spread complete");
            Heat(fry,EggHeatMode.Fry,155,5,top:true,step:step);
            Check(fry.Flipped&&fry.Stage=="Over-easy","brief actual top contact creates over-easy");
            Heat(fry,EggHeatMode.Fry,155,12,top:true,step:step);
            Check(fry.Stage=="Over-medium","longer flipped contact creates over-medium");
            Heat(fry,EggHeatMode.Fry,155,22,top:true,step:step);
            Check(fry.Stage=="Over-hard","extended flipped contact sets yolk");
            Heat(fry,EggHeatMode.Fry,205,60,top:true,step:step);
            Check(fry.Burnt,"unattended high dry heat burns egg");
            var poach=EggCookingModel.NewShell();poach.Crack(EggForm.Poached);
            Heat(poach,EggHeatMode.Poach,95,28,step:step);
            Check(poach.Stage=="Runny poached"&&poach.TopBrown==0&&poach.BottomBrown==0,
                "water poach sets white without a fried crust");
            var omelette=EggCookingModel.NewBeaten(36,18,6);
            Heat(omelette,EggHeatMode.Fry,155,45,step:step);
            Check(omelette.Form==EggForm.Omelette&&omelette.MixedSet>.91f&&omelette.Stage=="Omelette",
                "unstirred homogeneous mixture becomes omelette");
            Heat(omelette,EggHeatMode.Fry,155,5,stir:true,step:step);
            Check(omelette.Form==EggForm.Omelette,"late M cannot magically scramble a set omelette");
            var scramble=EggCookingModel.NewBeaten(72,36,12);
            Heat(scramble,EggHeatMode.Fry,155,35,stir:true,step:step);
            Check(scramble.Form==EggForm.Scrambled&&scramble.MixedSet>.9f&&Near(scramble.EdibleGrams,108),
                "active early stirring creates cooked scrambled eggs with unchanged mass");
        }

        foreach(float step in new[]{1f/30f,1f/60f,1f/120f})
        {
            var baked=EggCookingModel.NewShell();
            float before=baked.BakeSensibleHeatJoules;
            var receipt=baked.AdvanceBake(50,45,true,false,step);
            Check(receipt.TotalJoules>0&&Math.Abs(baked.BakeSensibleHeatJoules-before-receipt.TotalJoules)<.05f,
                "actual oven egg external and internal sensible heat conserved");
            float elapsed=0;
            while(elapsed<180&&!baked.CanPeel){baked.AdvanceBake(180,180,true,false,step);elapsed+=step;}
            Console.WriteLine($"OVEN EGG SHELL {step:F4}: peel {elapsed:F1}s yolk {baked.YolkTemperature:F1}, white set {baked.WhiteSet:F2}, scorch {baked.ShellScorch:F2}");
            Check(baked.CanPeel&&baked.BoilExposure==0&&Near(baked.TotalGrams,60)&&baked.BakeEvaporatedWater==0,
                "actual intact baked egg sets and retains shell/edible mass without pretending to boil");
            Check(baked.Peel()&&Near(baked.EdibleGrams+baked.DiscardedShellGrams,60),"baked shell peel conserves actual egg and waste");
            var half=baked.Half();Check(half!=null&&Near(half.EdibleGrams*2,baked.EdibleGrams)&&half.BakeExposure==baked.BakeExposure,
                "baked half retains history and partitions source grams");
            var cracked=EggCookingModel.NewShell();cracked.Crack(EggForm.Fried);
            float setAt=0;elapsed=0;
            while(elapsed<120&&cracked.WhiteSet<.80f){cracked.AdvanceBake(160,160,true,false,step);elapsed+=step;}
            setAt=elapsed;
            Check(cracked.WhiteSet>=.80f&&!cracked.Burnt&&cracked.BakeExposure>0,"actual cracked tray egg sets before burning");
            while(elapsed<180&&!cracked.Burnt){cracked.AdvanceBake(220,220,true,false,step);elapsed+=step;}
            Console.WriteLine($"OVEN EGG CRACKED {step:F4}: set {setAt:F1}s burn {elapsed:F1}s evap {cracked.BakeEvaporatedWater:F2}");
            Check(cracked.Burnt&&elapsed>setAt+3f,"continued high dry oven heat burns actual egg after edible window");
            Check(Math.Abs(cracked.EdibleGrams+cracked.DiscardedShellGrams+cracked.BakeEvaporatedWater-60)<.02f&&
                cracked.BakeEvaporatedWater>0,"actual baked egg water loss and edible/shell mass conserved");
        }

        var bowl=new EggMixModel();
        var e1=EggCookingModel.NewShell();var e2=EggCookingModel.NewShell();var e3=EggCookingModel.NewShell();
        Check(bowl.Accept(e1)&&Near(bowl.TotalGrams,54)&&Near(bowl.DiscardedShellGrams,6),"bowl accepts one actual egg's edible mass");
        Check(!bowl.Beaten&&bowl.PreviewTransfer()==null,"unbeaten contents cannot be poured");
        bowl.AdvanceMix(3f);
        Check(bowl.Beaten,"one egg beats after time");
        Check(bowl.Accept(e2)&&!bowl.Beaten,"new raw egg dilutes mix progress");
        Check(bowl.Accept(e3)&&Near(bowl.TotalGrams,162)&&Near(bowl.DiscardedShellGrams,18),
            "three egg whites/yolks plus explicit shell waste conserved");
        var extra=EggCookingModel.NewShell();
        Check(!bowl.Accept(extra)&&Near(extra.TotalGrams,60)&&extra.HasShell,
            "full bowl cannot consume or crack an unaccepted egg");
        bowl.AdvanceMix(4f);
        var portion=bowl.PreviewTransfer();
        Check(portion!=null&&Near(portion.WhiteGrams,108)&&Near(portion.YolkGrams,54)&&Near(portion.DiscardedShellGrams,18),
            "beaten pour retains constituent masses");
        Check(Near(bowl.TotalGrams,162),"uncommitted preview cannot consume the bowl");
        bowl.CommitTransfer();
        Check(bowl.TotalGrams==0&&bowl.DiscardedShellGrams==0&&!bowl.Beaten&&Near(portion.TotalGrams+portion.DiscardedShellGrams,180),
            "successful transfer empties source with no mass duplication");
        Console.WriteLine($"Egg gameplay model: {checks}/{checks} checks passed");
    }
}
