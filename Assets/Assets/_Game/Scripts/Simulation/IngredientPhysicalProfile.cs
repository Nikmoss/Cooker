using System;
using UnityEngine;

// Optional, versioned data for a generic cuttable solid. A disabled/missing
// profile never changes an existing ingredient's validated legacy numerics.
[Serializable]
public sealed class IngredientPhysicalProfile
{
    public bool enabled;
    public int version=1;
    public string stableId="";
    [Min(0)] public float referenceMassGrams=100f;
    public Vector3 referenceDimensions=new Vector3(.06f,.06f,.06f);
    [Min(1)] public float densityGramsPerLiter=850f;
    [Range(.01f,1f)] public float geometryFillFraction=.55f;

    // J/(g*C), W/(m*K), normalized authored compressed-time modifiers.
    [Min(.05f)] public float specificHeat=3.6f;
    [Min(.01f)] public float thermalConductivity=.50f;
    [Min(0)] public float surfaceHeatMultiplier=1f,coreHeatMultiplier=1f,dryContactMultiplier=1f,wetContactMultiplier=1f;

    [Min(0)] public float evaporationGramsPerSecond=.5f;
    [Range(0,1)] public float waterRetentionFraction=.35f;
    public float evaporationStartTemperature=80f,evaporationFullTemperature=155f;
    [Min(0)] public float surfaceDryingRate=.12f;
    [Range(0,1)] public float initialSurfaceMoisture=.35f;
    public bool retainSurfaceWater=true;
    [Min(0)] public float waterReleaseGramsPerSecond;
    public float waterReleaseStartTemperature=80f;

    public float surfaceSetStartTemperature=65f,surfaceSetFullTemperature=100f;
    [Min(0)] public float surfaceSetRate=.035f;
    public float browningStartTemperature=135f;
    [Min(0)] public float browningMultiplier=1f;
    public float burnStartTemperature=175f;
    [Min(0)] public float burnRate=.06f;
    public float softeningStartTemperature=55f,softeningFullTemperature=90f;
    [Min(0)] public float softeningRate=.06f;
    [Min(0)] public float shrinkMultiplier=.65f;
    public bool moistCoreLimit=true,grayBand,uniformRenderFat=true;
    // Optional generic dry-air/tray modifiers. Zero (old serialized assets)
    // is a neutral migrated default, not an instruction to disable cooking.
    [Min(0)] public float ovenAirMultiplier=1f,ovenTrayMultiplier=1f,ovenEvaporationMultiplier=1f,ovenBrowningMultiplier=1f;
    public float OvenAirFactor=>ovenAirMultiplier>0?ovenAirMultiplier:1f;
    public float OvenTrayFactor=>ovenTrayMultiplier>0?ovenTrayMultiplier:1f;
    public float OvenEvaporationFactor=>ovenEvaporationMultiplier>0?ovenEvaporationMultiplier:1f;
    public float OvenBrowningFactor=>ovenBrowningMultiplier>0?ovenBrowningMultiplier:1f;

    public bool edible=true,canCut=true,canCoat=true,allowSeasoning=true,allowSlenderTumble;

    // Phase 2 infusion authoring seam. Flavor basis is extensive taste units,
    // not extra solid or liquid grams. No implicit infusion in phase 1.
    [Min(0)] public float aromaticReleaseRate;
    public float aromaticReleaseStartTemperature=75f;
    [Range(0,1)] public float aromaticReleaseFraction=.5f;

    public float EstimatedMassGrams=>densityGramsPerLiter*referenceDimensions.x*referenceDimensions.y*
        referenceDimensions.z*1000f*geometryFillFraction;
    public float DefaultMassGrams=>referenceMassGrams>0?referenceMassGrams:EstimatedMassGrams;
    public bool TryValidate(out string issue)
    {
        issue=null;
        if(!enabled)return true;
        if(version!=1){issue="Unsupported physical profile version";return false;}
        if(string.IsNullOrEmpty(stableId)){issue="Stable ID is required";return false;}
        for(int i=0;i<stableId.Length;i++)
        {
            char c=stableId[i];
            if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||i>0&&(c=='-'||c=='_'||c=='.')))
                {issue="Stable ID must use lowercase letters/digits and optional -_.";return false;}
        }
        bool Positive(float v)=>Finite(v)&&v>0;
        bool NonNegative(float v)=>Finite(v)&&v>=0;
        bool Fraction(float v)=>Finite(v)&&v>=0&&v<=1;
        if(!Positive(referenceDimensions.x)||!Positive(referenceDimensions.y)||!Positive(referenceDimensions.z)||
            !NonNegative(referenceMassGrams)||!Positive(densityGramsPerLiter)||!Fraction(geometryFillFraction)||geometryFillFraction<=0||
            !Positive(DefaultMassGrams)||!Positive(EstimatedMassGrams))
            {issue="Invalid dimensions, mass, density or geometry fill";return false;}
        if(!Positive(specificHeat)||!Positive(thermalConductivity)||
            !NonNegative(surfaceHeatMultiplier)||!NonNegative(coreHeatMultiplier)||
            !NonNegative(dryContactMultiplier)||!NonNegative(wetContactMultiplier))
            {issue="Invalid thermal properties";return false;}
        if(!NonNegative(evaporationGramsPerSecond)||!Fraction(waterRetentionFraction)||!NonNegative(surfaceDryingRate)||
            !Fraction(initialSurfaceMoisture)||!NonNegative(waterReleaseGramsPerSecond)||
            !Finite(waterReleaseStartTemperature)||!Finite(evaporationStartTemperature)||
            !Finite(evaporationFullTemperature)||evaporationFullTemperature<=evaporationStartTemperature)
            {issue="Invalid retention/evaporation/release";return false;}
        if(!Finite(surfaceSetStartTemperature)||!Finite(surfaceSetFullTemperature)||surfaceSetFullTemperature<=surfaceSetStartTemperature||
            !NonNegative(surfaceSetRate)||!Finite(browningStartTemperature)||!NonNegative(browningMultiplier)||
            !Finite(burnStartTemperature)||burnStartTemperature<=browningStartTemperature||!NonNegative(burnRate)||
            !Finite(softeningStartTemperature)||!Finite(softeningFullTemperature)||softeningFullTemperature<=softeningStartTemperature||
            !NonNegative(softeningRate)||!NonNegative(shrinkMultiplier)||!NonNegative(ovenAirMultiplier)||
            !NonNegative(ovenTrayMultiplier)||!NonNegative(ovenEvaporationMultiplier)||!NonNegative(ovenBrowningMultiplier))
            {issue="Invalid transformation temperatures/rates";return false;}
        if(!NonNegative(aromaticReleaseRate)||!Fraction(aromaticReleaseFraction)||!Finite(aromaticReleaseStartTemperature))
            {issue="Invalid aromatic release settings";return false;}
        return true;
    }
    static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
}

// Shared pure policies for pan, later oven, authoring preview and tests.
public static class IngredientPhysicalPolicy
{
    public static float Unit(float value)=>Math.Max(0f,Math.Min(1f,value));
    public static float Exposure(float temperature,float start,float full)=>Unit((temperature-start)/Math.Max(.001f,full-start));
    public static float Thickness(Vector3 size)=>Math.Max(.004f,Math.Min(Math.Abs(size.x),Math.Min(Math.Abs(size.y),Math.Abs(size.z))));
    public static float Area(Vector3 size,int side)=>Math.Abs(side<2?size.x*size.z:side<4?size.y*size.z:size.x*size.y);
    public static float TotalArea(Vector3 size)=>2f*(Area(size,0)+Area(size,2)+Area(size,4));
    public static float AreaFactor(IngredientPhysicalProfile p,Vector3 size)=>
        Math.Max(0,TotalArea(size)/Math.Max(.000001f,TotalArea(p.referenceDimensions)));
    public static float Diffusion(IngredientPhysicalProfile p)=>Math.Max(.05f,Math.Min(8f,p.thermalConductivity/.5f*3.6f/Math.Max(.05f,p.specificHeat)));
    public static float SurfaceFactor(IngredientPhysicalProfile p,bool wet)=>Diffusion(p)*p.surfaceHeatMultiplier*
        (wet?p.wetContactMultiplier:p.dryContactMultiplier);
    public static float CoreFactor(IngredientPhysicalProfile p)=>Diffusion(p)*p.coreHeatMultiplier;
    public static float Approach(float current,float target,float rate,float dt)
        =>current+(target-current)*(1f-(float)Math.Exp(-Math.Max(0f,rate)*Math.Max(0f,dt)));
    public static float Progress(float current,float rate,float exposure,float dt)
        =>Unit(Approach(current,1f,rate*Unit(exposure),dt));
    public static float AvailableWater(float initial,float retained,float retention)
        =>Math.Max(0,retained-Math.Max(0,initial)*Unit(retention));
    // Once the exterior dries, interior moisture diffuses more slowly;
    // a wet center no longer indefinitely suppresses browning and burn.
    public static float EvaporationSurfaceFactor(IngredientPhysicalProfile p,float moisture)
        =>.025f+.975f*Unit(moisture/Math.Max(.05f,p.initialSurfaceMoisture));
    public static float WaterEvaporation(IngredientPhysicalProfile p,float temperature,float faceAreaRatio,float dt)
        =>Math.Max(0,p.evaporationGramsPerSecond)*Math.Max(0,faceAreaRatio)*
            Exposure(temperature,p.evaporationStartTemperature,p.evaporationFullTemperature)*Math.Max(0,dt);
    public static float WaterRelease(IngredientPhysicalProfile p,float temperature,float faceAreaRatio,float dt)
        =>Math.Max(0,p.waterReleaseGramsPerSecond)*Math.Max(0,faceAreaRatio)*
            Exposure(temperature,p.waterReleaseStartTemperature,p.waterReleaseStartTemperature+35f)*Math.Max(0,dt);
    public static float BrowningIncrement(IngredientPhysicalProfile p,float temperature,float moisture,float compositionSpeed,float dt)
        =>moisture>.02f?0f:Exposure(temperature,p.browningStartTemperature,p.browningStartTemperature+60f)*
            .06f*compositionSpeed*p.browningMultiplier*Math.Max(0,dt);
    public static float BurnIncrement(IngredientPhysicalProfile p,float temperature,float moisture,float browned,float dt)
        =>moisture>.02f||browned<.8f?0f:p.burnRate*Exposure(temperature,p.burnStartTemperature,p.burnStartTemperature+45f)*Math.Max(0,dt);
}
