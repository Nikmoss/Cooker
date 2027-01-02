using UnityEngine;

// Visual classification is explicit; it does not change thermal or recipe data.
public enum FoodAppearance
{
    Automatic = 0, Steak = 1, Potato = 2, Butter = 3,
    ChickenBreast = 4, Salmon = 5, Carrot = 6, Onion = 7
}

[CreateAssetMenu(menuName = "Cooking/Ingredient")]
public class IngredientData : ScriptableObject
{
    [Header("Generic physical profile (optional)")]
    public string displayName;
    public IngredientPhysicalProfile physicalProfile;
    public IngredientAppearanceProfile appearanceProfile;
    [System.NonSerialized] IngredientPhysicalProfile validatedProfile;
    [System.NonSerialized] bool profileValid;
    public IngredientPhysicalProfile PhysicalProfile
    {
        get
        {
            if(physicalProfile==null||!physicalProfile.enabled)return null;
            if(validatedProfile!=physicalProfile){validatedProfile=physicalProfile;profileValid=ValidatePhysical(out _);}
            return profileValid?physicalProfile:null;
        }
    }
    void OnValidate(){validatedProfile=null;}
    public string StableId=>PhysicalProfile!=null?PhysicalProfile.stableId:null;
    public float DefaultMassGrams=>PhysicalProfile!=null?PhysicalProfile.DefaultMassGrams:100f;
    public Vector3 DefaultDimensions=>PhysicalProfile!=null?PhysicalProfile.referenceDimensions:new Vector3(.08f,.08f,.08f);
    public bool ValidatePhysical(out string issue)
    {
        issue=null;
        if(physicalProfile==null||!physicalProfile.enabled)return true;
        if(!physicalProfile.TryValidate(out issue))return false;
        bool Fraction(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v)&&v>=0&&v<=1;
        if(!Fraction(water)||!Fraction(fat)||!Fraction(protein)||!Fraction(starch)||!Fraction(sugar)||
            water+fat+protein+starch+sugar>1.01f){issue="Composition fractions must be finite and sum to at most 1";return false;}
        bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        bool NonNegative(float v)=>Finite(v)&&v>=0;
        if(!NonNegative(taste.sweet)||!NonNegative(taste.sour)||!NonNegative(taste.salty)||!NonNegative(taste.bitter)||
            !NonNegative(taste.umami)||!NonNegative(taste.chiliHeat)||!NonNegative(taste.richness)||!Fraction(tasteSavoryPotential))
            {issue="Taste coefficients must be finite and nonnegative";return false;}
        if(canMelt&&(meltedLiquid==null||!Finite(meltingRate)||meltingRate<=0||!Finite(meltingTemperature)||
            !Finite(liquidLevelPer100g)||liquidLevelPer100g<=0))
            {issue="Meltable food needs an accepted liquid role and valid thermal/rate values";return false;}
        if(renderedFat!=null&&(fat<=0||!NonNegative(fatRenderStartTemperature)||!NonNegative(fatRenderFullTemperature)||
            fatRenderFullTemperature<=fatRenderStartTemperature||!NonNegative(fatRenderGramsPerSecond)||!Fraction(retainedFatFraction)))
            {issue="Invalid rendered fat profile";return false;}
        return true;
    }
    [Header("Composition")]
    [Range(0, 1)] public float water, fat, protein, starch, sugar;

    [Header("Taste (game flavor units per gram)")]
    public TasteFlavorCoefficients taste;
    [Range(0, 1)] public float tasteSavoryPotential = .25f;

    [Header("Appearance (visual only)")]
    public FoodAppearance appearance;
    public Color skin = new Color(.8f, .65f, .42f);

    // Old assets without an appearance keep exactly their legacy presentation.
    public FoodAppearance Appearance => physicalProfile!=null&&physicalProfile.enabled ? FoodAppearance.Automatic : appearance != FoodAppearance.Automatic ? appearance :
        canMelt ? FoodAppearance.Butter :
        protein > .1f && starch < .05f ? FoodAppearance.Steak : FoodAppearance.Potato;

    [Header("Cooking Colors")]
    public Color raw = new Color(0.65f, 0.15f, 0.2f);
    public Color cooked = new Color(0.5f, 0.38f, 0.32f);
    public Color browned = new Color(0.35f, 0.17f, 0.06f);

    [UnityEngine.Serialization.FormerlySerializedAs("pink")]
    public Color mid = new Color(0.8f, 0.4f, 0.45f);

    public Color golden = new Color(0.62f, 0.36f, 0.15f);
    public float midTemp = 55, doneTemp = 75;

    [Header("Melting")]
    public bool canMelt;
    public float meltingTemperature = 30f;
    public float meltingRate = 5f;
    public LiquidData meltedLiquid;
    public float liquidLevelPer100g = 0.01f;

    [Header("Rendering solid fat")]
    public LiquidData renderedFat;
    [Min(0)] public float fatRenderStartTemperature = 75f;
    [Min(0)] public float fatRenderFullTemperature = 145f;
    [Min(0)] public float fatRenderGramsPerSecond = 1.3f;
    [Range(0, 1)] public float retainedFatFraction = .15f;
}
