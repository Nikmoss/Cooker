using System;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class SeasoningNeed { public SeasoningData seasoning; public float min = 0.5f, max = 1.5f; }

[Serializable]
public class Requirement
{
    public IngredientData ingredient;
    [Min(0)] public float minAmount; // γραμμάρια, 0 = χωρίς όριο
    [Min(0)] public float maxAmount; // 0 = χωρίς όριο
    public float minCore, maxCore, minCrust, maxCrust;
    public SeasoningNeed[] seasonings;
    public bool bothSides;
}

// Optional authored taste brief, independent of fixed ingredient/doneness rules.
[Serializable]
public class TasteNeed
{
    public TasteAxis axis;
    [Range(0, 100)] public float min;
    [Range(0, 100)] public float max = 100;
    [Range(0, 1)] public float minimumCoverage;
}

[CreateAssetMenu(menuName = "Cooking/Order")]
public class Order : ScriptableObject
{
    public string dishName;
    public string customerName;
    [TextArea] public string request;
    public Requirement[] items;

    [Header("Optional taste brief")]
    public TasteNeed[] tasteNeeds;
    // Explicitly allowed served additions (e.g. sauce) for opt-in taste orders.
    // The authored required ingredients and normal quantity checks still apply.
    public IngredientData[] permittedTasteExtras;
    public bool permitCompositionalTasteExtras;

    public bool HasTasteBrief => tasteNeeds != null && tasteNeeds.Length > 0;
    public bool TryTasteTargets(out TasteTarget[] targets)
    {
        targets = Array.Empty<TasteTarget>();
        if (!HasTasteBrief) return true;
        var list = new List<TasteTarget>();
        var seen = new HashSet<TasteAxis>();
        foreach (var need in tasteNeeds)
        {
            if (need == null || !seen.Add(need.axis)) return false;
            try { list.Add(new TasteTarget(need.axis, need.min, need.max, need.minimumCoverage)); }
            catch (ArgumentException) { return false; }
        }
        targets = list.ToArray();
        return true;
    }

    public string TasteBrief
    {
        get
        {
            if (!HasTasteBrief) return "";
            if (!TryTasteTargets(out var targets)) return "Taste brief unavailable";
            var words = new List<string>();
            foreach (var t in targets)
            {
                string axis = t.Axis == TasteAxis.ChiliHeat ? "chili heat" :
                    t.Axis.ToString().ToLowerInvariant();
                string phrase;
                if (t.Axis == TasteAxis.ChiliHeat && t.Min >= 65 && t.Max >= 85)
                    phrase = "very spicy";
                else if (t.Axis == TasteAxis.ChiliHeat && t.Min == 0 && t.Max <= 15)
                    phrase = "mild, no strong heat";
                else if (t.Min >= 40 && t.Max >= 70 && t.Max < 100)
                    phrase = axis == "sweet" ? "sweet" : axis == "sour" ? "sour" :
                        axis == "umami" ? "savory" : axis == "richness" ? "rich" : axis;
                else if (t.Min == 0 && t.Max < 100) phrase = "not too " +
                    (t.Axis == TasteAxis.ChiliHeat ? "spicy" : t.Axis == TasteAxis.Umami ? "savory" :
                     t.Axis == TasteAxis.Richness ? "rich" : axis);
                else phrase = $"{axis} {t.Min:0}–{t.Max:0}";
                if (t.MinimumCoverage >= .95) phrase += " throughout";
                else if (t.MinimumCoverage > 0) phrase += $" on {t.MinimumCoverage:P0}+ of bites";
                words.Add(phrase);
            }
            return "Taste: " + string.Join(" · ", words).Replace("sweet · sour", "sweet and sour").Replace("sour · sweet", "sweet and sour");
        }
    }

    public string DisplayRequest => !HasTasteBrief ? request ?? "" :
        string.IsNullOrEmpty(request) ? TasteBrief : request + "\n" + TasteBrief;

}
