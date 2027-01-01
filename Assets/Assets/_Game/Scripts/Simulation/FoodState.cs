using System.Collections.Generic;
using UnityEngine;

public class FoodState : MonoBehaviour
{
    public static readonly List<FoodState> All = new();
    public static readonly Vector3[] Sides =
        { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };


    [Header("Quantity")]
    public float amount = 100f; // γραμμάρια
    [HideInInspector] public bool meltInitialized;
    [HideInInspector] public float initialMeltAmount;
    [HideInInspector] public Vector3 initialMeltScale;
    public IngredientData data;
    public float temperature = 20;
    public float core = 20;
    public float[] surface = new float[6];
    public bool[] isCut = new bool[6];
    public float[] moisture = new float[6];
    public float[] browning = new float[6];
    public float juice = 1, fatLeft = 1;
    public float[] surfaceTemp = new float[6];
    [SerializeField, Min(0)] float ambientCoolingRate = 0.05f;
    [SerializeField, Min(0)] float coreCoolingRate = 0.025f;
    [SerializeField, HideInInspector] float maxCoreReached;
    [SerializeField, HideInInspector] float[] maxSurfaceReached = new float[6];
    const float AmbientTemperature = 20f;
    // The six surface temperatures approximate an outer thermal shell.
    // Its stored heat can continue to warm the larger interior after removal.
    const float ShellHeatCapacity = 0.25f;
    const float CoreHeatCapacity = 1f - ShellHeatCapacity;
    const float ReferenceThickness = 0.08f;
    const float ReferenceAreaToVolume = 46.33f;
    int lastCookingFrame = -1;

    // Doneness is not reversible when a cooked dish eventually cools.
    public float DonenessCore => Mathf.Max(core, maxCoreReached);
    public float DonenessSurface(int side) => Mathf.Max(surfaceTemp[side], maxSurfaceReached[side]);

    // Το τηγάνι ενημερώνει την θερμοκρασία πριν το LateUpdate.
    public bool TryBeginCooking()
    {
        if (lastCookingFrame == Time.frameCount) return false;
        lastCookingFrame = Time.frameCount;
        return true;
    }

    void LateUpdate()
    {
        // Exactly one thermal step per frame: the pan owns contact heating.
        if (lastCookingFrame != Time.frameCount)
            AdvanceRest(Time.deltaTime);
        RecordDoneness();
    }

    void AdvanceRest(float dt)
    {
        if (dt <= 0f) return;
        Vector3 s = transform.lossyScale;
        float x = Mathf.Max(0.005f, Mathf.Abs(s.x));
        float y = Mathf.Max(0.005f, Mathf.Abs(s.y));
        float z = Mathf.Max(0.005f, Mathf.Abs(s.z));
        float xy = x * y, xz = x * z, yz = y * z;
        float area = 2f * (xy + xz + yz);
        float thickness = Mathf.Min(x, Mathf.Min(y, z));

        // Thin pieces exchange heat faster; ambient cooling also depends on
        // exposed area per volume. Rates are tuned for compressed game time.
        float conduction = coreCoolingRate * Mathf.Clamp(ReferenceThickness / thickness, 0.45f, 3.5f);
        float apparentAreaToVolume = area / (x * y * z);
        float ambientRate = ambientCoolingRate * 0.16f *
            Mathf.Clamp(apparentAreaToVolume / ReferenceAreaToVolume, 0.4f, 5f);

        // Exchange heat between shell and core using the *old* core. The
        // weighted core gain equals heat lost by the shell (before ambient loss).
        // Limiting the exponential by the core's capacity keeps large steps stable.
        float exchange = CoreHeatCapacity * (1f - Mathf.Exp(-conduction * dt / CoreHeatCapacity));
        float cooling = 1f - Mathf.Exp(-ambientRate * dt);
        float oldCore = core;
        float heatIn = 0f, total = 0f;
        for (int i = 0; i < 6; i++)
        {
            float faceArea = i < 2 ? xz : i < 4 ? yz : xy;
            float flux = (surfaceTemp[i] - oldCore) * exchange;
            heatIn += flux * (faceArea / area);
            float shellTemperature = surfaceTemp[i] - flux;
            surfaceTemp[i] = Mathf.Lerp(shellTemperature, AmbientTemperature, cooling);
            total += surfaceTemp[i];
        }
        float next = oldCore + heatIn * (ShellHeatCapacity / CoreHeatCapacity);

        // A moist center below boiling spends any excess energy evaporating
        // water rather than jumping past its in-game boiling limit.
        if (data != null && data.water >= 0.5f && oldCore <= 100f)
            next = Mathf.Min(next, 100f);

        core = next;
        temperature = total / 6f;
    }

    void RecordDoneness()
    {
        maxCoreReached = DonenessCore;
        for (int i = 0; i < 6; i++) maxSurfaceReached[i] = DonenessSurface(i);
    }

    // Cutting exposes the historically cooked interior, not the old crust.
    public void InheritDoneness(FoodState source, int cutSide)
    {
        maxCoreReached = source.DonenessCore;
        for (int i = 0; i < 6; i++)
            maxSurfaceReached[i] = i == cutSide ? source.DonenessCore : source.DonenessSurface(i);
    }

    void Awake()
    {
        if (maxSurfaceReached == null || maxSurfaceReached.Length != 6)
            maxSurfaceReached = new float[6];
        for (int i = 0; i < 6; i++)
        {
            moisture[i] = 0.3f;
            surfaceTemp[i] = temperature;
        }
        RecordDoneness();
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public int DownSide()
    {
        int best = 0;
        float score = -2;
        for (int i = 0; i < 6; i++)
        {
            float s = Vector3.Dot(transform.TransformDirection(Sides[i]), Vector3.down);
            if (s > score) { score = s; best = i; }
        }
        return best;
    }

    [System.Serializable]
    public class Dose { public SeasoningData type; public float[] sides = new float[6]; }

    public System.Collections.Generic.List<Dose> seasonings = new();

    public float Level(SeasoningData s, int side) =>
        seasonings.Find(d => d.type == s)?.sides[side] ?? 0;

    public void AddSeasoning(SeasoningData s, float amount, int side)
    {
        var dose = seasonings.Find(d => d.type == s);
        if (dose == null) seasonings.Add(dose = new Dose { type = s });
        dose.sides[side] += amount;
    }
}