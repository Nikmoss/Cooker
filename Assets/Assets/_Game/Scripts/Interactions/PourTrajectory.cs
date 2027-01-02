using UnityEngine;

// Geometry only: no liquid is moved by the trajectory or the decorative mesh.
// A positive downward launch and gravity produce one descending intersection.
public static class PourTrajectory
{
    public const float Gravity = 9.81f;
    public const float LaunchSpeed = .30f;

    public static Vector3 Position(Vector3 origin, Vector3 velocity, float seconds) =>
        origin + velocity * seconds + Vector3.down * (.5f * Gravity * seconds * seconds);

    public static bool TryLand(Vector3 origin, Vector3 velocity, float surfaceY,
                               out Vector3 impact, out float seconds)
    {
        impact = origin;
        seconds = 0f;
        float height = origin.y - surfaceY;
        if (height <= .003f || velocity.y > 0f) return false;
        // Stable positive root of height = downSpeed*t + 1/2*g*t².
        float downSpeed = -velocity.y;
        seconds = 2f * height / (downSpeed + Mathf.Sqrt(downSpeed*downSpeed + 2f*Gravity*height));
        if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f || seconds > .7f)
            return false;
        impact = Position(origin,velocity,seconds);
        impact.y = surfaceY;
        return true;
    }
}
