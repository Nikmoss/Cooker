using System;
using UnityEngine;

static class Program
{
    static int checks;
    static bool Near(float a,float b,float tolerance=.001f)=>Math.Abs(a-b)<tolerance;
    static void Check(bool condition,string label)
    {
        if(!condition)throw new Exception("FAIL: "+label);
        checks++;Console.WriteLine("PASS: "+label);
    }

    static BreadingPortion Sum(BreadingPortion a,BreadingPortion b) =>
        new BreadingPortion(a.Flour+b.Flour,a.White+b.White,a.Yolk+b.Yolk,a.Crumbs+b.Crumbs,
            a.BatterFlour+b.BatterFlour,a.Water+b.Water);

    static bool Same(BreadingPortion a,BreadingPortion b) =>
        Near(a.Flour,b.Flour)&&Near(a.White,b.White)&&Near(a.Yolk,b.Yolk)&&Near(a.Crumbs,b.Crumbs)&&
        Near(a.BatterFlour,b.BatterFlour)&&Near(a.Water,b.Water);

    static float Dip(BreadingModel model,BreadingInventory tray,Vector3 size,float rate,float dt)
    {
        float taken=0;
        for(int i=0;i<5000;i++)
        {
            var offered=tray.Preview(rate*dt);
            var amount=model.Accept(tray.Stage,offered,size);
            if(amount.Grams<.000001f)break;
            if(!tray.Commit(amount))throw new Exception("Tray overdraw");
            taken+=amount.Grams;
        }
        return taken;
    }

    static EggMixModel BeatenBowl(int eggs)
    {
        var bowl=new EggMixModel();
        for(int i=0;i<eggs;i++)if(!bowl.Accept(EggCookingModel.NewShell()))throw new Exception("Egg did not fit");
        bowl.AdvanceMix(5f);
        return bowl;
    }

    static void Main()
    {
        var bowl=new EggMixModel();
        Check(bowl.Accept(EggCookingModel.NewShell()),"actual whole egg cracked into bowl");
        Check(bowl.TakeForCoating(12)==null&&Near(bowl.TotalGrams,54),"unbeaten contents are not consumed");
        bowl.AdvanceMix(3f);
        var aliquot=bowl.TakeForCoating(20);
        Check(aliquot!=null&&Near(aliquot.WhiteGrams,20f*2/3)&&Near(aliquot.YolkGrams,20f/3)&&
            Near(bowl.WhiteGrams+aliquot.WhiteGrams,36)&&Near(bowl.YolkGrams+aliquot.YolkGrams,18),
            "partial wash withdrawal conserves each edible constituent");
        Check(aliquot.DiscardedShellGrams==0&&Near(bowl.DiscardedShellGrams,6)&&bowl.Beaten,
            "shell waste remains attributed once in the bowl; remaining eggs stay beaten");
        var tail=bowl.TakeForCoating(100);
        Check(Near(tail.EdibleGrams,34)&&bowl.TotalGrams==0&&!bowl.Beaten&&Near(bowl.DiscardedShellGrams,6),
            "full remaining withdrawal empties edible batch but retains waste ledger");
        Check(bowl.TakeForCoating(1)==null,"empty bowl cannot generate wash");
        Check(bowl.Accept(EggCookingModel.NewShell())&&Near(bowl.DiscardedShellGrams,12),"refilling retains prior shell ledger");
        bowl.AdvanceMix(3f);
        var next=bowl.PreviewTransfer();
        Check(Near(next.DiscardedShellGrams,12)&&Near(next.EdibleGrams,54),"later ordinary egg transfer retains waste exactly once");

        var emptyWash=new BreadingInventory(BreadingStage.Wash,999);
        Check(emptyWash.Grams==0&&emptyWash.Preview(10).Grams==0,"even requested initial wash stock creates no fake edible egg");
        Check(!emptyWash.AddWash(EggCookingModel.NewShell())&&emptyWash.Grams==0,"intact shell cannot fill wash");
        Check(!emptyWash.AddWash(EggCookingModel.NewBeaten(36,18,6))&&emptyWash.Grams==0,
            "discarded shell attribution cannot be double-counted in wash");

        // Shared source integration: the general flour jar can refill a
        // previously used breading tray, with no generated extra gram.
        var refill=new BreadingInventory(BreadingStage.Flour,150);
        Check(refill.AddFlour(10)==0,"full flour tray rejects refill");
        Check(refill.Commit(refill.Preview(17))&&Near(refill.Grams,133),"used flour leaves room for shared supply");
        Check(Near(refill.AddFlour(50),17)&&Near(refill.Grams,150),"same flour source refills only accepted capacity");
        Check(emptyWash.AddFlour(10)==0,"dry flour cannot masquerade as egg wash");

        var general=new MixBatch();
        general.Add(MixIngredient.White,36);general.Add(MixIngredient.Yolk,18);general.AccountShell(6);
        for(int i=0;i<600;i++)general.Advance(1f/60,1f);
        Check(general.Result==MixResult.BeatenEgg,"shared mixing station produces real beaten whole egg");
        var generalPart=general.Take(20);
        general.AccountShell(generalPart.ShellWaste);
        var sharedWash=new BreadingInventory(BreadingStage.Wash,0);
        Check(sharedWash.AddWash(EggCookingModel.NewBeaten(generalPart[MixIngredient.White],generalPart[MixIngredient.Yolk],0,generalPart.Temperature)) &&
            Near(sharedWash.Grams+general.Mass,54)&&Near(general.ShellWaste,6)&&
            Near(sharedWash.Contents.White+general[MixIngredient.White],36)&&
            Near(sharedWash.Contents.Yolk+general[MixIngredient.Yolk],18),
            "generic bowl transfers exact egg wash while shell ledger stays in source");

        var chicken=new Vector3(.23f,.065f,.14f);
        var bare=new BreadingModel();
        var crumbTray=new BreadingInventory(BreadingStage.Crumbs,180);
        Check(bare.Accept(BreadingStage.Crumbs,crumbTray.Preview(40),chicken).Grams==0&&Near(crumbTray.Grams,180),
            "dry crumbs do not adhere without egg wash");
        var washTray=new BreadingInventory(BreadingStage.Wash,0);
        var direct=BeatenBowl(1);
        Check(washTray.AddWash(direct.TakeForCoating(54))&&direct.TotalGrams==0&&Near(washTray.Grams,54),
            "wash tray contents are actual edible eggs only");
        Dip(bare,washTray,chicken,30,1f/60f);
        Check(Near(bare.Coverage(BreadingStage.Wash,chicken),.35f,.0002f),
            "skipping flour caps actual wash adhesion at 35 percent");
        var flourTray=new BreadingInventory(BreadingStage.Flour,150);
        Check(bare.Accept(BreadingStage.Flour,flourTray.Preview(30),chicken).Grams==0,
            "a wetted face cannot retroactively repair the skipped flour stage");
        Dip(bare,crumbTray,chicken,40,1f/60f);
        Check(Near(bare.Coverage(BreadingStage.Crumbs,chicken),.35f,.0002f),
            "crumbs only attach to the actual washed fraction");

        var sizes=new[]{new Vector3(.23f,.065f,.14f),new Vector3(.22f,.05f,.14f),
            new Vector3(.25f,.075f,.075f),new Vector3(.135f,.125f,.135f),
            new Vector3(.12f,.12f,.12f),new Vector3(.25f,.08f,.15f)};
        var names=new[]{"Chicken","Salmon","Carrot","Onion","Potato","Steak"};
        foreach(float dt in new[]{1f/30f,1f/60f,1f/120f})
        for(int item=0;item<sizes.Length;item++)
        {
            Vector3 shape=sizes[item];
            var f=new BreadingInventory(BreadingStage.Flour,150);
            var w=new BreadingInventory(BreadingStage.Wash,0);
            var c=new BreadingInventory(BreadingStage.Crumbs,180);
            var source=BeatenBowl(2);
            Check(w.AddWash(source.TakeForCoating(108)),names[item]+" actual 108g wash source");
            var model=new BreadingModel();
            var before=Sum(Sum(f.Contents,w.Contents),c.Contents);
            Dip(model,f,shape,20,dt);
            Dip(model,w,shape,30,dt);
            Dip(model,c,shape,40,dt);
            var after=Sum(Sum(f.Contents,w.Contents),c.Contents);
            Check(Same(before,Sum(after,model.Total)),names[item]+" all constituent masses conserved");
            Check(model.Coverage(BreadingStage.Flour,shape)>.999f&&
                  model.Coverage(BreadingStage.Wash,shape)>.999f&&model.Coverage(BreadingStage.Crumbs,shape)>.999f,
                names[item]+" correct sequence creates full coat on all faces");
            Console.WriteLine($"{names[item]} {(1/dt):0}fps: coating {model.Total.Grams:F3}g ({model.Total.Flour:F2} flour / {model.Total.Wash:F2} wash / {model.Total.Crumbs:F2} crumbs)");
            // Two unequal pieces from each local slicing axis.
            for(int axis=0;axis<3;axis++)
            {
                int plus=axis==0?3:axis==1?0:4;
                int minus=axis==0?2:axis==1?1:5;
                const float plane=.17f;
                var a=model.Slice(axis,-.5f,plane,plus);
                var b=model.Slice(axis,plane,.5f,minus);
                Check(Same(model.Total,Sum(a.Total,b.Total))&&a.Face(plus).Grams==0f&&b.Face(minus).Grams==0f,
                    names[item]+" cut axis "+axis+" preserves every layer and leaves clean new faces");
                Vector3 part=shape;part[axis]*=.67f;
                for(int face=0;face<6;face++)
                    if(face!=plus)
                    {
                        if(!Near(a.Coverage(BreadingStage.Crumbs,part,face),1f,.0002f))
                            throw new Exception("Existing face coverage changed unexpectedly");
                    }
            }
        }

        var tiny=new BreadingInventory(BreadingStage.Flour,1.25f);
        var partial=new BreadingModel();
        Dip(partial,tiny,chicken,20,1f/60f);
        Check(Near(partial.Total.Flour,1.25f)&&tiny.Grams<.0001f,"depleted flour gives partial coverage and never overdraws");
        var emptyCrumb=new BreadingInventory(BreadingStage.Crumbs,0);
        Check(emptyCrumb.Preview(100).Grams==0,"empty crumbs cannot mint coating");
        var full=new BreadingInventory(BreadingStage.Wash,0);
        Check(full.AddWash(BeatenBowl(3).TakeForCoating(162))&&Near(full.Grams,162)&&full.FreeCapacity==0,
            "finite wash tray capacity");
        Check(!full.AddWash(BeatenBowl(1).TakeForCoating(5))&&Near(full.Grams,162),"full wash rejects surplus");
        // A live dip is only one orientation's actual contacted face.
        var physical=new BreadingModel();
        var dry=new BreadingInventory(BreadingStage.Flour,150);
        var wet=new BreadingInventory(BreadingStage.Wash,0);
        Check(wet.AddWash(BeatenBowl(3).TakeForCoating(162)),"actual wash for double dredging");
        BreadingPortion beforeDouble=Sum(dry.Contents,wet.Contents);
        void Contact(BreadingStage stage,BreadingInventory inventory,int side)
        {
            var offer=inventory.Preview(physical.AvailableCapacity(stage,chicken,side));
            var accepted=physical.Accept(stage,offer,chicken,side);
            Check(inventory.Commit(accepted),"finite facing contact commits");
        }
        Contact(BreadingStage.Flour,dry,1);
        Check(physical.LayerCoverage(BreadingStage.Flour,chicken,1,1)>.999f&&
            physical.Face(0).Grams==0&&physical.Face(2).Grams==0,"single face only, uncontacted surfaces remain clean");
        float afterFirst=dry.Grams;
        Contact(BreadingStage.Flour,dry,1);
        Check(Near(afterFirst,dry.Grams),"already full dry face cannot stack another dry layer");
        Contact(BreadingStage.Flour,dry,0);
        Check(physical.LayerCoverage(BreadingStage.Flour,chicken,0,1)>.999f,"flipped face independently receives coating");
        foreach(int side in new[]{0,1})
        {
            Contact(BreadingStage.Wash,wet,side);
            Contact(BreadingStage.Flour,dry,side);
            Check(physical.LayerCoverage(BreadingStage.Flour,chicken,side,2)>.999f&&physical.VisualWash(chicken,side)==0,
                "second flour layer visible over first wash");
            Contact(BreadingStage.Wash,wet,side);
            Check(physical.LayerCoverage(BreadingStage.Wash,chicken,side,2)>.999f&&physical.VisualWash(chicken,side)>.999f,
                "second wash independently completed");
            float flourLeft=dry.Grams;
            Contact(BreadingStage.Flour,dry,side);
            Check(Near(flourLeft,dry.Grams),"bounded double coat rejects unintended third flour layer");
        }
        Check(Same(beforeDouble,Sum(Sum(dry.Contents,wet.Contents),physical.Total)),"double-layer constituent mass conservation");
        var firstPart=physical.Slice(0,-.5f,0,3);
        var secondPart=physical.Slice(0,0,.5f,2);
        Check(Same(physical.Total,Sum(firstPart.Total,secondPart.Total)),"double coat preserved on cutting");

        var batter=new MixBatch();
        batter.Add(MixIngredient.Flour,100);batter.Add(MixIngredient.Water,120);
        Check(batter.Candidate==MixResult.Batter&&batter.Result==MixResult.Unmixed,"high hydration identifies distinct unmixed batter");
        for(int i=0;i<480;i++)batter.Advance(1f/60,1f);
        Check(batter.Result==MixResult.Batter&&batter.Finished,"real whisking produces finished batter");
        var fish=new BreadingModel();
        float bMass=Math.Min(batter.Mass,fish.AvailableCapacity(BreadingStage.Batter,chicken,1));
        var bOffered=new BreadingPortion(0,0,0,0,bMass*batter[MixIngredient.Flour]/batter.Mass,bMass*batter[MixIngredient.Water]/batter.Mass);
        var bAccept=fish.Accept(BreadingStage.Batter,bOffered,chicken,1);
        var bTaken=batter.Take(bAccept.Grams);
        Check(Near(bTaken[MixIngredient.Flour],bAccept.BatterFlour)&&Near(bTaken[MixIngredient.Water],bAccept.Water)&&
            Near(batter.Mass+fish.Total.Grams,220),"batter contact conserves exact flour and water mass");
        Check(fish.Coverage(BreadingStage.Batter,chicken,1)>.999f&&fish.Face(0).Grams==0&&
            fish.Total.Wash==0&&fish.Total.Flour==0,"batter is physically per-face and not mislabeled as egg or dry flour");
        Check(fish.Accept(BreadingStage.Batter,bOffered,chicken,1).Grams==0,"already coated face rejects repeated batter");
        Check(fish.AvailableCapacity(BreadingStage.Crumbs,chicken,1)>.001f,"real batter binds crumbs");
        var batterA=fish.Slice(0,-.5f,0,3);var batterB=fish.Slice(0,0,.5f,2);
        Check(Same(fish.Total,Sum(batterA.Total,batterB.Total)),"batter components conserved through cut");
        var dough=new MixBatch();dough.Add(MixIngredient.Flour,100);dough.Add(MixIngredient.Water,60);
        Check(dough.Candidate==MixResult.Dough,"lower-hydration dough stays distinct");
        batter.Add(MixIngredient.White,1);
        Check(batter.Candidate!=MixResult.Batter,"egg cannot masquerade as plain flour-water batter");

        Console.WriteLine($"Breading model: {checks}/{checks} checks passed");
    }
}
