using System;
using UnityEngine;

// One authored source of calibration for every compositional ingredient.
// Direct shaker grams and the same ingredient in a vessel use the same units.
[CreateAssetMenu(menuName="Cooking/Taste Calibration")]
public sealed class TasteCalibrationData : ScriptableObject
{
    [Serializable]
    public struct Row
    {
        public MixIngredient ingredient;
        public TasteFlavorCoefficients coefficients;
    }
    public Row[] ingredients;
    public TasteLoad PerGram(MixIngredient ingredient)
    {
        if(ingredients!=null)
            foreach(var row in ingredients)
                if(row.ingredient==ingredient)return row.coefficients.Load;
        return TasteMix.PerGram(ingredient);
    }
}
