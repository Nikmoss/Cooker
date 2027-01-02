using System;

// Presentation-only wet mixture classification and conservative visual
// volume helpers. PanMixture remains authoritative for grams and footprint.
public static class PanLiquidFilmPolicy
{
    static float Unit(float v)=>Math.Max(0f,Math.Min(1f,v));
    public static float Mobility(MixBatch b)
    {
        if(b==null||b.Mass<=.001f)return 0;
        if(b.Result==MixResult.Dough||b.Result==MixResult.Meringue||b.Result==MixResult.Mayonnaise||
           b.Result==MixResult.Hollandaise||b.Result==MixResult.Custard||b.Result==MixResult.Batter||
           b.Result==MixResult.Curdled||b.Result==MixResult.Split)return 0;
        float aqueous=b[MixIngredient.Water]+b[MixIngredient.Acid]+b[MixIngredient.Milk];
        float eggs=b[MixIngredient.White]+b[MixIngredient.Yolk];
        float fats=b[MixIngredient.Oil]+b[MixIngredient.RenderedFat]+(b.Temperature>=30?b[MixIngredient.Butter]:0);
        float dry=b[MixIngredient.Flour]+b[MixIngredient.Crumbs];
        float sugar=b[MixIngredient.Sugar];
        if(aqueous+eggs+fats<=.001f||dry>b.Mass*.12f||sugar>aqueous*1.35f)return 0;
        float mobility=(aqueous+.78f*fats+.64f*eggs+.40f*sugar)/b.Mass;
        // Wet starch, setting eggs and dense caramel become ordinary thick
        // regions again. Plain warm water/lemon do not turn into dough.
        mobility*=1f-Unit(dry/b.Mass*5f);
        mobility*=1f-Unit(b.CookProgress*(eggs+dry+sugar)/b.Mass);
        mobility*=1f-.9f*b.SauceViscosity;
        return Unit(mobility);
    }
    public static bool IsFilm(MixBatch b)=>Mobility(b)>=.46f;
    public static float Opacity(MixBatch b)
    {
        float total=b.Mass;
        if(total<=.001f)return 0;
        float water=b[MixIngredient.Water],acid=b[MixIngredient.Acid],milk=b[MixIngredient.Milk];
        float oil=b[MixIngredient.Oil]+b[MixIngredient.RenderedFat]+b[MixIngredient.Butter];
        float white=b[MixIngredient.White],yolk=b[MixIngredient.Yolk],sugar=b[MixIngredient.Sugar];
        float opacity=(.16f*water+.25f*acid+.98f*milk+.34f*oil+.46f*white+.97f*yolk+.24f*sugar+
            Math.Max(0,total-water-acid-milk-oil-white-yolk-sugar)*.84f)/total;
        if(b.HasSolubleSolids)opacity=Math.Max(opacity,.38f+.58f*b.SauceViscosity);
        return Unit(opacity+.3f*b.CookProgress*(white+yolk+sugar)/total);
    }
    // Soft optical contact line. Geometry and integrated volume profile
    // are independent: this is only an absorption/coverage fade.
    public static float EdgeOpacity(float fraction)
    {
        float t=Unit((1f-fraction)/.22f);
        return t*t*(3f-2f*t);
    }
    public static float LitersEquivalent(MixBatch b)
    {
        // Approximate relative occupied milliliters; no model mutation.
        float ml=0;for(int i=0;i<MixBatch.IngredientCount;i++)ml+=b[(MixIngredient)i]*BowlSurfacePolicy.SpecificVolume((MixIngredient)i);
        return ml*.001f;
    }
    public static float AdvanceRadius(float current,float target,float mobility,float seconds)
    {
        target=Math.Max(0,target);
        if(current<=0)return target*.72f;
        if(target<=current)return target;
        float rate=3.0f+5.0f*Unit(mobility);
        return Math.Min(target,current+(target-current)*(1f-(float)Math.Exp(-Math.Max(0,seconds)*rate)));
    }
    public static float Profile(float fraction)
    {
        // Mostly planar surface with a narrow rounded contact line.
        fraction=Unit(fraction);
        return fraction<=.84f?1f:(1f-fraction)/.16f;
    }
    public static float DepthMeters(float liters,float weightedArea,float cap)
        =>Math.Min(Math.Max(0,cap),Math.Max(0,liters)*.001f/Math.Max(.0000001f,weightedArea));
}
