using System;
using UnityEngine;

// Authored game flavor units per gram. Inspector values are not dietary data.
[Serializable]
public struct TasteFlavorCoefficients
{
    [Min(0)] public float sweet,sour,salty,bitter,umami,chiliHeat,richness;
    public TasteLoad Load => new TasteLoad(
        Mathf.Max(0,sweet),Mathf.Max(0,sour),Mathf.Max(0,salty),
        Mathf.Max(0,bitter),Mathf.Max(0,umami),Mathf.Max(0,chiliHeat),Mathf.Max(0,richness));
}
