using System;
using System.Collections.Generic;

// Independent game-tuning axes; heat here means chili pungency, never degrees C.
public enum TasteAxis { Sweet, Sour, Salty, Bitter, Umami, ChiliHeat, Richness }

// Additive flavor load (not percentages). One unit of load per gram gives
// intensity 50 on that axis. Use the same unit for authored ingredient
// coefficients, retained seasoning doses, and real compositional mixtures.
public readonly struct TasteLoad
{
    public readonly double Sweet, Sour, Salty, Bitter, Umami, ChiliHeat, Richness;
    public TasteLoad(double sweet = 0, double sour = 0, double salty = 0,
        double bitter = 0, double umami = 0, double chiliHeat = 0, double richness = 0)
    {
        Sweet = Nonnegative(sweet); Sour = Nonnegative(sour); Salty = Nonnegative(salty);
        Bitter = Nonnegative(bitter); Umami = Nonnegative(umami);
        ChiliHeat = Nonnegative(chiliHeat); Richness = Nonnegative(richness);
    }

    internal static double Nonnegative(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), "Expected a finite nonnegative value.");
        return value;
    }

    public double this[TasteAxis axis]
    {
        get
        {
            switch (axis)
            {
                case TasteAxis.Sweet: return Sweet;
                case TasteAxis.Sour: return Sour;
                case TasteAxis.Salty: return Salty;
                case TasteAxis.Bitter: return Bitter;
                case TasteAxis.Umami: return Umami;
                case TasteAxis.ChiliHeat: return ChiliHeat;
                case TasteAxis.Richness: return Richness;
                default: throw new ArgumentOutOfRangeException(nameof(axis));
            }
        }
    }

    public TasteLoad Scale(double factor)
    {
        Nonnegative(factor);
        return new TasteLoad(Sweet * factor, Sour * factor, Salty * factor, Bitter * factor,
            Umami * factor, ChiliHeat * factor, Richness * factor);
    }

    public static TasteLoad operator +(TasteLoad a, TasteLoad b) =>
        new TasteLoad(a.Sweet + b.Sweet, a.Sour + b.Sour, a.Salty + b.Salty, a.Bitter + b.Bitter,
            a.Umami + b.Umami, a.ChiliHeat + b.ChiliHeat, a.Richness + b.Richness);

    // Independent savory browning and burnt bitterness. Both inputs are
    // normalized historical exposure, NOT live serving temperatures.
    public static TasteLoad Cooking(double grams, double browned, double burnt, double savoryPotential)
    {
        Nonnegative(grams);
        return new TasteLoad(bitter: 4 * Unit(burnt) * grams,
            umami: .65 * Unit(browned) * Unit(savoryPotential) * grams);
    }

    internal static double Unit(double value) => Math.Min(1, Nonnegative(value));
}

// A physically distinct edible portion (a bite/cut, sauce serving, or food
// with its own retained coating). Use mass only once, not again per face.
public readonly struct TastePortion
{
    public readonly double Grams;
    public readonly TasteLoad Load;
    public TastePortion(double grams, TasteLoad load)
    {
        Grams = TasteLoad.Nonnegative(grams);
        if (grams == 0)
        {
            foreach (TasteAxis axis in TasteModel.Axes)
                if (load[axis] != 0) throw new ArgumentException("Flavor without edible mass.");
        }
        Load = load;
    }

    public TastePortion Fraction(double share)
    {
        if (share < 0 || share > 1 || double.IsNaN(share)) throw new ArgumentOutOfRangeException(nameof(share));
        return new TastePortion(Grams * share, Load.Scale(share));
    }

    public TastePortion Combine(TastePortion other) =>
        new TastePortion(Grams + other.Grams, Load + other.Load);

    public double Intensity(TasteAxis axis) => TasteModel.Intensity(Load[axis], Grams);
}

public readonly struct TasteTarget
{
    public readonly TasteAxis Axis;
    public readonly double Min, Max, MinimumCoverage;
    // Coverage is optional mass fraction of individual portions that must
    // also meet the range, to express "all bites mild" vs plate-wide taste.
    public TasteTarget(TasteAxis axis, double min, double max, double minimumCoverage = 0)
    {
        if (!Enum.IsDefined(typeof(TasteAxis), axis)) throw new ArgumentOutOfRangeException(nameof(axis));
        if (TasteLoad.Nonnegative(min) > 100 || TasteLoad.Nonnegative(max) > 100 || min > max)
            throw new ArgumentOutOfRangeException(nameof(min), "Use ordered 0..100 intensity bounds.");
        if (TasteLoad.Nonnegative(minimumCoverage) > 1)
            throw new ArgumentOutOfRangeException(nameof(minimumCoverage));
        Axis = axis; Min = min; Max = max; MinimumCoverage = minimumCoverage;
    }

    public bool Contains(double intensity) => intensity >= Min && intensity <= Max;
}

public enum TasteMiss { None, TooLow, TooHigh, Uneven, NoFood }

public readonly struct TasteAxisResult
{
    public readonly TasteTarget Target;
    public readonly double Intensity, InRangeMassFraction, LowestPortion, HighestPortion, Score;
    public readonly TasteMiss Miss;
    public bool Passed => Miss == TasteMiss.None;
    internal TasteAxisResult(TasteTarget target, double intensity, double coverage, double lowest,
        double highest, double score, TasteMiss miss)
    {
        Target = target; Intensity = intensity; InRangeMassFraction = coverage;
        LowestPortion = lowest; HighestPortion = highest; Score = score; Miss = miss;
    }
}

public sealed class TasteAssessment
{
    public readonly TastePortion Plate;
    public readonly IReadOnlyList<TasteAxisResult> Results;
    public bool HasFood => Plate.Grams > 0;
    public bool Applicable => Results.Count > 0;
    // No target: legacy scoring should bypass the taste component entirely.
    public bool Passed { get; }
    public double Score { get; }
    internal TasteAssessment(TastePortion plate, TasteAxisResult[] results)
    {
        Plate = plate; Results = Array.AsReadOnly(results);
        bool pass = HasFood; double total = 0;
        foreach (var result in results) { pass &= result.Passed; total += result.Score; }
        Passed = pass;
        Score = !HasFood ? 0 : results.Length == 0 ? 100 : total / results.Length;
    }
}

public static class TasteModel
{
    static readonly TasteAxis[] axes = (TasteAxis[])Enum.GetValues(typeof(TasteAxis));
    public static readonly IReadOnlyList<TasteAxis> Axes = Array.AsReadOnly(axes);

    public static double Intensity(double load, double grams)
    {
        TasteLoad.Nonnegative(load); TasteLoad.Nonnegative(grams);
        if (grams == 0 || load == 0) return 0;
        // Ratio form avoids overflow for large but valid finite inputs.
        return 100 / (1 + grams / load);
    }

    public static TasteAssessment Assess(IReadOnlyList<TastePortion> portions, IReadOnlyList<TasteTarget> targets)
    {
        if (portions == null) throw new ArgumentNullException(nameof(portions));
        if (targets == null) throw new ArgumentNullException(nameof(targets));
        TastePortion plate = default;
        foreach (var portion in portions) plate = plate.Combine(portion);
        var results = new TasteAxisResult[targets.Count];
        var seen = new HashSet<TasteAxis>();
        for (int i = 0; i < targets.Count; i++)
        {
            TasteTarget t = targets[i];
            if (!seen.Add(t.Axis)) throw new ArgumentException("One target per axis.", nameof(targets));
            if (plate.Grams == 0)
            {
                results[i] = new TasteAxisResult(t, 0, 0, 0, 0, 0, TasteMiss.NoFood);
                continue;
            }

            double intensity = plate.Intensity(t.Axis), inRange = 0, low = 100, high = 0;
            foreach (var p in portions)
            {
                if (p.Grams <= 0) continue;
                double v = p.Intensity(t.Axis);
                low = Math.Min(low, v); high = Math.Max(high, v);
                if (t.Contains(v)) inRange += p.Grams;
            }
            double coverage = Math.Min(1, inRange / plate.Grams);
            TasteMiss miss = intensity < t.Min ? TasteMiss.TooLow :
                intensity > t.Max ? TasteMiss.TooHigh :
                coverage + 1e-10 < t.MinimumCoverage ? TasteMiss.Uneven : TasteMiss.None;
            double distance = intensity < t.Min ? t.Min - intensity : Math.Max(0, intensity - t.Max);
            // 50 intensity points outside the range gives zero axis score.
            // Coverage shortfall multiplies, rather than replacing, the plate score.
            double score = Math.Max(0, 100 - 2 * distance);
            if (t.MinimumCoverage > 0) score *= Math.Min(1, coverage / t.MinimumCoverage);
            results[i] = new TasteAxisResult(t, intensity, coverage, low, high, score, miss);
        }
        return new TasteAssessment(plate, results);
    }

    public static string Describe(TasteAxisResult result)
    {
        string axis = result.Target.Axis == TasteAxis.ChiliHeat ? "chili heat" :
            result.Target.Axis.ToString().ToLowerInvariant();
        switch (result.Miss)
        {
            case TasteMiss.None: return axis + ": just right";
            case TasteMiss.NoFood: return axis + ": nothing to taste";
            case TasteMiss.Uneven: return axis + ": uneven across the plate";
            case TasteMiss.TooLow: return result.Target.Axis == TasteAxis.ChiliHeat ? "not spicy enough" : "not enough " + axis;
            case TasteMiss.TooHigh: return result.Target.Axis == TasteAxis.ChiliHeat ? "too spicy" : "too much " + axis;
            default: throw new ArgumentOutOfRangeException();
        }
    }
}

// Read-only adapter for the existing real MixBatch ledger. Values are initial
// GAME calibration per gram, not measured food chemistry. Authored overrides
// can replace this function without changing the model or physical transfer.
public static class TasteMix
{
    // Initial hot chili powder coefficient; calibrate to the actual in-game dose.
    public static TasteLoad ChiliPerGram => new TasteLoad(chiliHeat: 320);

    public static TasteLoad PerGram(MixIngredient ingredient)
    {
        switch (ingredient)
        {
            case MixIngredient.Flour: return new TasteLoad(sweet: .035);
            case MixIngredient.Sugar: return new TasteLoad(sweet: 12.5);
            case MixIngredient.Milk: return new TasteLoad(sweet: .32, umami: .10, richness: .38);
            case MixIngredient.Acid: return new TasteLoad(sour: 8.5);
            case MixIngredient.Water: case MixIngredient.SolubleSolids: return default;
            case MixIngredient.Oil: return new TasteLoad(richness: 6);
            case MixIngredient.Butter: return new TasteLoad(umami: .25, richness: 6.5);
            case MixIngredient.White: return new TasteLoad(umami: .16);
            case MixIngredient.Yolk: return new TasteLoad(umami: .65, richness: 2);
            case MixIngredient.RenderedFat: return new TasteLoad(umami: .25, richness: 6);
            case MixIngredient.Crumbs: return new TasteLoad(sweet: .08, umami: .12);
            case MixIngredient.Salt: return new TasteLoad(salty: 100);
            // Pepper can add peppery bitterness but is not a chili dose.
            case MixIngredient.Pepper: return new TasteLoad(bitter: 9);
            case MixIngredient.Chili: return ChiliPerGram;
            default: throw new ArgumentOutOfRangeException(nameof(ingredient), "Supply a flavor coefficient for new ingredients.");
        }
    }

    public static TastePortion Snapshot(MixBatch batch, Func<MixIngredient, TasteLoad> coefficients = null)
    {
        if (batch == null) throw new ArgumentNullException(nameof(batch));
        if (batch.Mass <= 0) return default;
        coefficients = coefficients ?? PerGram;
        TasteLoad load = default;
        foreach (MixIngredient ingredient in Enum.GetValues(typeof(MixIngredient)))
        {
            double grams = batch.RetainedTasteBasis(ingredient);
            if (grams > 0) load += coefficients(ingredient).Scale(grams);
        }
        load+=batch.ExtraFlavor.Total;
        double browning = batch.CookBrowning;
        double savoryPotential = Math.Min(1, (batch[MixIngredient.White] + batch[MixIngredient.Yolk] +
            batch[MixIngredient.Flour] + batch[MixIngredient.Milk] + batch[MixIngredient.Crumbs]+batch[MixIngredient.SolubleSolids]) / batch.Mass);
        load += TasteLoad.Cooking(batch.Mass, Math.Min(1, browning), Math.Max(0, (browning - 1) / .6), savoryPotential);
        return new TastePortion(batch.Mass, load);
    }
}
