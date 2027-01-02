using System;

// Units are metres, grams, and fixed physics seconds.
public static class FoodDropPolicy
{
    public const float MaxFlightSeconds=3f;
    public const float StableSeconds=.12f;
    public const float GroundTolerance=.012f;
    // Use actual held-to-approved height, including the player's full scroll
    // lift and any extra height needed to keep grouped food clear of supports.
    // Reject invalid/out-of-scene requests rather than snapping valid drops.
    public static float Height(float lift)=>float.IsNaN(lift)||float.IsInfinity(lift)||lift<=0f||lift>2.5f
        ?0f:lift;
    public static float MassKg(float grams)=>float.IsNaN(grams)||float.IsInfinity(grams)?.08f:
        Math.Max(.008f,Math.Min(2f,grams/1000f));
    public static bool TouchingAbove(float lowerTop,float upperBottom,float xOverlap,float zOverlap)
        =>upperBottom>=lowerTop-.012f && upperBottom<=lowerTop+.025f && xOverlap>.003f && zOverlap>.003f;
    public static bool Resting(float speed,float gap)=>speed<.035f&&gap>=-.015f&&gap<=GroundTolerance;
    // A slender baton can topple; broad slices and cubes preserve alignment.
    public static bool Slender(float x,float y,float z)
    {
        x=Math.Abs(x);y=Math.Abs(y);z=Math.Abs(z);
        float longest=Math.Max(x,Math.Max(y,z)),shortest=Math.Min(x,Math.Min(y,z));
        float middle=x+y+z-longest-shortest;
        return shortest>.001f&&longest>=middle*1.8f&&longest>=shortest*2f;
    }
    // Only the assigned fryer dock accepts a basket. The small snap aperture
    // is based on the physical radius, never on a generic tabletop support.
    public static bool BasketDockAllowed(float radius,float offset,bool occupied)
        =>!occupied&&radius>0f&&!float.IsInfinity(radius)&&offset>=0f&&offset<=radius*.75f;
    public static float SafeLandingRadius(float plateRadius,float halfDiagonal)
        =>Math.Max(0,plateRadius-halfDiagonal-.014f);
    public static bool NeedsRecovery(float elapsed,float y,float floorY)
        =>float.IsNaN(y)||float.IsInfinity(y)||y<floorY-.35f||elapsed>=MaxFlightSeconds;
}
