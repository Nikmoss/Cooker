using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class OilBubbleController : MonoBehaviour
{
    public Pan pan;

    [Header("Bubble Settings")]
    [Min(0f)] public float bubblesWithoutFood = 1.5f;
    [Min(0f)] public float bubblesPerWetSide = 24f; // per 0.01 m² of wet, submerged surface
    public float minimumOilTemperature = 130f;
    [Min(1f)] public float maxBubblesPerSecond = 240f;
    [Min(1)] public int maxLiveBubbles = 400;
    [Min(0.001f)] public float minBubbleSize = 0.009f;
    [Min(0.001f)] public float maxBubbleSize = 0.023f;

    const float ReferenceFaceArea = 0.01f;
    const float PanLocalRadius = 0.46f;
    const float InitialMoisture = 0.3f;

    struct BubbleSource
    {
        public Bounds bounds;
        public float weight;
    }

    private readonly List<BubbleSource> sources = new();
    private readonly System.Random random = new();
    private ParticleSystem particles;
    private float ambientRate, foodRate, ambientDebt, foodDebt;

    public float CurrentEmissionRate => ambientRate + foodRate;
    public float FoodEmissionRate => foodRate;

    void Awake()
    {
        particles = GetComponent<ParticleSystem>();
        if (pan == null) pan = GetComponentInParent<Pan>();

        // The particle material and size/fade-over-lifetime modules are kept.
        // We choose world-space origins directly rather than emitting a large sphere.
        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = Mathf.Max(1, maxLiveBubbles);

        var emission = particles.emission;
        emission.enabled = false;
        emission.rateOverTime = 0f;
        var shape = particles.shape;
        shape.enabled = false;
    }

    void OnEnable()
    {
        if (particles != null) particles.Play(false);
    }

    void OnDisable()
    {
        ambientRate = foodRate = ambientDebt = foodDebt = 0f;
        sources.Clear();
        if (particles != null)
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    void Update()
    {
        if (pan == null || pan.liquid == null || pan.level <= 0f)
        {
            ambientRate = foodRate = ambientDebt = foodDebt = 0f;
            sources.Clear();
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool water = pan.liquid.keepsWet;
        float startTemp = water ? Mathf.Max(minimumOilTemperature, pan.liquid.maxTemp - 10f)
                                : minimumOilTemperature;
        float heat = Mathf.InverseLerp(startTemp, pan.liquid.maxTemp, pan.temperature);
        heat = heat * heat * (3f - 2f * heat); // smooth onset near boiling/frying temperature
        if (heat <= 0f)
        {
            ambientRate = foodRate = ambientDebt = foodDebt = 0f;
            sources.Clear();
            return;
        }

        float totalWeight = CollectWetSources(water);
        float desiredAmbient = Mathf.Min(bubblesWithoutFood * heat, maxBubblesPerSecond);
        float desiredFood = Mathf.Min(totalWeight * bubblesPerWetSide * heat,
                                      Mathf.Max(0f, maxBubblesPerSecond - desiredAmbient));

        float response = 1f - Mathf.Exp(-8f * dt);
        ambientRate = Mathf.Lerp(ambientRate, desiredAmbient, response);
        if (sources.Count == 0) { foodRate = foodDebt = 0f; }
        else foodRate = Mathf.Lerp(foodRate, desiredFood, response);

        // Bound emission even during slow frames and crowded fryers.
        foodRate = Mathf.Min(foodRate, Mathf.Max(0f, maxBubblesPerSecond - ambientRate));
        int available = Mathf.Max(0, maxLiveBubbles - particles.particleCount);
        int frameBudget = Mathf.Min(available, 48);
        int foodCount = TakeEmission(foodRate, dt, ref foodDebt, frameBudget);
        int ambientCount = TakeEmission(ambientRate, dt, ref ambientDebt,
                                        frameBudget - foodCount);

        for (int i = 0; i < foodCount; i++)
            EmitBubble(PointNearFood(ChooseSource(totalWeight)), water);
        for (int i = 0; i < ambientCount; i++)
            EmitBubble(PointInPan(), water);
    }

    float CollectWetSources(bool water)
    {
        sources.Clear();
        float total = 0f;
        foreach (FoodState food in FoodState.All)
        {
            if (food == null || food.data == null || !pan.Contains(food)) continue;
            Vector3 scale = food.transform.lossyScale;
            float weight = 0f;

            for (int side = 0; side < 6; side++)
            {
                if (!pan.Submerged(food, side)) continue;
                float area = side < 2 ? Mathf.Abs(scale.x * scale.z) :
                             side < 4 ? Mathf.Abs(scale.y * scale.z) :
                                        Mathf.Abs(scale.x * scale.y);

                // Cutting changes exposed area, not simply the number of pieces.
                // Oil bubbles drop sharply as the surface dries; a little steam
                // can still escape from a moist core until it approaches boiling.
                float wetSurface = Mathf.Clamp01(food.moisture[side] / InitialMoisture);
                float coreSteam = 0.12f * Mathf.Clamp01(food.data.water) *
                                  Mathf.InverseLerp(100f, 75f, food.core);
                float wet = water ? 0.25f + 0.75f * wetSurface
                                  : 0.88f * wetSurface + coreSteam;
                weight += area / ReferenceFaceArea * wet;
            }

            if (weight <= 0.0001f) continue;
            sources.Add(new BubbleSource
            {
                bounds = food.GetComponent<Renderer>().bounds,
                weight = weight
            });
            total += weight;
        }
        return total;
    }

    static int TakeEmission(float rate, float dt, ref float debt, int budget)
    {
        debt = Mathf.Min(debt + rate * dt, 48f);
        int count = Mathf.Min(Mathf.FloorToInt(debt), Mathf.Max(0, budget));
        // Don't bank bursts while the particle cap is reached.
        debt -= Mathf.Floor(debt);
        return count;
    }

    Bounds ChooseSource(float totalWeight)
    {
        float pick = Next(0f, totalWeight);
        foreach (BubbleSource source in sources)
        {
            pick -= source.weight;
            if (pick <= 0f) return source.bounds;
        }
        return sources[sources.Count - 1].bounds;
    }

    Vector3 PointNearFood(Bounds bounds)
    {
        // Steam escapes at and just outside the projected edges of the food.
        int edge = random.Next(4);
        float gap = Next(0.002f, 0.018f);
        float x = edge == 0 ? bounds.min.x - gap :
                  edge == 1 ? bounds.max.x + gap : Next(bounds.min.x, bounds.max.x);
        float z = edge == 2 ? bounds.min.z - gap :
                  edge == 3 ? bounds.max.z + gap : Next(bounds.min.z, bounds.max.z);

        return ClampToPan(new Vector3(x, pan.LiquidSurfaceY, z));
    }

    Vector3 PointInPan()
    {
        float angle = Next(0f, Mathf.PI * 2f);
        float radius = Mathf.Sqrt(Next(0f, 1f)) * PanLocalRadius;
        Vector3 world = pan.transform.TransformPoint(new Vector3(
            Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        world.y = pan.LiquidSurfaceY;
        return world;
    }

    Vector3 ClampToPan(Vector3 world)
    {
        Vector3 local = pan.transform.InverseTransformPoint(world);
        float distance = new Vector2(local.x, local.z).magnitude;
        if (distance > PanLocalRadius)
        {
            float factor = PanLocalRadius / distance;
            local.x *= factor;
            local.z *= factor;
            world = pan.transform.TransformPoint(local);
        }
        world.y = pan.LiquidSurfaceY;
        return world;
    }

    void EmitBubble(Vector3 position, bool water)
    {
        // Rise from just below the liquid surface and fade shortly after it.
        float size = Next(minBubbleSize, Mathf.Max(minBubbleSize, maxBubbleSize));
        if (water) size *= 1.15f;
        position.y -= Next(0.002f, 0.007f);
        var bubble = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = new Vector3(Next(-0.02f, 0.02f), Next(0.035f, 0.08f), Next(-0.02f, 0.02f)),
            startSize = size,
            startLifetime = Next(0.22f, 0.5f),
            startColor = new Color(1f, 1f, 1f, Next(0.35f, 0.65f)),
            applyShapeToPosition = false
        };
        particles.Emit(bubble, 1);
    }

    float Next(float min, float max) => min + (float)random.NextDouble() * (max - min);
}
