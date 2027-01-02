using System;

// Only the pan's visual representation changes: actual ingredient grams,
// cooked work, native phases and all pan reactions still belong to MixBatch/Pan.
public static class PanSeasoningVisualPolicy
{
    public const int MaxGrains=48;
    public const int VerticesPerGrain=12;
    static readonly MixIngredient[] ingredients=(MixIngredient[])Enum.GetValues(typeof(MixIngredient));
    static readonly MixIngredient[] seasoning={MixIngredient.Salt,MixIngredient.Pepper,MixIngredient.Chili};

    public static bool IsSeasoning(MixIngredient ingredient)=>
        ingredient==MixIngredient.Salt||ingredient==MixIngredient.Pepper||ingredient==MixIngredient.Chili;

    public static bool IsDryOnly(MixBatch batch)
    {
        if(batch==null||batch.Mass<=.001f)return false;
        foreach(var ingredient in ingredients)
        {
            // A real wet/non-seasoning constituent retains ordinary mixture
            // rendering (including seasoning after real stirring/dissolution).
            if(!IsSeasoning(ingredient)&&batch[ingredient]>0f)return false;
        }
        foreach(var ingredient in seasoning)if(batch[ingredient]>0f)return true;
        return false;
    }

    public static int GrainCount(MixBatch batch)
    {
        if(!IsDryOnly(batch))return 0;
        int kinds=0;
        foreach(var ingredient in seasoning)if(batch[ingredient]>0f)kinds++;
        return Math.Max(kinds,(int)Math.Ceiling(Math.Min(MaxGrains,batch.Mass*400f)));
    }

    // Always show at least one of each present type; remaining samples
    // represent relative actual mass. Fixed sequence does not consume game RNG.
    public static MixIngredient GrainKind(MixBatch batch,int index)
    {
        int n=0;
        foreach(var ingredient in seasoning)
        {
            if(batch[ingredient]<=0f)continue;
            if(index==n++)return ingredient;
        }
        double unit=(index+1)*.6180339887498949;
        float pick=(float)((unit-Math.Floor(unit))*batch.Mass);
        MixIngredient last=MixIngredient.Salt;
        foreach(var ingredient in seasoning)
        {
            if(batch[ingredient]<=0f)continue;
            last=ingredient;
            pick-=batch[ingredient];
            if(pick<=0)return ingredient;
        }
        return last;
    }

    public static float RadiusMeters(float sample)=>.00075f+.00070f*Math.Max(0f,Math.Min(1f,sample));
    public static float HeightMeters(float sample)=>.00040f+.00038f*Math.Max(0f,Math.Min(1f,sample));
}
