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
    // Opt-in specialized ingredients own thermal integration and edibility.
    // Ordinary ingredients retain the exact default simulation/serving path.
    [HideInInspector] public bool customCooking;
    [HideInInspector] public bool edible = true;
    [HideInInspector] public bool allowSeasoning = true;
    public float temperature = 20;
    public float core = 20;
    public float[] surface = new float[6];
    public bool[] isCut = new bool[6];
    public float[] moisture = new float[6];
    public float[] browning = new float[6];
    public float juice = 1, fatLeft = 1;
    [SerializeField, HideInInspector] float initialFatGrams = -1f;
    [SerializeField, HideInInspector] float remainingFatGrams = -1f;
    [SerializeField, HideInInspector] Vector3 fatMaskMin = Vector3.zero;
    [SerializeField, HideInInspector] Vector3 fatMaskSize = Vector3.one;

    public bool HasRenderableFat => data != null && data.renderedFat != null && data.fat > 0f && !data.canMelt;
    public Vector3 FatMaskMin => fatMaskMin;
    public Vector3 FatMaskSize => fatMaskSize;
    public float InitialFatGrams { get { InitializeFat(); return HasRenderableFat ? initialFatGrams : 0f; } }
    public float RemainingFatGrams { get { InitializeFat(); return HasRenderableFat ? remainingFatGrams : 0f; } }
    public float RemainingFatFraction => InitialFatGrams > .0001f
        ? Mathf.Clamp01(RemainingFatGrams / InitialFatGrams) : 0f;
    public float[] surfaceTemp = new float[6];
    [SerializeField, Min(0)] float ambientCoolingRate = 0.05f;
    [SerializeField, Min(0)] float coreCoolingRate = 0.025f;
    [SerializeField, HideInInspector] float maxCoreReached;
    [SerializeField, HideInInspector] float[] maxSurfaceReached = new float[6];
    // Visual-only heat penetration (squared meters). A longer/hotter exposure
    // creates a deeper gray band; cooling does not undo denatured meat.
    [SerializeField, HideInInspector] float[] grayBandDepthSquared = new float[6];
    [SerializeField, HideInInspector] float[] oilFilm = new float[6];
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
    public float GrayBandDepth(int side) =>
        grayBandDepthSquared == null || grayBandDepthSquared.Length != 6 ? 0f :
        Mathf.Pow(Mathf.Max(0f, grayBandDepthSquared[side]), .5f);

    public float VisualOilFilm(int side) => oilFilm == null || oilFilm.Length != 6 ? 0f : oilFilm[side];

    // Presentation only: an actual oil/butter contact or baste leaves a
    // slowly fading glossy film. It is not water, dose, heat, or ingredient mass.
    public void UpdateVisualOilFilm(int side,bool fatContact,bool wetContact,float dt)
    {
        if (dt<=0f || oilFilm==null || oilFilm.Length!=6) return;
        if (fatContact) oilFilm[side]=Mathf.Lerp(oilFilm[side],1f,1f-Mathf.Exp(-2.2f*dt));
        else oilFilm[side]*=Mathf.Exp(-(wetContact?2.5f:.007f)*dt);
    }

    void AdvanceGrayBand(float dt)
    {
        if (dt <= 0f || data == null || data.protein <= .1f || data.starch >= .05f || data.canMelt)
            return;
        // A compressed-time diffusion proxy, not a second heat/score system.
        // Gray band starts around 62 C; peak heat and time both matter.
        for (int i=0;i<6;i++)
        {
            float exposure = Mathf.InverseLerp(62f,155f,surfaceTemp[i]);
            grayBandDepthSquared[i] = Mathf.Min(.0016f,
                grayBandDepthSquared[i] + 3.2e-7f * exposure * dt);
        }
    }

    void InheritGrayBand(FoodState source, int axis, float from, float to)
    {
        // For each face move the historical penetration with the cut plane.
        // A cut just inside a cooked edge still exposes cooked, gray flesh.
        var inherited = new float[6];
        float width = Mathf.Abs(source.transform.lossyScale[axis]);
        for (int i=0;i<6;i++)
        {
            int faceAxis = i<2 ? 1 : i<4 ? 0 : 2;
            bool negative = i==1 || i==2 || i==5;
            float removed = faceAxis != axis ? 0f :
                (negative ? from+.5f : .5f-to)*width;
            float depth = Mathf.Max(0f,source.GrayBandDepth(i)-removed);
            inherited[i] = depth*depth;
        }
        grayBandDepthSquared = inherited;
    }

    // Το τηγάνι ενημερώνει την θερμοκρασία πριν το LateUpdate.
    public bool TryBeginCooking()
    {
        if (customCooking || lastCookingFrame == Time.frameCount) return false;
        lastCookingFrame = Time.frameCount;
        return true;
    }

    void LateUpdate()
    {
        // Custom ingredients write the shared temperatures/doneness themselves.
        if (customCooking) { RecordDoneness(); return; }
        // Exactly one thermal step per frame: the pan owns contact heating.
        if (lastCookingFrame != Time.frameCount)
        {
            AdvanceRest(Time.deltaTime);
            for (int i=0;i<6;i++) UpdateVisualOilFilm(i,false,false,Time.deltaTime);
        }
        RecordDoneness();
        AdvanceGrayBand(Time.deltaTime);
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
        oilFilm=new float[6];
        for (int i = 0; i < 6; i++)
        {
            maxSurfaceReached[i] = i == cutSide ? source.DonenessCore : source.DonenessSurface(i);
            oilFilm[i]=i==cutSide?0f:source.VisualOilFilm(i);
        }
    }

    void InitializeFat()
    {
        if (!HasRenderableFat || initialFatGrams >= 0f) return;
        initialFatGrams = Mathf.Max(0f, amount * Mathf.Clamp01(data.fat));
        remainingFatGrams = initialFatGrams;
        fatLeft = initialFatGrams > 0f ? 1f : 0f;
    }

    // Only the accepted liquid amount is removed from the solid ingredient.
    // The proxy shrinks slightly with lost mass, keeping its contact floor.
    public float RemoveRenderedFat(float grams)
    {
        InitializeFat();
        if (!HasRenderableFat || grams <= 0f || amount <= .001f) return 0f;
        float lost = Mathf.Min(Mathf.Min(grams, remainingFatGrams), amount);
        if (lost <= 0f) return 0f;
        float oldAmount = amount;
        remainingFatGrams = Mathf.Max(0f, remainingFatGrams - lost);
        amount = Mathf.Max(0f, amount - lost);
        fatLeft = RemainingFatFraction;
        var rend = GetComponent<Renderer>();
        float oldBottom = rend != null ? rend.bounds.min.y : transform.position.y;
        transform.localScale *= Mathf.Pow(Mathf.Max(.001f, amount / oldAmount), 1f/3f);
        if (rend != null)
            transform.position += Vector3.up * (oldBottom - rend.bounds.min.y);
        return lost;
    }

    // A cut piece maps back into the original ingredient coordinates. Split
    // both remaining and original lipid budgets by the integrated mask weight;
    // split non-fat mass by volume. Their sum conserves the parent's mass.
    public void InheritFatSlice(FoodState source, int axis, float from, float to)
    {
        source.InitializeFat();
        InheritGrayBand(source, axis, from, to);
        FatMaskGeometry.Slice(source.fatMaskMin, source.fatMaskSize, axis, from, to,
            out fatMaskMin, out fatMaskSize);
        float volumeRatio = Mathf.Clamp01(to - from);
        if (!source.HasRenderableFat)
        {
            amount = source.amount * volumeRatio;
            return;
        }
        float parentWeight = FatMaskGeometry.Weight(source.fatMaskMin, source.fatMaskSize);
        float ratio = parentWeight > .000001f
            ? Mathf.Clamp01(FatMaskGeometry.Weight(fatMaskMin, fatMaskSize) / parentWeight)
            : volumeRatio;
        initialFatGrams = source.initialFatGrams * ratio;
        remainingFatGrams = source.remainingFatGrams * ratio;
        amount = Mathf.Max(0f, source.amount - source.remainingFatGrams) * volumeRatio + remainingFatGrams;
        fatLeft = RemainingFatFraction;
    }

    void Awake()
    {
        if (maxSurfaceReached == null || maxSurfaceReached.Length != 6)
            maxSurfaceReached = new float[6];
        if (grayBandDepthSquared == null || grayBandDepthSquared.Length != 6)
            grayBandDepthSquared = new float[6];
        if (oilFilm == null || oilFilm.Length != 6)
            oilFilm = new float[6];
        for (int i = 0; i < 6; i++)
        {
            moisture[i] = 0.3f;
            surfaceTemp[i] = temperature;
        }
        RecordDoneness();
        InitializeFat();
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

    [SerializeField, HideInInspector] TasteCookingLedger tasteCooking = new();
    public TasteCookingLedger TasteCooking { get => tasteCooking ??= new TasteCookingLedger(); set => tasteCooking=value??new TasteCookingLedger(); }
    [SerializeField, HideInInspector] TasteSeasoningLedger tasteSeasoning = new();
    public TasteSeasoningLedger TasteSeasoning { get => tasteSeasoning ??= new TasteSeasoningLedger(); set => tasteSeasoning=value??new TasteSeasoningLedger(); }

    public void AddSeasoning(SeasoningData s, float amount, int side, bool mirrorOnly = false)
    {
        if (!allowSeasoning) return;
        var dose = seasonings.Find(d => d.type == s);
        if (dose == null) seasonings.Add(dose = new Dose { type = s });
        dose.sides[side] += amount;
        if(!mirrorOnly && s)
            TasteSeasoning.Add(s.FlavorIngredient,amount*SeasoningData.GramsPerDose,side);
    }
}