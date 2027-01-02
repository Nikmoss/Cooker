using System.Collections.Generic;
using UnityEngine;

// Read-only bridge from actual physically served edible items to the pure
// TasteModel. No recipe labels, previews, unserved pans or fake temperatures.
public static class TastePlateSnapshot
{
    static TasteCalibrationData calibration;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Register()
    {
        PlateJudge.CaptureTasteSnapshot=Capture;
        PlateJudge.IsCompositionalTasteExtra=food=>
        {
            if(!food||!food.edible)return false;
            var mixture=food.GetComponent<MixPortionAppearance>();
            return mixture&&mixture.Batch!=null&&mixture.Batch.Mass>.001f;
        };
    }

    public static TasteLoad PerGram(MixIngredient ingredient)
    {
        if(!calibration)calibration=Resources.Load<TasteCalibrationData>("CookerArt/TasteCalibration");
        return calibration?calibration.PerGram(ingredient):TasteMix.PerGram(ingredient);
    }

    public static IReadOnlyList<TastePortion> Capture(IReadOnlyList<FoodState> plated)
    {
        var result=new List<TastePortion>();
        if(plated==null)return result;
        var seen=new HashSet<FoodState>();
        foreach(var food in plated)
        {
            if(!food||!food.edible||!food.data||food.amount<=.000001f||!seen.Add(food))continue;
            Append(food,result);
        }
        return result;
    }

    static TastePortion BasePortion(FoodState food,out bool hasCookHistory)
    {
        var mixture=food.GetComponent<MixPortionAppearance>();
        if(mixture&&mixture.Batch!=null)
        {
            hasCookHistory=true; // the owned batch already records cooked history
            return TasteMix.Snapshot(mixture.Batch,PerGram);
        }
        hasCookHistory=false;
        var egg=food.GetComponent<EggState>();
        if(egg&&egg.Model!=null)
        {
            var w=egg.Model.WhiteGrams;var y=egg.Model.YolkGrams;
            return new TastePortion(w+y,PerGram(MixIngredient.White).Scale(w+egg.Model.BakeWhiteWaterLoss)+
                PerGram(MixIngredient.Yolk).Scale(y+egg.Model.BakeYolkWaterLoss));
        }
        float mass=Mathf.Max(0,food.amount);
        if(food.HasRenderableFat)
        {
            // Steak's lean coefficient excludes the separate actual lipid
            // budget, so rendered fat leaving the steak reduces richness.
            float fat=Mathf.Min(mass,food.RemainingFatGrams);
            var load=food.data.taste.Load.Scale(food.UsesConservedFlavorBasis?food.FlavorBasisGrams:mass-fat)+PerGram(MixIngredient.RenderedFat).Scale(fat);
            return new TastePortion(mass,load);
        }
        return new TastePortion(mass,food.data.taste.Load.Scale(food.UsesConservedFlavorBasis?food.FlavorBasisGrams:mass));
    }

    static TastePortion BreadingTaste(BreadingPortion coat)
    {
        TasteLoad load=PerGram(MixIngredient.Flour).Scale(coat.Flour+coat.BatterFlour)
            +PerGram(MixIngredient.White).Scale(coat.White)
            +PerGram(MixIngredient.Yolk).Scale(coat.Yolk)
            +PerGram(MixIngredient.Crumbs).Scale(coat.Crumbs);
        return new TastePortion(coat.Grams,load);
    }

    static void Append(FoodState food,List<TastePortion> result)
    {
        var basePortion=BasePortion(food,out bool alreadyCooked);
        var breading=food.GetComponent<BreadingCoating>();
        var generic=food.GetComponent<SurfaceMixtureCoating>();
        var infusion=food.GetComponent<FoodInfusion>();
        var size=food.transform.lossyScale;
        // Six representative bites split the base food by face area; each
        // physical dose/coating belongs to its actual face only. This yields
        // meaningful unevenness without replicating the base food six times.
        for(int side=0;side<6;side++)
        {
            float share=TasteCookingLedger.MassShare(size,side);
            var bite=basePortion.Fraction(share);
            if(!alreadyCooked && bite.Grams>0)
            {
                var heat=food.TasteCooking.At(side,food.UsesConservedFlavorBasis?food.CookingFlavorBasisGrams*share:bite.Grams,food.browning[side],food.data.tasteSavoryPotential);
                bite=new TastePortion(bite.Grams,bite.Load+heat);
            }
            if(breading)bite=bite.Combine(BreadingTaste(breading.Model.Face(side)));
            if(generic&&generic.Face(side)!=null)bite=bite.Combine(TasteMix.Snapshot(generic.Face(side),PerGram));
            bite=bite.Combine(food.TasteSeasoning.TasteAt(side,PerGram));
            if(infusion&&bite.Grams>0)bite=new TastePortion(bite.Grams,bite.Load+infusion.Face(side).Total);
            if(bite.Grams>0)result.Add(bite);
        }
    }

    // A real held composite or meltable butter piece can be returned into
    // the existing bowl transfer path with all measured retained seasoning.
    // Preview only: caller validates capacity, consumes held item, transfers.
    public static MixBatch ReturnPayload(FoodState food)
    {
        if(!food||!food.data)return null;
        var mixture=food.GetComponent<MixPortionAppearance>();
        bool butter=food.data.canMelt&&food.data.meltedLiquid&&food.data.meltedLiquid.liquidName=="Butter";
        if((!mixture||mixture.Batch==null)&&!butter)return null;
        var breading=food.GetComponent<BreadingCoating>();
        var generic=food.GetComponent<SurfaceMixtureCoating>();
        float total=(mixture&&mixture.Batch!=null?mixture.Batch.Mass:food.amount)+food.TasteSeasoning.TotalMass
            +(breading?breading.Contents.Grams:0)+(generic?generic.TotalMass:0);
        if(total<=.001f)return null;
        var batch=new MixBatch(total+.001f);
        if(mixture&&mixture.Batch!=null)batch.Receive(mixture.Batch,mixture.Batch.Mass);
        else batch.Add(MixIngredient.Butter,food.amount,food.temperature);
        if(breading)
        {
            var c=breading.Contents;
            batch.Add(MixIngredient.Flour,c.Flour+c.BatterFlour,food.temperature);
            batch.Add(MixIngredient.White,c.White,food.temperature);
            batch.Add(MixIngredient.Yolk,c.Yolk,food.temperature);
            batch.Add(MixIngredient.Crumbs,c.Crumbs,food.temperature);
            batch.Add(MixIngredient.Water,c.Water,food.temperature);
        }
        if(generic)for(int side=0;side<6;side++)
        {
            var c=generic.Face(side);if(c!=null)batch.Receive(c,c.Mass);
        }
        food.TasteSeasoning.AppendTo(batch,food.temperature);
        var infusion=food.GetComponent<FoodInfusion>();if(infusion)infusion.AppendTo(batch.ExtraFlavor);
        return batch;
    }
}
