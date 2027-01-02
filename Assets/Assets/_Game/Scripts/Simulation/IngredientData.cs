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
    [Header("Composition")]
    [Range(0, 1)] public float water, fat, protein, starch, sugar;

    [Header("Taste (game flavor units per gram)")]
    public TasteFlavorCoefficients taste;
    [Range(0, 1)] public float tasteSavoryPotential = .25f;

    [Header("Appearance (visual only)")]
    public FoodAppearance appearance;
    public Color skin = new Color(.8f, .65f, .42f);

    // Old assets without an appearance keep exactly their legacy presentation.
    public FoodAppearance Appearance => appearance != FoodAppearance.Automatic ? appearance :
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
