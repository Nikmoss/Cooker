using UnityEngine;

[CreateAssetMenu(menuName = "Cooking/Seasoning")]
public class SeasoningData : ScriptableObject
{
    public const float GramsPerDose = .10f;
    // Gameplay identity is authored, never derived from the display name.
    public MixIngredient FlavorIngredient = MixIngredient.Salt;
    public bool ValidFlavor=>FlavorIngredient==MixIngredient.Salt||FlavorIngredient==MixIngredient.Pepper||FlavorIngredient==MixIngredient.Chili;
    public Color color = Color.white;
    public float strength = 0.8f; // πόσο προσθέτει κάθε δευτερόλεπτο
}
