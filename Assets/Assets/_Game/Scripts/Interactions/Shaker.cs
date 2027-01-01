using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[RequireComponent(typeof(Grabbable), typeof(Collider))]
public class Shaker : MonoBehaviour
{
    public SeasoningData seasoning;
    public AudioClip shake;
    [Range(0, 1)] public float volume = 1;

    [Header("Seasoning spray")]
    [SerializeField, Range(0.1f, 0.65f)] float spread = 0.35f;
    [SerializeField, Min(0.1f)] float reach = 0.75f;
    [SerializeField, Range(8, 32)] int raysPerPulse = 24;
    [SerializeField, Range(0.001f, 0.006f)] float grainSize = 0.003f;

    const float Interval = 0.08f;
    const float ReferenceFaceArea = 0.0375f; // the original steak's broad face
    const float MaxAreaCompensation = 8f;
    const int GrainLimit = 640;
    const int FlightLimit = 128;
    const float GoldenAngle = 2.39996323f;

    struct Grain
    {
        public FoodState food;
        public Vector3 localPoint;
        public float size, angle, visibleAt;
    }

    readonly Grain[] grains = new Grain[GrainLimit];
    readonly ParticleSystem.Particle[] grainParticles = new ParticleSystem.Particle[GrainLimit];
    AudioSource src;
    Collider body;
    ParticleSystem flight, settled;
    Material grainMaterial;
    Texture2D grainTexture;
    int nextGrain, grainCount;
    float timer, pulseAngle;
    uint randomState = 0x9E3779B9u;
    bool wasShaking;

    public bool IsShaking { get; private set; }
    public int VisibleGrainCount { get; private set; }
    public int FlyingGrainCount => flight ? flight.particleCount : 0;

    void Start()
    {
        body = GetComponent<Collider>();
        src = gameObject.AddComponent<AudioSource>();
        src.clip = shake;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0.2f;
        CreateVisuals();
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        IsShaking = seasoning && body && !body.enabled && keyboard != null && keyboard.spaceKey.isPressed;
        src.volume = volume;
        if (!IsShaking)
        {
            if (src.isPlaying) src.Stop();
            timer = 0f;
            wasShaking = false;
            return;
        }

        if (shake && !src.isPlaying) src.Play();
        // Begin immediately; after that, fixed pulses make amount independent of frame rate.
        if (!wasShaking) { timer = Interval; wasShaking = true; }
        else timer += Time.deltaTime;

        if (timer < Interval) return;
        Physics.SyncTransforms();
        int pulses = 0;
        while (timer >= Interval && pulses++ < 4)
        {
            Spray();
            timer -= Interval;
        }
        // A paused or very slow frame should not dump a backlog of seasoning.
        timer = Mathf.Min(timer, Interval);
    }

    void Spray()
    {
        int count = Mathf.Clamp(raysPerPulse, 8, 32);
        float perRay = Mathf.Max(0, seasoning.strength) * Interval / count;
        Vector3 position = transform.position;
        // A rotated, evenly distributed disc samples the spray cone without large random clumps.
        pulseAngle = Random01() * 2f * Mathf.PI;
        src.pitch = 1f + Mathf.Sin(pulseAngle) * 0.05f;
        for (int i = 0; i < count; i++)
        {
            float jitter = Random01();
            float radius = Mathf.Sqrt((i + jitter) / count);
            float angle = pulseAngle + i * GoldenAngle + (Random01() - 0.5f) * 0.60f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
            Vector3 origin = position + radial * 0.012f;
            Vector3 direction = (Vector3.down + radial * spread).normalized;
            bool hitSomething = Physics.Raycast(origin, direction, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 end = hitSomething ? hit.point : origin + direction * reach;
            float duration = Mathf.Clamp(Vector3.Distance(origin, end) / 1.8f, 0.04f, 0.32f);
            float size = grainSize * Mathf.Lerp(0.75f, 1.3f, Random01());
            // A sampled visible subset represents the entire gameplay spray; no GameObjects per grain.
            bool show = Random01() < 0.5f;
            if (show) EmitFlight(origin, end, duration, size, angle);

            if (!hitSomething || !hit.collider.TryGetComponent(out FoodState food)) continue;
            Vector3 normal = food.transform.InverseTransformDirection(hit.normal);
            int side = 0;
            for (int j = 1; j < FoodState.Sides.Length; j++)
                if (Vector3.Dot(normal, FoodState.Sides[j]) > Vector3.Dot(normal, FoodState.Sides[side])) side = j;

            Vector3 scale = food.transform.lossyScale;
            float xy = Mathf.Abs(scale.x * scale.y), xz = Mathf.Abs(scale.x * scale.z), yz = Mathf.Abs(scale.y * scale.z);
            float area = side < 2 ? xz : side < 4 ? yz : xy;
            float compensation = Mathf.Clamp(Mathf.Pow(ReferenceFaceArea / Mathf.Max(0.0001f, area), 0.65f), 0.25f, MaxAreaCompensation);
            food.AddSeasoning(seasoning, perRay * compensation, side);
            if (show && Random01() < 0.5f && settled)
            {
                grains[nextGrain] = new Grain
                {
                    food = food,
                    localPoint = food.transform.InverseTransformPoint(hit.point + hit.normal * (size * 0.65f)),
                    size = size,
                    angle = angle * Mathf.Rad2Deg,
                    visibleAt = Time.time + duration
                };
                nextGrain = (nextGrain + 1) % GrainLimit;
                grainCount = Mathf.Min(grainCount + 1, GrainLimit);
            }
        }
    }

    // Local PRNG keeps spray feedback independent of the global gameplay random stream.
    float Random01()
    {
        randomState ^= randomState << 13;
        randomState ^= randomState >> 17;
        randomState ^= randomState << 5;
        return (randomState & 0x00FFFFFFu) / 16777216f;
    }
    void EmitFlight(Vector3 from, Vector3 to, float duration, float size, float angle)
    {
        if (!flight) return;
        var emit = new ParticleSystem.EmitParams
        {
            position = from,
            velocity = (to - from) / duration,
            startLifetime = duration,
            startSize = size,
            startColor = seasoning.color,
            rotation = angle * Mathf.Rad2Deg
        };
        flight.Emit(emit, 1);
    }

    void LateUpdate()
    {
        if (!settled) return;
        int n = 0;
        for (int i = 0; i < grainCount; i++)
        {
            Grain g = grains[i];
            if (!g.food || !g.food.gameObject.activeInHierarchy || g.visibleAt > Time.time) continue;
            grainParticles[n++] = new ParticleSystem.Particle
            {
                position = g.food.transform.TransformPoint(g.localPoint),
                startLifetime = 2f,
                remainingLifetime = 2f,
                startSize = g.size,
                startColor = seasoning ? seasoning.color : Color.white,
                rotation = g.angle
            };
        }
        settled.SetParticles(grainParticles, n);
        VisibleGrainCount = n;
    }

    void CreateVisuals()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (!shader || !shader.isSupported) return;
        // A tiny procedurally generated, softly antialiased crystal silhouette.
        grainTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        grainTexture.name = "Seasoning grain";
        grainTexture.wrapMode = TextureWrapMode.Clamp;
        grainTexture.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / 8f - 1f);
                float v = Mathf.Abs((y + 0.5f) / 8f - 1f);
                float a = Mathf.Clamp01((0.94f - u - v * 0.85f) * 10f);
                grainTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        grainTexture.Apply(false, true);
        grainMaterial = new Material(shader) { name = "Seasoning grains", renderQueue = (int)RenderQueue.Transparent };
        grainMaterial.SetTexture("_BaseMap", grainTexture);
        grainMaterial.SetColor("_BaseColor", Color.white);
        grainMaterial.SetFloat("_Surface", 1f);
        grainMaterial.SetFloat("_Blend", 0f);
        grainMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        grainMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        grainMaterial.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        grainMaterial.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        grainMaterial.SetFloat("_ZWrite", 0f);
        grainMaterial.SetFloat("_Cull", (float)CullMode.Off);
        grainMaterial.SetOverrideTag("RenderType", "Transparent");
        grainMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        flight = NewSystem("Seasoning spray", FlightLimit);
        settled = NewSystem("Seasoning on food", GrainLimit);
    }

    ParticleSystem NewSystem(string objectName, int maxParticles)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.gravityModifier = 0;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = grainMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Play();
        return ps;
    }

    void OnDisable()
    {
        IsShaking = false;
        wasShaking = false;
        timer = 0f;
        if (src) src.Stop();
        if (flight) flight.Clear();
    }

    void OnDestroy()
    {
        if (grainMaterial) Destroy(grainMaterial);
        if (grainTexture) Destroy(grainTexture);
    }
}
