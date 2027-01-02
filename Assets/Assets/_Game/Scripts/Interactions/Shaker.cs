using System.Collections.Generic;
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
    const int GrainLimit = 960;
    const int FlightLimit = 128;
    const float GoldenAngle = 2.39996323f;

    readonly ParticleSystem.Particle[] grainParticles = new ParticleSystem.Particle[GrainLimit];
    AudioSource src;
    Collider body;
    ParticleSystem flight, settled;
    Material grainMaterial, settledMaterial;
    Texture2D grainTexture;
    Mesh grainMesh;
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
        bool pepper = SeasoningVisualState.IsPepper(seasoning);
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
            float variation = Random01();
            // Mostly fine grains, a few larger irregular flakes. Slightly
            // exaggerate a crystal's size so it survives the game camera.
            float size = grainSize * (pepper ? Mathf.Lerp(.32f,.92f,variation*variation) :
                Mathf.Lerp(.43f,1.18f,variation*variation));
            // A sampled visible subset represents the entire gameplay spray; no GameObjects per grain.
            bool show = Random01() < 0.5f;
            if (show) EmitFlight(origin, end, duration, size, angle, variation);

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
            // Preserve the original gameplay RNG call pattern; only the
            // visual sampling threshold changes, never ray dose/compensation.
            if (show && Random01() < .72f && settled)
                SeasoningVisualState.Record(food, seasoning, side,
                    food.transform.InverseTransformPoint(hit.point), size,
                    angle * Mathf.Rad2Deg, variation, Time.time + duration);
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
    void EmitFlight(Vector3 from, Vector3 to, float duration, float size, float angle, float variation)
    {
        if (!flight) return;
        var emit = new ParticleSystem.EmitParams
        {
            position = from,
            velocity = (to - from) / duration,
            startLifetime = duration,
            startSize = size,
            startColor = SeasoningVisualState.IsPepper(seasoning)
                ? Color.Lerp(new Color(.12f,.075f,.045f), new Color(.52f,.36f,.20f), variation)
                : Color.Lerp(new Color(.76f,.72f,.62f),Color.white,variation),
            rotation = angle * Mathf.Rad2Deg
        };
        flight.Emit(emit, 1);
    }

    void LateUpdate()
    {
        if (!settled) return;
        int n = 0;
        // A single batched visual renderer, but the ingredient owns hits.
        // Cut/rotation and the six-side thermal state remain authoritative.
        foreach (var food in FoodState.All)
        {
            if (!food || !food.gameObject.activeInHierarchy) continue;
            var surface = food.GetComponent<SeasoningVisualState>();
            if (surface != null)
                n = surface.AppendParticles(food, seasoning, grainParticles, n, Time.time, Time.deltaTime);
        }
        settled.SetParticles(grainParticles, n);
        VisibleGrainCount = n;
    }

    void CreateVisuals()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (!shader || !shader.isSupported) return;
        bool pepper = SeasoningVisualState.IsPepper(seasoning);
        // Flight particles are small silhouettes; settled grains use 3D
        // geometry and lighting rather than bright screen-facing stickers.
        grainTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        grainTexture.name = "Seasoning grain";
        grainTexture.wrapMode = TextureWrapMode.Clamp;
        grainTexture.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / 8f - 1f);
                float v = Mathf.Abs((y + 0.5f) / 8f - 1f);
                float contour = pepper ? .82f-Mathf.Sqrt(u*u+v*v)+.06f*Mathf.Sin(22f*u+17f*v) :
                    .93f-Mathf.Max(u*.95f+v*.45f,u*.40f+v*.94f);
                float a = Mathf.Clamp01(contour * 10f);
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
        flight = NewSystem("Seasoning spray", FlightLimit, grainMaterial, false);

        // A Resources material keeps the URP Lit particle variant included
        // in standalone players (Shader.Find alone can be stripped).
        Material template = Resources.Load<Material>("CookerArt/SeasoningGrain");
        Shader lit = template ? template.shader : Shader.Find("Universal Render Pipeline/Particles/Lit");
        if (!lit || !lit.isSupported) lit = shader;
        settledMaterial = template && template.shader == lit ? new Material(template) : new Material(lit);
        settledMaterial.name = pepper ? "Cracked pepper fragments" : "Kosher salt flakes";
        settledMaterial.renderQueue = (int)RenderQueue.Geometry;
        settledMaterial.SetColor("_BaseColor",Color.white);
        settledMaterial.SetFloat("_Surface",0f);
        settledMaterial.SetFloat("_Blend",0f);
        settledMaterial.SetFloat("_SrcBlend",(float)BlendMode.One);
        settledMaterial.SetFloat("_DstBlend",(float)BlendMode.Zero);
        settledMaterial.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
        settledMaterial.SetFloat("_DstBlendAlpha",(float)BlendMode.Zero);
        settledMaterial.SetFloat("_ZWrite",1f);
        settledMaterial.SetFloat("_Cull",(float)CullMode.Off);
        settledMaterial.SetFloat("_Smoothness", pepper ? .19f : .52f);
        settledMaterial.SetFloat("_Metallic",0f);
        settledMaterial.SetOverrideTag("RenderType","Opaque");
        settledMaterial.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        grainMesh = BuildGrainMesh(pepper);
        settled = NewSystem("Seasoning on food", GrainLimit, settledMaterial, true);
    }

    ParticleSystem NewSystem(string objectName, int maxParticles, Material material, bool mesh)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        // A grabbable shaker is scaled to its tabletop proxy; particle sizes
        // are authored in meters, independent of that hierarchy scale.
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = maxParticles;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.gravityModifier = 0;
        main.startSize3D = mesh;
        main.startRotation3D = mesh;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = mesh ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
        if (mesh)
        {
            renderer.mesh = grainMesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream> {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV
            });
        }
        ps.Play();
        return ps;
    }

    // Low-poly chipped salt and cracked pepper, generated locally. Duplicate
    // triangle vertices intentionally preserve faceted normals under light.
    static Mesh BuildGrainMesh(bool pepper)
    {
        const int sides = 6;
        var bottom = new Vector3[sides];
        var top = new Vector3[sides];
        float[] radii = { .47f,.39f,.50f,.43f,.36f,.46f };
        float[] heights = { .13f,.24f,.16f,.31f,.20f,.24f };
        for (int i = 0; i < sides; i++)
        {
            float angle = 2f*Mathf.PI*i/sides + (i%2==0?.09f:-.06f);
            float x = Mathf.Cos(angle)*radii[i], z = Mathf.Sin(angle)*radii[i];
            bottom[i] = new Vector3(x*.92f,-.13f,z*.90f);
            top[i] = new Vector3(x*(pepper?.59f:.82f)+.04f,
                                 heights[i]*(pepper?1.50f:.85f),z*(pepper?.65f:.79f)-.025f);
        }
        var vertices = new List<Vector3>(sides*12);
        var tris = new List<int>(sides*12);
        var uv = new List<Vector2>(sides*12);
        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int k = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            tris.Add(k); tris.Add(k+1); tris.Add(k+2);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up);
        }
        Vector3 peak = new Vector3(.045f,pepper?.39f:.255f,-.018f);
        Vector3 basePoint = new Vector3(0,-.17f,0);
        for (int i = 0; i < sides; i++)
        {
            int j = (i+1)%sides;
            Triangle(top[i],peak,top[j]);
            Triangle(bottom[i],top[i],top[j]);
            Triangle(bottom[i],top[j],bottom[j]);
            Triangle(bottom[i],bottom[j],basePoint);
        }
        Mesh mesh = new Mesh { name = pepper ? "Cracked pepper chip" : "Irregular salt crystal" };
        mesh.SetVertices(vertices); mesh.SetTriangles(tris,0);
        mesh.SetUVs(0,uv); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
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
        if (settledMaterial) Destroy(settledMaterial);
        if (grainMesh) Destroy(grainMesh);
    }
}
