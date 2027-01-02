using System;

// Normalized concave inner profile from EggMeshFactory.Bowl. Capacity is the
// useful volume below the rim; visual level follows volume, not sphere scale.
public static class BowlSurfacePolicy
{
    public const float Bottom=-.30f, Top=.40f;
    static float Clamp(float x,float min,float max)=>Math.Max(min,Math.Min(max,x));
    public static float Radius(float y)
    {
        y=Clamp(y,Bottom,.50f);
        if(y<-.21f)return .27f+(y+.30f)/.09f*.08f;
        if(y<.38f)return .35f+(y+.21f)/.59f*.094f;
        return .444f+(y-.38f)/.12f*.018f;
    }
    static float Frustum(float h,float a,float b)=>h*(a*a+a*b+b*b)/3f;
    public static float Volume(float y)
    {
        y=Clamp(y,Bottom,.50f);
        float first=Math.Min(y,-.21f);
        float v=Frustum(first-Bottom,.27f,Radius(first));
        if(y>-.21f){float second=Math.Min(y,.38f);v+=Frustum(second+.21f,.35f,Radius(second));}
        if(y>.38f)v+=Frustum(y-.38f,.444f,Radius(y));
        return v;
    }
    public static float Level(float fraction)
    {
        float desired=Clamp(fraction,0f,1f)*Volume(Top),lo=Bottom,hi=Top;
        for(int i=0;i<17;i++){float mid=(lo+hi)*.5f;if(Volume(mid)<desired)lo=mid;else hi=mid;}
        return (lo+hi)*.5f;
    }
    // Relative occupied volumes, not replacement of authoritative grams.
    public static float SpecificVolume(MixIngredient i)=>i switch {
        MixIngredient.Oil=>1.09f,MixIngredient.Butter=>1.08f,MixIngredient.RenderedFat=>1.09f,
        MixIngredient.Flour=>1.35f,MixIngredient.Crumbs=>1.50f,MixIngredient.Sugar=>.88f,
        MixIngredient.Milk=>.97f,MixIngredient.Salt=>.48f,MixIngredient.Pepper=>1.2f,
        MixIngredient.Chili=>1.2f,MixIngredient.SolubleSolids=>.84f,_=>1f};
    public static float FillFraction(MixBatch batch)
    {
        float volume=0;
        for(int i=0;i<MixBatch.IngredientCount;i++)volume+=batch[(MixIngredient)i]*SpecificVolume((MixIngredient)i);
        // Foam expands, but can't render beyond a real vessel's safe rim.
        if(batch.Result==MixResult.Meringue||batch.Candidate==MixResult.Meringue)volume*=1f+batch.Aeration*.65f;
        return Clamp(volume/batch.MaxCapacity,0f,1f);
    }
    // Bounded damped ring. The disturbance dies naturally, is smaller in a
    // film, and stays below lip/above bottom; it does not change batch mass.
    public static float Wave(float distance,float age,float strength,float mobility)
    {
        if(age<0||age>2.5f)return 0;
        float waveFront=distance-age*.85f;
        float envelope=(float)Math.Exp(-age*(3.3f-1.6f*mobility)-waveFront*waveFront*80f);
        return strength*mobility*envelope*(float)Math.Cos(waveFront*33f);
    }
    public static float LimitHeight(float level,float offset)=>level+Clamp(offset,-Math.Min(.075f,(level-Bottom)*.70f), Math.Min(.075f,.46f-level));
}
