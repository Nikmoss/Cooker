using System;
using UnityEngine;

// Authored finite ingredient supply. Adding an ingredient is an asset entry,
// not a new spawning class, mode branch, scene prefab or ingredient enum.
[CreateAssetMenu(menuName="Cooking/Ingredient Supply Catalog")]
public sealed class IngredientSupplyCatalog:ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public IngredientData ingredient;
        [Min(1)] public int count=1;
        public Vector2 firstSlot;
        public Vector2 spacing=new Vector2(.16f,0f);
    }
    [Serializable]
    public class BlendEntry
    {
        public LiquidBlendProfile blend;
        [Min(1)] public int count=1;
        public Vector2 firstSlot;
        public Vector2 spacing=new Vector2(.16f,0f);
    }
    public Vector3 counterCenter=new Vector3(2.96f,0,.084f);
    public Vector3 counterSize=new Vector3(.60f,.10f,1.48f);
    public Vector3 cameraPosition=new Vector3(1.11f,2.62f,-1.47f);
    public Entry[] entries=Array.Empty<Entry>();
    public BlendEntry[] blends=Array.Empty<BlendEntry>();
}
