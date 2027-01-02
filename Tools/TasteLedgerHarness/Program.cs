using System;

static class Program
{
    static int checks;
    static void Check(bool success,string label)
    {
        if(!success)throw new Exception(label);
        checks++;
    }
    static bool Near(double a,double b,double tolerance=1e-5)=>Math.Abs(a-b)<tolerance;

    static void Main()
    {
        var ledger=new TasteSeasoningLedger();
        for(int side=0;side<6;side++)
        {
            ledger.Add(MixIngredient.Salt,.1f*(side+1),side);
            ledger.Add(MixIngredient.Pepper,.04f*(side+1),side);
            ledger.Add(MixIngredient.Chili,.08f*(side+1),side);
        }
        Check(Near(ledger.TotalMass,.22*21),"all measured retained dose grams");
        Check(ledger.TasteAt(0).Load.ChiliHeat>0&&ledger.TasteAt(0).Load.Salty>0,"separate axes");
        var pepper=new TasteSeasoningLedger();pepper.Add(MixIngredient.Pepper,.4f,0);
        Check(pepper.TasteAt(0).Load.ChiliHeat==0,"pepper is not chili");
        ledger.Add(MixIngredient.Water,5,0);ledger.Add(MixIngredient.Chili,-1,0);ledger.Add(MixIngredient.Salt,float.NaN,0);
        Check(Near(ledger.TotalMass,.22*21),"invalid seasoning attempts do not create mass");
        int[] negative={2,1,5},positive={3,0,4};
        foreach(int axis in new[]{0,1,2})for(int tick=1;tick<99;tick++)
        {
            float cut=-.5f+.01f*tick;
            var a=ledger.Slice(axis,-.5f,cut,positive[axis]);
            var b=ledger.Slice(axis,cut,.5f,negative[axis]);
            Check(Near(a.TotalMass+b.TotalMass,ledger.TotalMass),"sum of arbitrary cuts conserves mass");
            foreach(var ingredient in new[]{MixIngredient.Salt,MixIngredient.Pepper,MixIngredient.Chili})
            for(int side=0;side<6;side++)
                Check(Near(a.Grams(ingredient,side)+b.Grams(ingredient,side),ledger.Grams(ingredient,side)),"per-face per-ingredient cut conservation");
            Check(a.TasteAt(positive[axis]).Grams==0&&b.TasteAt(negative[axis]).Grams==0,"new faces remain unseasoned");
        }
        var half=ledger.Fraction(.5f);
        Check(Near(2*half.TotalMass,ledger.TotalMass),"egg half mass conservation");
        var batch=new MixBatch(100);
        batch.Add(MixIngredient.Water,50);
        ledger.AppendTo(batch,25);
        Check(Near(batch.Mass,50+ledger.TotalMass),"dose ledger enters actual mixture mass");
        var before=TasteMix.Snapshot(batch);var part=batch.Take(batch.Mass*.42f);var after=TasteMix.Snapshot(part).Combine(TasteMix.Snapshot(batch));
        foreach(var axis in TasteModel.Axes)Check(Near(before.Load[axis],after.Load[axis],.001),"transfer conserves flavor");
        // A cooked cut must preserve all previously generated bitter/savory
        // load, even if its newly exposed face changes the area denominator.
        var cooking=new TasteCookingLedger();
        var brown=new[]{.78f,1.35f,.2f,.15f,1.1f,.5f};
        var size=new UnityEngine.Vector3(.25f,.038f,.15f);float mass=335,savory=.95f;
        TasteLoad total(TasteCookingLedger state,float[] b,UnityEngine.Vector3 dim,float g)
        {
            TasteLoad v=default;
            for(int i=0;i<6;i++)v+=state.At(i,g*TasteCookingLedger.MassShare(dim,i),b[i],savory);
            return v;
        }
        var original=total(cooking,brown,size,mass);
        foreach(int axis in new[]{0,1,2})for(int tick=5;tick<95;tick+=5)
        {
            float cut=-.5f+.01f*tick,ratio=cut+.5f;
            var a=cooking.Slice(brown,size,mass,savory,axis,-.5f,cut,positive[axis]);
            var b=cooking.Slice(brown,size,mass,savory,axis,cut,.5f,negative[axis]);
            var ab=(float[])brown.Clone();ab[positive[axis]]=0;
            var bb=(float[])brown.Clone();bb[negative[axis]]=0;
            var ad=size;ad[axis]*=ratio;var bd=size;bd[axis]*=1-ratio;
            var priorSlice=total(a,ab,ad,mass*ratio);
            var pair=priorSlice+total(b,bb,bd,mass*(1-ratio));
            Check(Near(pair.Bitter,original.Bitter,.001)&&Near(pair.Umami,original.Umami,.001),"cut preserves actual cooked-history loads");
            Check(a.At(positive[axis],1,0,savory).Bitter==0&&a.At(positive[axis],1,0,savory).Umami==0,"fresh cut has zero prior cooking load");
            ab[positive[axis]]=.8f;var researed=total(a,ab,ad,mass*ratio);
            Check(researed.Umami>priorSlice.Umami && Near(researed.Bitter,priorSlice.Bitter,.001),"new sear adds only its own load");
        }
        Console.WriteLine($"Taste seasoning ledger: {checks}/{checks} checks passed");
    }
}
