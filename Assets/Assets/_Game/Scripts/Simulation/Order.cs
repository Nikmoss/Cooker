using System;
using UnityEngine;

[System.Serializable]
public class SeasoningNeed { public SeasoningData seasoning; public float min = 0.5f, max = 1.5f; }

[Serializable]
public class Requirement
{
    public IngredientData ingredient;
    public float minCore, maxCore, minCrust, maxCrust;
    public SeasoningNeed[] seasonings;
    public bool bothSides;
}

[CreateAssetMenu(menuName = "Cooking/Order")]
public class Order : ScriptableObject
{
    [TextArea] public string request;
    public Requirement[] items;
}