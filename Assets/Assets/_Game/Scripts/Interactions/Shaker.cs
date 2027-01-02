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
    [SerializeField,Min(0f)] float remainingGrams=100f;
    [SerializeField] SeasoningFlowMode flowMode=SeasoningFlowMode.Normal;
    public SeasoningFlowMode FlowMode=>flowMode;
    public float NominalGramsPerSecond=>seasoning?
        SeasoningFlowPolicy.NominalGramsPerSecond(seasoning.strength,GramsPerDose,flowMode):0f;
    public float ShakeAcceptedGrams {get;private set;}
    public const float GramsPerDose=SeasoningData.GramsPerDose;
    public float RemainingGrams=>remainingGrams;
    public float LastVesselAccepted {get;private set;}
    public float LastFoodAccepted {get;private set;}
    readonly Dictionary<Component,(float grams,Vector3 impact)> vesselHits=new();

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

    readonly SeasoningVisualState.Grain[] grains = new SeasoningVisualState.Grain[GrainLimit];
    const int VerticesPerGrain = 72;
    readonly List<Vector3> batchVertices = new(GrainLimit * VerticesPerGrain);
    readonly List<Vector3> batchNormals = new(GrainLimit * VerticesPerGrain);
    readonly List<Color32> batchColors = new(GrainLimit * VerticesPerGrain);
    readonly List<int> batchTriangles = new(GrainLimit * VerticesPerGrain);
    AudioSource src;
    Collider body;
    Grabbable grabbable;
    GrabController grab;
    ParticleSystem flight;
    GameObject settledObject;
    MeshRenderer settledRenderer;
    Mesh settledMesh;
    Material grainMaterial, settledMaterial;
    Texture2D grainTexture;
    GrainFace[] faces;
    struct GrainFace
    {
        public Vector3 a, b, c, normal;
    }
    float timer, pulseAngle;
    uint randomState = 0x9E3779B9u;
    bool wasShaking;

    public bool IsShaking { get; private set; }
    public int VisibleGrainCount { get; private set; }
    public int FlyingGrainCount => flight ? flight.particleCount : 0;
    public Mesh SettledGrainMesh => settledMesh;

    // Used by finite supplies created on the real countertop.
    public void Configure(SeasoningData data,float stock,AudioClip clip)
    {
        seasoning=data;remainingGrams=Mathf.Max(0f,stock);shake=clip;volume=.3f;flowMode=SeasoningFlowMode.Normal;
    }

    void Start()
    {
        body = GetComponent<Collider>();
        grabbable=GetComponent<Grabbable>();
        grab=FindAnyObjectByType<GrabController>();
        src = gameObject.AddComponent<AudioSource>();
        src.clip = shake;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0.2f;
        CreateVisuals();
    }

    bool HasHeldControls()
    {
        if(!grab)grab=FindAnyObjectByType<GrabController>();
        return grab&&grab.InputActive&&grab.HoldsSingle(grabbable)&&body&&!body.enabled;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        LastVesselAccepted=0f;LastFoodAccepted=0f;
        // The number keys apply only to the actual held shaker; they do not
        // change cursor sensitivity, object height, cutting, or other tools.
        if(keyboard!=null&&HasHeldControls())
            flowMode=SeasoningFlowPolicy.Select(flowMode,
                keyboard.digit1Key.isPressed||keyboard.numpad1Key.isPressed,
                keyboard.digit2Key.isPressed||keyboard.numpad2Key.isPressed,
                keyboard.digit3Key.isPressed||keyboard.numpad3Key.isPressed);
        IsShaking = seasoning && seasoning.ValidFlavor && body && !body.enabled && keyboard != null && keyboard.spaceKey.isPressed&&remainingGrams>.001f;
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
        if (!wasShaking) { timer = Interval; wasShaking = true; ShakeAcceptedGrams=0f; }
        else timer += Time.deltaTime;

        if (timer < Interval) return;
        Physics.SyncTransforms();
        int pulses = 0;
        while (timer >= Interval && pulses++ < 4)
        {
            Spray();
            timer -= Interval;
        }
        ShakeAcceptedGrams+=LastFoodAccepted+LastVesselAccepted;
        // A paused or very slow frame should not dump a backlog of seasoning.
        timer = Mathf.Min(timer, Interval);
    }

    void Spray()
    {
        int count = Mathf.Clamp(raysPerPulse, 8, 32);
        float perRay=SeasoningFlowPolicy.DosePerRay(seasoning.strength,Interval,count,flowMode);
        Vector3 position = transform.position;
        vesselHits.Clear();
        bool pepper = SeasoningVisualState.IsPepper(seasoning),chili=SeasoningVisualState.IsChili(seasoning);
        // A rotated, evenly distributed disc samples the spray cone without large random clumps.
        pulseAngle = Random01() * 2f * Mathf.PI;
        src.pitch = SeasoningFlowPolicy.Pitch(flowMode) + Mathf.Sin(pulseAngle) * 0.05f;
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
            float size = grainSize * (chili ? Mathf.Lerp(.28f,.86f,variation*variation) : pepper ? Mathf.Lerp(.32f,.92f,variation*variation) :
                Mathf.Lerp(.43f,1.18f,variation*variation));
            // A sampled visible subset represents the entire gameplay spray; no GameObjects per grain.
            float visualSample=Random01();
            bool normalSample=visualSample<.5f;
            bool show=visualSample<SeasoningFlowPolicy.VisibleSampleChance(flowMode);
            if (show) EmitFlight(origin, end, duration, size, angle, variation);

            if(!hitSomething)continue;
            if(!hit.collider.TryGetComponent(out FoodState food))
            {
                // In an open vessel, actual landed grains become measured
                // components of that composition, instead of disappearing.
                Component owner=hit.collider.GetComponent<Pan>();
                if(!owner&&hit.collider.GetComponentInParent<FryerBasket>() is FryerBasket basket&&basket.Docked)owner=basket.Fryer;
                if(!owner)owner=hit.collider.GetComponent<MixBowl>();
                if(!owner)owner=hit.collider.GetComponent<EggBowl>();
                if(!owner)owner=hit.collider.GetComponent<BreadingTray>();
                if(!owner)owner=hit.collider.GetComponent<MixJar>();
                if(!owner)owner=hit.collider.GetComponent<LiquidPourer>();
                if(!owner)owner=hit.collider.GetComponent<VesselCup>();
                if(!owner)owner=hit.collider.GetComponentInParent<OvenTray>();
                if(owner)
                {
                    var receiver=new VesselReceiver(owner);
                    if(receiver.CanReceiveAt(origin))
                    {
                        vesselHits.TryGetValue(owner,out var old);
                        vesselHits[owner]=(old.grams+perRay*GramsPerDose,hit.point);
                    }
                }
                continue;
            }
            if (!food.allowSeasoning) continue;
            Vector3 normal = food.transform.InverseTransformDirection(hit.normal);
            int side = 0;
            for (int j = 1; j < FoodState.Sides.Length; j++)
                if (Vector3.Dot(normal, FoodState.Sides[j]) > Vector3.Dot(normal, FoodState.Sides[side])) side = j;

            Vector3 scale = food.transform.lossyScale;
            float xy = Mathf.Abs(scale.x * scale.y), xz = Mathf.Abs(scale.x * scale.z), yz = Mathf.Abs(scale.y * scale.z);
            float area = side < 2 ? xz : side < 4 ? yz : xy;
            float compensation = Mathf.Clamp(Mathf.Pow(ReferenceFaceArea / Mathf.Max(0.0001f, area), 0.65f), 0.25f, MaxAreaCompensation);
            float dose=Mathf.Min(perRay*compensation,remainingGrams/GramsPerDose);
            if(dose<=0f)continue;
            food.AddSeasoning(seasoning,dose,side);
            remainingGrams=Mathf.Max(0f,remainingGrams-dose*GramsPerDose);
            LastFoodAccepted+=dose*GramsPerDose;
            // Preserve the original conditional RNG consumption in all modes,
            // so changing visual density does not change subsequent ray aims.
            // Extra coarse-flow samples use the existing independent variation.
            float settleSample=normalSample?Random01():variation;
            if (show && settleSample < .72f && settledRenderer && !food.customCooking)
                SeasoningVisualState.Record(food, seasoning, side,
                    food.transform.InverseTransformPoint(hit.point), size,
                    angle * Mathf.Rad2Deg, variation, Time.time + duration);
        }
        foreach(var entry in vesselHits)
        {
            float grams=Mathf.Min(remainingGrams,entry.Value.grams);
            if(grams<=.001f)continue;
            var payload=new MixBatch();
            payload.Add(seasoning.FlavorIngredient,grams);
            var receiver=new VesselReceiver(entry.Key);
            Vector3 impact=entry.Value.impact;impact.y=Mathf.Max(impact.y,receiver.SurfaceY(impact));
            float accepted=receiver.Accept(payload,grams,impact);
            remainingGrams=Mathf.Max(0f,remainingGrams-accepted);LastVesselAccepted+=accepted;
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
            startColor = SeasoningVisualState.IsChili(seasoning)
                ? Color.Lerp(new Color(.50f,.055f,.012f),new Color(.98f,.30f,.045f),variation)
                : SeasoningVisualState.IsPepper(seasoning)
                ? Color.Lerp(new Color(.12f,.075f,.045f), new Color(.52f,.36f,.20f), variation)
                : Color.Lerp(new Color(.76f,.72f,.62f),Color.white,variation),
            rotation = angle * Mathf.Rad2Deg
        };
        flight.Emit(emit, 1);
    }

    void LateUpdate()
    {
        if (!settledRenderer) return;
        int n = 0;
        // A single batched visual renderer, but the ingredient owns hits.
        // Cut/rotation and the six-side thermal state remain authoritative.
        foreach (var food in FoodState.All)
        {
            if (!food || !food.gameObject.activeInHierarchy) continue;
            var surface = food.GetComponent<SeasoningVisualState>();
            if (surface != null)
                n = surface.AppendGrains(food, seasoning, grains, n, Time.time, Time.deltaTime);
        }
        VisibleGrainCount = n;
        BuildSettledBatch(n);
    }

    void CreateVisuals()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (!shader || !shader.isSupported) return;
        bool pepper = SeasoningVisualState.IsPepper(seasoning), chili=SeasoningVisualState.IsChili(seasoning);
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
                float contour = chili ? .81f-Mathf.Sqrt(.80f*u*u+1.25f*v*v)+.08f*Mathf.Sin(22f*u+17f*v) : pepper ? .82f-Mathf.Sqrt(u*u+v*v)+.06f*Mathf.Sin(22f*u+17f*v) :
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
        flight = NewFlightSystem();

        // A Resources material keeps the regular-mesh shader in standalone
        // players. Settled geometry has explicit world-space vertices: no
        // particle stream, per-particle 3D rotation or scaled shaker parent.
        Material template = Resources.Load<Material>("CookerArt/SeasoningGrain");
        Shader lit = template ? template.shader : Shader.Find("Cooker/SeasoningSurface");
        if (!lit || !lit.isSupported) return;
        settledMaterial = template ? new Material(template) : new Material(lit);
        settledMaterial.name = chili ? "Red chili powder flakes" : pepper ? "Cracked pepper fragments" : "Kosher salt flakes";
        settledMaterial.SetColor("_BaseColor",Color.white);
        settledMaterial.SetFloat("_Smoothness", chili ? .16f : pepper ? .19f : .52f);
        faces = BuildGrainFaces(pepper||chili);

        settledObject = new GameObject("Seasoning on food (" + seasoning.name + ")");
        settledMesh = new Mesh { name = seasoning.name + " world grains",
            indexFormat = IndexFormat.UInt32 };
        settledMesh.MarkDynamic();
        settledObject.AddComponent<MeshFilter>().sharedMesh = settledMesh;
        settledRenderer = settledObject.AddComponent<MeshRenderer>();
        settledRenderer.sharedMaterial = settledMaterial;
        settledRenderer.shadowCastingMode = ShadowCastingMode.Off;
        settledRenderer.receiveShadows = true;
        settledRenderer.enabled = false;
    }

    ParticleSystem NewFlightSystem()
    {
        GameObject go = new GameObject("Seasoning spray");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = FlightLimit;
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

    void BuildSettledBatch(int count)
    {
        settledRenderer.enabled = count > 0;
        if (count == 0)
        {
            if (settledMesh.vertexCount > 0) settledMesh.Clear();
            return;
        }
        batchVertices.Clear();
        batchNormals.Clear();
        batchColors.Clear();
        batchTriangles.Clear();
        Vector3 min = grains[0].position, max = min;
        for (int i = 0; i < count; i++)
        {
            var g = grains[i];
            var inv = new Vector3(1f / Mathf.Max(.000001f,g.size.x),
                                  1f / Mathf.Max(.000001f,g.size.y),
                                  1f / Mathf.Max(.000001f,g.size.z));
            Color32 color = g.color;
            float radius = Mathf.Max(g.size.x, Mathf.Max(g.size.y,g.size.z));
            min = Vector3.Min(min,g.position-Vector3.one*radius);
            max = Vector3.Max(max,g.position+Vector3.one*radius);
            foreach (var f in faces)
            {
                int index = batchVertices.Count;
                batchVertices.Add(g.position + g.rotation * Vector3.Scale(f.a,g.size));
                batchVertices.Add(g.position + g.rotation * Vector3.Scale(f.b,g.size));
                batchVertices.Add(g.position + g.rotation * Vector3.Scale(f.c,g.size));
                // Transform the template's unit normal by inverse scale;
                // do not normalize the cross product of millimetre edges,
                // which is below Unity's normalizing epsilon.
                Vector3 normal = (g.rotation * Vector3.Scale(f.normal,inv)).normalized;
                for (int j=0; j<3; j++)
                {
                    batchNormals.Add(normal);
                    batchColors.Add(color);
                    batchTriangles.Add(index+j);
                }
            }
        }
        settledMesh.Clear();
        settledMesh.SetVertices(batchVertices);
        settledMesh.SetNormals(batchNormals);
        settledMesh.SetColors(batchColors);
        settledMesh.SetTriangles(batchTriangles,0,false);
        settledMesh.bounds = new Bounds((min+max)*.5f,max-min);
    }

    // Low-poly chipped salt and cracked pepper, generated locally. Duplicate
    // triangle vertices intentionally preserve faceted normals under light.
    static GrainFace[] BuildGrainFaces(bool pepper)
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
        var result = new List<GrainFace>(sides*4);
        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            result.Add(new GrainFace { a = a, b = b, c = c,
                normal = Vector3.Cross(b-a,c-a).normalized });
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
        return result.ToArray();
    }

    void OnGUI()
    {
        if(!seasoning)return;
        if(HasHeldControls())
        {
            // A stable screen-space hint, not a menu requiring the cursor to
            // unlock. Actual accepted grams remain visible after key release.
            float y=Screen.height-(CookerGameFlow.Demo!=null?204f:120f);
            GUI.Box(new Rect(10f,y,350f,76f),"");
            GUI.Label(new Rect(18f,y+2f,334f,23f),
                $"{seasoning.name}  ·  {SeasoningFlowPolicy.Label(flowMode)}  (~{NominalGramsPerSecond:0.00}g/s)");
            GUI.Label(new Rect(18f,y+23f,334f,23f),"SPACE shake  |  1 Fine · 2 Normal · 3 Coarse");
            GUI.Label(new Rect(18f,y+45f,334f,23f),
                $"Stock {remainingGrams:0.00}g  |  {(IsShaking?"Delivered":"Last shake")} {ShakeAcceptedGrams:0.00}g");
            return;
        }
        // Preserve the existing stationary chili identifier.
        if(!SeasoningVisualState.IsChili(seasoning)||!Camera.main)return;
        Vector3 p=Camera.main.WorldToScreenPoint(transform.position+Vector3.up*.08f);
        if(p.z<=0||p.x<0||p.x>Screen.width||p.y<0||p.y>Screen.height)return;
        GUI.Box(new Rect(p.x-54f,Screen.height-p.y-12f,108f,24f),$"CHILI  {remainingGrams:0.0}g");
    }

    void OnDisable()
    {
        IsShaking = false;
        wasShaking = false;
        timer = 0f;
        if (src) src.Stop();
        if (flight) flight.Clear();
        if (settledRenderer) settledRenderer.enabled = false;
        VisibleGrainCount = 0;
    }

    void OnDestroy()
    {
        if (grainMaterial) Destroy(grainMaterial);
        if (grainTexture) Destroy(grainTexture);
        if (settledMaterial) Destroy(settledMaterial);
        if (settledObject) Destroy(settledObject);
        if (settledMesh) Destroy(settledMesh);
    }
}
