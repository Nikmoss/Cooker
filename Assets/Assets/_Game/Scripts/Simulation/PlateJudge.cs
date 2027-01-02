using System.Collections.Generic;
using System.Linq;
using System.Text;
using Cooker.Campaign;
using UnityEngine;

public sealed class PlateResult
{
    public readonly string Dish, Feedback;
    public readonly int Score;
    public readonly bool HasFood;
    public IReadOnlyList<TechniqueEvidence> Evidence { get; }
    public TasteAssessment Taste { get; }
    public int RecipeScore { get; }

    public PlateResult(string dish, int score, string feedback, bool hasFood,
        IEnumerable<TechniqueEvidence> evidence = null, TasteAssessment taste = null, int? recipeScore = null)
    {
        Dish = dish;
        Score = score;
        Feedback = feedback;
        HasFood = hasFood;
        Taste = taste; RecipeScore = recipeScore ?? score;
        Evidence = System.Array.AsReadOnly(evidence?.ToArray() ?? System.Array.Empty<TechniqueEvidence>());
    }

    public string Reaction => Score >= 90 ? "Excellent work, chef!" :
        Score >= 75 ? "Good meal. A few details to improve." :
        Score >= 50 ? "Not quite what I ordered." : "I'm disappointed with this meal.";
}

// Evaluates a snapshot of the physically plated food only, without modifying it.
public static class PlateJudge
{
    // Integration installs TastePlateSnapshot.Capture here once the native
    // adapter is ready. Legacy orders never use it. Explicit overload supports
    // deterministic immutable test snapshots without reconstructing flavor.
    public static System.Func<IReadOnlyList<FoodState>, IReadOnlyList<TastePortion>> CaptureTasteSnapshot { get; set; }
    public static System.Func<FoodState,bool> IsCompositionalTasteExtra { get; set; }
    public static PlateResult Evaluate(Order order, IReadOnlyList<FoodState> plated)
    {
        var capture = CaptureTasteSnapshot;
        bool shouldCapture = order != null && order.HasTasteBrief && order.items != null &&
            order.items.Length > 0 && plated != null && plated.Count > 0 && order.TryTasteTargets(out _);
        return Evaluate(order, plated, shouldCapture && capture != null ? capture(plated) : null);
    }

    public static PlateResult Evaluate(Order order, IReadOnlyList<FoodState> plated,
        IReadOnlyList<TastePortion> tasteSnapshot)
    {
        if (order == null || order.items == null || order.items.Length == 0)
            return new PlateResult("No order", 0, "No recipe configured.", false);
        string dish = string.IsNullOrEmpty(order.dishName) ? order.request : order.dishName;
        if (plated.Count == 0)
            return new PlateResult(dish, 0, "Put food on the plate before serving.", false);

        var feedback = new StringBuilder();
        var evidence = new List<TechniqueEvidence>();
        float summed = 0;
        bool requiredFoodFailure = false;
        foreach (var r in order.items)
        {
            var found = plated.Where(f => f != null && f.data == r.ingredient && f.amount > 0).ToList();
            string name = Name(r.ingredient);
            if (found.Count == 0) { requiredFoodFailure = true; feedback.AppendLine($"{name}: MISSING"); continue; }

            float amount = found.Sum(f => f.amount);
            float coverage = r.minAmount > 0 ? Mathf.Clamp01(amount / r.minAmount) : 1f;
            float quantity = r.maxAmount > 0 && amount > r.maxAmount ? r.maxAmount / amount : 1f;
            string quantityNote = amount < r.minAmount ? "too little" :
                r.maxAmount > 0 && amount > r.maxAmount ? "too much" : "correct";

            float core = Weighted(found, f => InRange(f.DonenessCore, r.minCore, r.maxCore) ? 1f : 0f);
            float crust = Weighted(found, f => !Burnt(f) &&
                InRange(Crust(f, r.bothSides), r.minCrust, r.maxCrust) ? 1f : 0f);

            int raw = found.Count(f => f.DonenessCore < r.minCore);
            int over = found.Count(f => f.DonenessCore > r.maxCore);
            int burnt = found.Count(Burnt);
            requiredFoodFailure |= raw > 0 || burnt > 0;
            int pale = found.Count(f => !Burnt(f) && Crust(f, r.bothSides) < r.minCrust);
            int dark = found.Count(f => !Burnt(f) && Crust(f, r.bothSides) > r.maxCrust);
            // Same recipe-specific measurements as the score. Positive facts require
            // every present piece to meet the criterion; any actual mistake is recorded.
            string observedIngredient = EvidenceIngredient(r.ingredient, order);
            if (observedIngredient != null)
            {
                if (raw > 0) evidence.Add(new TechniqueEvidence(observedIngredient, Technique.Undercooked));
                if (over > 0) evidence.Add(new TechniqueEvidence(observedIngredient, Technique.Overcooked));
                if (found.All(f => InRange(f.DonenessCore, r.minCore, r.maxCore)))
                    evidence.Add(new TechniqueEvidence(observedIngredient, Technique.CorrectDoneness));
                if (burnt > 0) evidence.Add(new TechniqueEvidence(observedIngredient, Technique.Burnt));
                if (pale > 0) evidence.Add(new TechniqueEvidence(observedIngredient, Technique.PaleCrust));
                if (found.All(f => !Burnt(f) && InRange(Crust(f, r.bothSides), r.minCrust, r.maxCrust)))
                    evidence.Add(new TechniqueEvidence(observedIngredient, Technique.GoldenCrust));
            }
            feedback.AppendLine($"{name}: {amount:0}g ({quantityNote}), {found.Count} pc");
            feedback.AppendLine($"  Doneness: {found.Count - raw - over} ready / {raw} under / {over} over");
            feedback.AppendLine($"  Serving core: {Weighted(found, f => f.core):0}°C");
            feedback.AppendLine($"  Crust: {found.Count - burnt - pale - dark} good / {pale} pale / {dark} dark / {burnt} burnt");

            float seasoning = 1f;
            if (r.seasonings != null && r.seasonings.Length > 0)
            {
                float good = 0;
                foreach (var need in r.seasonings)
                {
                    if (need == null || need.seasoning == null) continue;
                    var s = need.seasoning;
                    float a = Weighted(found, f => InRange(Dose(f, s, r.bothSides, 0), need.min, need.max) ? 1f : 0f);
                    float b = r.bothSides ? Weighted(found, f => InRange(Dose(f, s, true, 1), need.min, need.max) ? 1f : 0f) : a;
                    good += (a + b) / 2f;
                    // Salt is an authored SeasoningData asset, not a word inferred
                    // from feedback or other seasoning. Check the same faces/doses.
                    if (observedIngredient != null && string.Equals(s.name, "Salt", System.StringComparison.OrdinalIgnoreCase))
                    {
                        bool low = false, high = false, allInRange = true;
                        foreach (var f in found)
                            for (int face = 0; face < (r.bothSides ? 2 : 1); face++)
                            {
                                float dose = Dose(f, s, r.bothSides, face);
                                low |= dose < need.min;
                                high |= dose > need.max;
                                allInRange &= InRange(dose, need.min, need.max);
                            }
                        if (low) evidence.Add(new TechniqueEvidence(observedIngredient, Technique.Undersalted));
                        if (high) evidence.Add(new TechniqueEvidence(observedIngredient, Technique.Oversalted));
                        if (allInRange) evidence.Add(new TechniqueEvidence(observedIngredient, Technique.BalancedSalt));
                    }
                    string note(int side) => SeasoningNote(found, f => Dose(f, s, r.bothSides, side), need);
                    feedback.AppendLine(r.bothSides ? $"  {s.name}: face 1 {note(0)} / face 2 {note(1)}" :
                        $"  {s.name}: {note(0)}");
                }
                seasoning = good / r.seasonings.Length;
            }
            // Partial portions cannot earn a perfect score. Count quality by mass,
            // not by piece count, so cutting into tiny pieces cannot inflate points.
            summed += coverage * (20f * quantity + 35f * core + 25f * crust + 20f * seasoning);
        }

        float extraMass = 0;
        foreach (var group in plated.Where(f => f != null && f.data != null &&
            !order.items.Any(r => r.ingredient == f.data) &&
            !PermittedTasteExtra(order,f)).GroupBy(f => f.data))
        {
            float mass = group.Sum(f => Mathf.Max(0, f.amount));
            extraMass += mass;
            feedback.AppendLine($"{Name(group.Key)}: not ordered ({mass:0}g)");
        }
        float penalty = Mathf.Min(20f, extraMass * 0.1f);
        if (penalty > 0) feedback.AppendLine($"Extra food penalty: -{penalty:0} pts");
        int score = (int)System.Math.Round(Mathf.Max(0f, summed / order.items.Length - penalty));
        // An optional taste brief never raises the existing recipe grade. It
        // is an additional customer requirement, not a way to rescue raw/burnt
        // or missing requested food. Missing adapter/configuration cannot submit.
        if (order.HasTasteBrief)
        {
            if (!order.TryTasteTargets(out var targets))
                return new PlateResult(dish, 0, "Invalid customer taste brief.", false);
            if (tasteSnapshot == null)
                return new PlateResult(dish, 0, "Taste evaluation not ready; try again.", false);
            var taste = TasteModel.Assess(tasteSnapshot, targets);
            if (!taste.HasFood)
                return new PlateResult(dish, 0, "Put edible food on the plate before tasting.", false);
            int finalScore = (int)System.Math.Round(score * (.6 + .4 * taste.Score / 100));
            if (!taste.Passed) finalScore = System.Math.Min(74, finalScore);
            if (requiredFoodFailure || plated.Any(f => f != null && f.amount > 0 && Burnt(f)))
                finalScore = System.Math.Min(49, finalScore);
            var tasteFeedback = new StringBuilder();
            tasteFeedback.AppendLine($"Taste: {(taste.Passed ? "matched" : "not matched")} ({taste.Score:0}/100)");
            foreach (var axis in taste.Results)
            {
                tasteFeedback.AppendLine($"  {TasteModel.Describe(axis)} — {axis.Intensity:0}/100" +
                    (axis.Target.MinimumCoverage > 0 ? $", {axis.InRangeMassFraction:P0} of portions in range" : ""));
            }
            tasteFeedback.Append(feedback.ToString().TrimEnd());
            return new PlateResult(dish, finalScore, tasteFeedback.ToString(), true,
                evidence.OrderByDescending(e => e.IsMistake), taste, score);
        }
        // Mistakes first so the short reveal cannot hide them behind positive facts.
        return new PlateResult(dish, score, feedback.ToString().TrimEnd(), true,
            evidence.OrderByDescending(e => e.IsMistake));
    }

    static bool PermittedTasteExtra(Order order,FoodState food)
    {
        if(!order.HasTasteBrief)return false;
        if(order.permittedTasteExtras!=null&&order.permittedTasteExtras.Contains(food.data))return true;
        return order.permitCompositionalTasteExtras&&IsCompositionalTasteExtra!=null&&IsCompositionalTasteExtra(food);
    }

    // Display aliases are limited to the currently authored fries dishes. If an
    // unknown ingredient has no reliable name, do not invent an observation.
    static string EvidenceIngredient(IngredientData data, Order order)
    {
        if (data == null || string.IsNullOrWhiteSpace(data.name)) return null;
        string name = Name(data).Trim();
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (string.Equals(name, "Potato", System.StringComparison.OrdinalIgnoreCase) &&
            (order.dishName == "Steak & fries" || order.dishName == "Crispy fries")) return "fries";
        return name.ToLowerInvariant();
    }

    static string Name(IngredientData data) => data == null ? "Unknown" :
        !string.IsNullOrWhiteSpace(data.displayName)?data.displayName:data.name.Replace("Data", "");
    static bool InRange(float value, float min, float max) => value >= min && value <= max;
    static float Weighted(List<FoodState> foods, System.Func<FoodState, float> value)
    {
        float total = foods.Sum(f => f.amount);
        return total > 0 ? foods.Sum(f => value(f) * f.amount) / total : 0f;
    }

    static string SeasoningNote(List<FoodState> foods, System.Func<FoodState, float> dose, SeasoningNeed need)
    {
        float low = Weighted(foods, f => dose(f) < need.min ? 1f : 0f);
        float high = Weighted(foods, f => dose(f) > need.max ? 1f : 0f);
        if (low <= 0.001f && high <= 0.001f) return "correct";
        if (low > 0.001f && high > 0.001f) return "uneven (low & high)";
        return low > 0.001f ? $"low on {low:P0}" : $"high on {high:P0}";
    }

    static bool Burnt(FoodState f) => f.browning.Any(v => v > 1.5f);

    static int BestPair(FoodState f)
    {
        int best = 0;
        for (int i = 2; i < 6; i += 2)
            if (Mathf.Min(f.browning[i], f.browning[i+1]) >
                Mathf.Min(f.browning[best], f.browning[best+1])) best = i;
        return best;
    }

    static float Crust(FoodState f, bool both)
    {
        if (!both) return f.browning.OrderByDescending(x => x).Take(2).Average();
        int pair = BestPair(f);
        return Mathf.Min(f.browning[pair], f.browning[pair+1]);
    }

    static float Dose(FoodState f, SeasoningData seasoning, bool both, int face)
        => both ? f.Level(seasoning, BestPair(f) + face) :
            Enumerable.Range(0, 6).Sum(i => f.Level(seasoning, i));
}
