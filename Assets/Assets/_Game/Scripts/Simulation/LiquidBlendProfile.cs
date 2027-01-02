using System;
using UnityEngine;

// A finite reusable compositional liquid authored by data. Its mass is the
// actual constituent blend; retained flavor is an independent extensive load.
[CreateAssetMenu(menuName="Cooking/Liquid Blend Profile")]
public sealed class LiquidBlendProfile:ScriptableObject
{
    [Serializable]
    public struct Constituent
    {
        public MixIngredient ingredient;
        [Range(0,1)] public float fraction;
    }
    public string stableId="",displayName="Liquid blend";
    [Min(1)] public float supplyGrams=260f;
    public float temperature=20f;
    [Min(1)] public float gramsPerSecond=45f;
    public Constituent[] constituents=Array.Empty<Constituent>();
    public TasteFlavorCoefficients tastePerGram;
    public Color containerColor=new Color(.55f,.34f,.13f);
    public bool TryCreate(out MixBatch batch)
    {
        batch=null;
        if(string.IsNullOrWhiteSpace(stableId)||constituents==null||constituents.Length==0||
            !Finite(supplyGrams)||supplyGrams<=0||!Finite(temperature)||!Finite(gramsPerSecond)||gramsPerSecond<=0)return false;
        float sum=0;
        foreach(var c in constituents)
        {
            if((int)c.ingredient<0||(int)c.ingredient>=MixBatch.IngredientCount||!Finite(c.fraction)||c.fraction<0)return false;
            sum+=c.fraction;
        }
        if(!Finite(sum)||sum<=.001f||Mathf.Abs(sum-1f)>.01f)return false;
        batch=new MixBatch(Mathf.Max(60f,supplyGrams));
        foreach(var c in constituents)if(c.fraction>0)batch.Add(c.ingredient,supplyGrams*c.fraction/sum,temperature);
        batch.ExtraFlavor.Add(stableId,tastePerGram.Load.Scale(batch.Mass),batch.Mass);
        return batch.Mass>.001f;
    }
    static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
}
