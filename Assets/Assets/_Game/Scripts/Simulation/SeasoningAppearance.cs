using UnityEngine;

// Visual-only evolution. Neither salt dissolution nor pepper toasting alters
// the authoritative seasoning dose or the cooking/scoring rules.
public static class SeasoningAppearance
{
    // At room temperature crystals soften slowly; moisture and heat speed
    // dissolution. Salt added to a dry finished crust remains visible longer.
    public static float SaltRemaining(float remaining, float temperature, float moisture, float dt)
    {
        float hot = Mathf.InverseLerp(30f, 105f, temperature);
        float wet = Mathf.Clamp01(moisture);
        float rate = .003f + .025f * wet + hot * (.007f + .095f * wet);
        return remaining * Mathf.Exp(-rate * Mathf.Max(0f, dt));
    }

    // Only actual exposure after deposition toasts a fragment; the food's
    // historical peak temperature must not burn newly applied finishing pepper.
    public static float PepperToast(float toasted, float temperature, float moisture, float dt)
    {
        float heat = Mathf.InverseLerp(75f, 175f, temperature);
        float rate = heat * (.024f + .056f * (1f - Mathf.Clamp01(moisture)));
        return 1f - (1f - toasted) * Mathf.Exp(-rate * Mathf.Max(0f, dt));
    }

    // The sample cap is shared by the food, not independently per type.
    // On a two-seasoning food, reserve at least half the capacity for each
    // kind when demanded, so a saturated salt list cannot starve pepper.
    public static bool EvictOwnType(int incomingTypeCount, int capacity) =>
        incomingTypeCount >= (capacity + 1) / 2;

    // Proxy-local coordinates are stable across movement/shrinkage. The
    // child interval is half-open (except for the far endpoint) so a crystal
    // exactly on the cut plane cannot be duplicated. A fresh cut face has
    // no inherited grains.
    public static bool TryRemapCut(Vector3 point, int side, int axis, float from, float to,
                                  int newFace, out Vector3 remapped)
    {
        remapped = point;
        if (side == newFace || axis < 0 || axis > 2 || to - from < .000001f) return false;
        float coordinate = point[axis];
        if (coordinate < from || (coordinate >= to && to < .499999f) || coordinate > to)
            return false;
        remapped[axis] = Mathf.Clamp((coordinate - from) / (to - from) - .5f, -.5f, .5f);
        return true;
    }
}
