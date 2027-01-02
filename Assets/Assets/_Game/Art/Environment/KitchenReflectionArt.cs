using UnityEngine;
using UnityEngine.Rendering;

// Original, analytic indoor reflection lighting. Unlike a realtime probe this
// does not render the Kitchen six times, so it remains cheap on later tickets.
// The broad window/softbox lobes deliberately match the two scene lights.
// It supplies specular reflections only; food heat, colliders and camera are untouched.
[DisallowMultipleComponent]
public sealed class KitchenReflectionArt : MonoBehaviour
{
    const int Resolution = 64;
    Cubemap reflection;
    Texture previousReflection;
    DefaultReflectionMode previousMode;

    void OnEnable()
    {
        if (reflection) return;
        previousReflection = RenderSettings.customReflectionTexture;
        previousMode = RenderSettings.defaultReflectionMode;

        // Half floats preserve warm, bright highlights. The LDR fallback only
        // affects very old hardware and does not change physical gameplay.
        TextureFormat format = SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf)
            ? TextureFormat.RGBAHalf : TextureFormat.RGBA32;
        reflection = new Cubemap(Resolution, format, true)
        {
            name = "Kitchen indoor softbox reflections",
            hideFlags = HideFlags.DontSave,
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        // Build every mip explicitly: broader, lower-radiance softboxes give
        // rough metals and glazed ceramics soft, energy-bounded highlights.
        for (int mip = 0; mip < reflection.mipmapCount; ++mip)
        {
            int size = Mathf.Max(1, Resolution >> mip);
            var pixels = new Color[size * size];
            float roughness = (float)mip / (reflection.mipmapCount - 1);
            for (int face = 0; face < 6; ++face)
            {
                for (int y = 0; y < size; ++y)
                for (int x = 0; x < size; ++x)
                {
                    float u = 2f * (x + .5f) / size - 1f;
                    float v = 2f * (y + .5f) / size - 1f;
                    pixels[y * size + x] = Radiance(Direction((CubemapFace)face, u, v), roughness);
                }
                reflection.SetPixels(pixels, (CubemapFace)face, mip);
            }
        }
        reflection.Apply(false, true);
        RenderSettings.customReflectionTexture = reflection;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
    }

    void OnDisable()
    {
        if (!reflection) return;
        // The next scene may already have its own reflection; never replace it.
        if (RenderSettings.customReflectionTexture == reflection)
        {
            RenderSettings.customReflectionTexture = previousReflection;
            RenderSettings.defaultReflectionMode = previousMode;
        }
        Destroy(reflection);
        reflection = null;
    }

    static Vector3 Direction(CubemapFace face, float u, float v)
    {
        Vector3 d;
        switch (face)
        {
            case CubemapFace.PositiveX: d = new Vector3(1, v, -u); break;
            case CubemapFace.NegativeX: d = new Vector3(-1, v, u); break;
            case CubemapFace.PositiveY: d = new Vector3(u, 1, -v); break;
            case CubemapFace.NegativeY: d = new Vector3(u, -1, v); break;
            case CubemapFace.PositiveZ: d = new Vector3(u, v, 1); break;
            default:                    d = new Vector3(-u, v, -1); break;
        }
        return d.normalized;
    }

    static Color Radiance(Vector3 d, float roughness)
    {
        // Approximate surrounding dark cabinets, wall and ceiling separately.
        Color floor = new Color(.066f, .059f, .052f);
        Color wall = new Color(.17f, .162f, .15f);
        Color ceiling = new Color(.37f, .338f, .29f);
        Color c = d.y < 0
            ? Color.Lerp(wall, floor, -d.y)
            : Color.Lerp(wall, ceiling, d.y);
        float key = Softbox(d, new Vector3(-.44f, .80f, .40f).normalized, .44f, .20f, roughness);
        float fill = Softbox(d, new Vector3(.43f, .78f, -.46f).normalized, .32f, .23f, roughness);
        c += new Color(2.6f, 2.00f, 1.33f) * key;
        c += new Color(.64f, .76f, .93f) * fill;
        c.a = 1f;
        return c;
    }

    static float Softbox(Vector3 d, Vector3 normal, float width, float height, float roughness)
    {
        float facing = Vector3.Dot(d, normal);
        if (facing <= .001f) return 0f;
        Vector3 right = Vector3.Cross(Vector3.up, normal).normalized;
        Vector3 up = Vector3.Cross(normal, right);
        float u = Mathf.Abs(Vector3.Dot(d, right) / facing);
        float v = Mathf.Abs(Vector3.Dot(d, up) / facing);
        float spread = roughness * .8f;
        float sx = width + spread;
        float sy = height + spread;
        float feather = .05f + .2f * roughness;
        float box = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sx - feather, sx + feather, u))) *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sy - feather, sy + feather, v)));
        return box * width * height / (sx * sy);
    }
}
