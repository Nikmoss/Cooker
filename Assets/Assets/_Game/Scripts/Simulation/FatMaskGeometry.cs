using UnityEngine;

// Spatial distribution in original ingredient-local [0,1] coordinates.
// The shader adds subtle wavy edges/marbling to the same long-side fat cap.
public static class FatMaskGeometry
{
    public const float CapStart = .90f;
    const float CapShare = .80f;
    const float MarblingShare = 1f - CapShare;

    public static float Weight(Vector3 min, Vector3 size)
    {
        float volume = Mathf.Max(0f, size.x) * Mathf.Max(0f, size.y) * Mathf.Max(0f, size.z);
        float capWidth = Mathf.Max(0f, Mathf.Min(1f, min.z + size.z) - Mathf.Max(CapStart, min.z));
        float capVolume = Mathf.Max(0f, size.x) * Mathf.Max(0f, size.y) * capWidth;
        // These integrated weights add exactly when a box is divided.
        return MarblingShare * volume + CapShare * capVolume / (1f - CapStart);
    }

    public static void Slice(Vector3 sourceMin, Vector3 sourceSize, int axis, float from, float to,
                             out Vector3 min, out Vector3 size)
    {
        min = sourceMin;
        size = sourceSize;
        min[axis] += (from + .5f) * sourceSize[axis];
        size[axis] *= Mathf.Max(0f, to - from);
    }

    public static float FaceCoverage(Vector3 min, Vector3 size, int side)
    {
        // A little exposed marbling on any face and the visible layer of cap.
        float cap;
        if (side == 4) cap = min.z + size.z > CapStart + .00001f ? 1f : 0f;
        else if (side == 5) cap = min.z >= CapStart ? 1f : 0f;
        else
        {
            float capWidth = Mathf.Max(0f, Mathf.Min(1f, min.z + size.z) - Mathf.Max(CapStart, min.z));
            cap = size.z > 0f ? Mathf.Clamp01(capWidth / size.z) : 0f;
        }
        return Mathf.Lerp(.025f, 1f, cap);
    }
}
