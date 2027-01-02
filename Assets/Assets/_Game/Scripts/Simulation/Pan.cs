using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum HeatIntensity { Low, Medium, High }

public class Pan : MonoBehaviour
{
    public static readonly List<Pan> All = new();

    [Header("Heat")]
    public float temperature = 20;
    public bool on;
    public Key key = Key.H;
    public HeatIntensity heatLevel = HeatIntensity.High;

    [Header("Liquid layers")]
    // Initial liquid/depth are authoring values. At runtime, amounts own the state.
    public LiquidData liquid;
    public float level = 0.05f;
    [Min(0.01f)] public float maxLiquidLevel = 0.22f;
    public LiquidData butterLiquid;
    public float butterAmount;
    public LiquidData oilLiquid;
    public float oilAmount;
    public LiquidData waterLiquid;
    public float waterAmount;
    public LiquidData renderedFatLiquid;
    public float renderedFatAmount;
    [Header("Pan sauce")]
    public LiquidData stockLiquid;
    [Range(.01f, .25f)] public float stockSolidsFraction = .08f;
    public float stockSolids;
    public float scorchedStockSolids;
    private MaterialPropertyBlock sauceProperties;

    public bool HasSauce => stockSolids > .000001f;
    public SaucePortion Sauce => new SaucePortion(waterAmount, stockSolids, butterAmount,
        oilAmount, renderedFatAmount, scorchedStockSolids, temperature);

    [Header("Cooking Tuning")]
    [Min(0f)] public float dryCoreRate = 0.0008f;
    [Min(0f)] public float liquidCoreRate = 0.0025f;
    [Min(0f)] public float bastingCoreRate = 0.004f;
    [Range(0f, 1f)] public float bastingCrustMultiplier = 0.15f;
    [Range(0f, 1f)] public float bastingSurfaceMultiplier = 0.35f;
    [Min(0.01f)] public float minBastingButter = 5f;

    [Header("Mixing")]
    [Min(1f)] public float panThermalMass = 250f;
    [Min(0f)] public float ordinaryEvaporationRate = 0.35f;
    [Min(0f)] public float hotFatEvaporationRate = 7f;

    private Transform waterVisual, fatVisual;
    private MaterialPropertyBlock fatProperties;
    private bool initialized;
    private bool heatKeyWasDown;
    private float reactionIntensity, evaporatedWater;
    private Vector3 reactionPosition;

    public float ReactionIntensity => reactionIntensity;
    public Vector3 ReactionPosition => reactionPosition;
    public float EvaporatedWater => evaporatedWater;
    public float FatAmount => butterAmount + oilAmount + renderedFatAmount;
    public float TotalLiquidAmount => FatAmount + waterAmount + stockSolids;
    public float WaterDepth => Depth(waterAmount + stockSolids, waterLiquid);
    public float FatDepth => Depth(butterAmount, butterLiquid) + Depth(oilAmount, oilLiquid) +
                             Depth(renderedFatAmount, renderedFatLiquid);
    public bool HasWater => waterAmount > 0.001f;
    public bool HasFat => FatAmount > 0.001f;
    public bool MixedWaterAndFat => HasWater && HasFat;
    public bool HasBastingButter => !HasSauce && butterAmount >= minBastingButter &&
                                    FatDepth > 0f && level <= 0.06f &&
                                    WaterDepth <= 0.002f;

    // Basting is an active finishing technique in a shallow layer of fat.
    public bool IsBasting => HasBastingButter && temperature >= 100f &&
                             Keyboard.current != null && Keyboard.current.bKey.isPressed;
    public bool IsBastingFood(FoodState food) => IsBasting && !food.data.canMelt;
    public bool BastesSide(FoodState food, int side) =>
        IsBastingFood(food) && side == (food.DownSide() ^ 1);

    readonly ICookingRule[] rules =
        { new HeatRule(), new EvaporationRule(), new SurfaceRule(), new BrowningRule(), new ShrinkRule(), new RenderFatRule(), new MeltRule() };

    float Bottom => transform.position.y + transform.lossyScale.y;
    public float LiquidSurfaceY => Bottom + Mathf.Max(0f, level);
    const float ContactTolerance = 0.015f;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Start()
    {
        EnsureMixture();
        RefreshVisuals();
    }

    // Migrate the original authored oil/water depth to mass exactly once.
    void EnsureMixture()
    {
        if (initialized) return;
        initialized = true;
        if (TotalLiquidAmount <= 0f && liquid != null && level > 0f)
        {
            float grams = level / DepthPerGram(liquid);
            if (liquid == butterLiquid) butterAmount = grams;
            else if (liquid == oilLiquid) oilAmount = grams;
            else if (liquid == waterLiquid) waterAmount = grams;
            else if (liquid == renderedFatLiquid) renderedFatAmount = grams;
        }
        RefreshMixture();
        reactionPosition = transform.position;
    }

    static float DepthPerGram(LiquidData data) =>
        data == null ? 0.0001f : Mathf.Max(0.000001f, data.levelPer100g / 100f);

    static float Depth(float grams, LiquidData data) => Mathf.Max(0f, grams) * DepthPerGram(data);

    LiquidData DominantFat
    {
        get
        {
            if (oilAmount >= butterAmount && oilAmount >= renderedFatAmount && oilAmount > 0f) return oilLiquid;
            if (butterAmount >= renderedFatAmount && butterAmount > 0f) return butterLiquid;
            return renderedFatAmount > 0f ? renderedFatLiquid : null;
        }
    }

    public float FatHeatTransfer
    {
        get
        {
            float total = FatAmount;
            if (total <= 0f) return 1f;
            float oil = oilLiquid != null ? oilLiquid.heatTransfer : 1f;
            float butter = butterLiquid != null ? butterLiquid.heatTransfer : 1f;
            float rendered = renderedFatLiquid != null ? renderedFatLiquid.heatTransfer : 1f;
            return (oilAmount * oil + butterAmount * butter + renderedFatAmount * rendered) / total;
        }
    }

    float FatMaximumTemperature
    {
        get
        {
            float total = FatAmount;
            if (total <= 0f) return 200f;
            float oil = oilLiquid != null ? oilLiquid.maxTemp : 180f;
            float butter = butterLiquid != null ? butterLiquid.maxTemp : 180f;
            float rendered = renderedFatLiquid != null ? renderedFatLiquid.maxTemp : 200f;
            return (oilAmount * oil + butterAmount * butter + renderedFatAmount * rendered) / total;
        }
    }

    void RefreshMixture()
    {
        butterAmount = Mathf.Max(0f, butterAmount);
        oilAmount = Mathf.Max(0f, oilAmount);
        waterAmount = Mathf.Max(0f, waterAmount);
        renderedFatAmount = Mathf.Max(0f, renderedFatAmount);
        level = WaterDepth + FatDepth;
        liquid = HasSauce ? stockLiquid : HasFat ? DominantFat : HasWater ? waterLiquid : null;
    }

    void HandleHeatInput()
    {
        var keyboard = Keyboard.current;
        bool down = keyboard != null && keyboard[key].isPressed;
        bool pressed = down && !heatKeyWasDown;
        heatKeyWasDown = down;
        if (!pressed) return;
        if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
        {
            // Keep H/J/K as their original on/off shortcuts. Shift cycles levels.
            heatLevel = heatLevel == HeatIntensity.High ? HeatIntensity.Medium :
                        heatLevel == HeatIntensity.Medium ? HeatIntensity.Low : HeatIntensity.High;
            on = true;
        }
        else on = !on;
    }

    public float TargetTemperature
    {
        get
        {
            if (!on) return 20f;
            // A wet reduction simmers; once nearly dry, the residue can scorch.
            if (HasSauce && HasWater)
            {
                float wetTarget = heatLevel == HeatIntensity.Low ? 94f :
                                  heatLevel == HeatIntensity.Medium ? 100f : 108f;
                return Mathf.Lerp(wetTarget, heatLevel == HeatIntensity.Low ? 110f :
                    heatLevel == HeatIntensity.Medium ? 155f : 200f,
                    Mathf.InverseLerp(.42f, .95f, Sauce.Concentration));
            }
            if (HasWater && !HasFat)
                return heatLevel == HeatIntensity.Low ? 85f :
                       heatLevel == HeatIntensity.Medium ? 95f : waterLiquid.maxTemp;

            float target = heatLevel == HeatIntensity.Low ? 110f :
                           heatLevel == HeatIntensity.Medium ? 155f : 200f;
            if (HasFat)
            {
                float max = FatMaximumTemperature;
                if (HasWater)
                {
                    // A simple common-vessel heat model, with the separate water
                    // phase limited to boiling at the actual food contact.
                    float fraction = WaterDepth / Mathf.Max(0.0001f, level);
                    max = Mathf.Lerp(max, waterLiquid.maxTemp, fraction);
                }
                target = Mathf.Min(target, max);
            }
            return target;
        }
    }

    void Update()
    {
        EnsureMixture();
        HandleHeatInput();
        float dt = Time.deltaTime;
        float speed = !on ? 12f : heatLevel == HeatIntensity.Low ? 9f :
                      heatLevel == HeatIntensity.Medium ? 18f : 30f;
        temperature = Mathf.MoveTowards(temperature, TargetTemperature, speed * dt);

        UpdateEvaporation(dt);
        if (HasSauce && dt > 0f)
        {
            float risk = Mathf.InverseLerp(.32f,.60f,Sauce.Concentration) *
                         Mathf.InverseLerp(98f,145f,temperature);
            scorchedStockSolids = Mathf.Min(stockSolids, scorchedStockSolids +
                stockSolids * risk * .09f * dt);
        }
        RefreshVisuals();

        var foods = FoodState.All.ToArray();
        foreach (var food in foods)
        {
            if (food == null) continue;
            if (Contains(food) && food.TryBeginCooking())
            {
                foreach (var rule in rules)
                    rule.Apply(food, this, dt);
            }
        }
    }

    // Both poured and melted liquids use the same mass and capacity contract.
    // Return the amount accepted; callers retain any unaccepted supply.
    public float AddLiquid(LiquidData source, float grams, float sourceTemperature, Vector3 contactPoint)
    {
        EnsureMixture();
        bool isStock = source != null && source == stockLiquid;
        if (source == null || grams <= 0f ||
            (isStock ? key != Key.H || waterLiquid == null :
                source != butterLiquid && source != oilLiquid && source != waterLiquid && source != renderedFatLiquid)) return 0f;

        float freeDepth = Mathf.Max(0f, maxLiquidLevel - level);
        // Treat floating-point surface-depth residue as full, not as room
        // for an invisible trace of fat to leave the solid ingredient.
        if (freeDepth <= 0.0000001f) return 0f;
        float accepted = Mathf.Min(grams, freeDepth / DepthPerGram(isStock ? waterLiquid : source));
        if (accepted <= 0.000001f) return 0f;

        float oldTemperature = temperature;
        bool waterIntoFat = (source == waterLiquid || isStock) && HasFat;
        bool fatIntoWater = source != waterLiquid && !isStock && HasWater;
        bool butterIntoOil = source == butterLiquid && (oilAmount + renderedFatAmount) > .001f;
        bool oilIntoButter = (source == oilLiquid || source == renderedFatLiquid) && butterAmount > 0f;

        float oldHeatMass = Mathf.Max(1f, panThermalMass + TotalLiquidAmount);
        temperature = (temperature * oldHeatMass + sourceTemperature * accepted) /
                      (oldHeatMass + accepted);

        if (isStock)
        {
            float solids = accepted * Mathf.Clamp(stockSolidsFraction,.01f,.25f);
            stockSolids += solids;
            waterAmount += accepted - solids;
        }
        else if (source == butterLiquid) butterAmount += accepted;
        else if (source == oilLiquid) oilAmount += accepted;
        else if (source == renderedFatLiquid) renderedFatAmount += accepted;
        else waterAmount += accepted;

        RefreshMixture();

        // Game VFX/temperature response, not a real-world cooking instruction.
        if (waterIntoFat || fatIntoWater)
            StimulateReaction(contactPoint, accepted * 0.045f *
                Mathf.InverseLerp(90f, 170f, oldTemperature));
        else if (butterIntoOil || oilIntoButter)
            StimulateReaction(contactPoint, accepted * 0.012f *
                Mathf.InverseLerp(90f, 180f, oldTemperature));

        RefreshVisuals();
        return accepted;
    }

    public float AddMeltedIngredient(float grams, IngredientData ingredient,
                                     float sourceTemperature, Vector3 contactPoint)
    {
        if (ingredient == null || ingredient.meltedLiquid == null) return 0f;
        return AddLiquid(ingredient.meltedLiquid, grams, sourceTemperature, contactPoint);
    }

    // Rendering solid fat enters the same conserved liquid capacity as
    // oil and butter. The ingredient keeps whatever cannot fit in the vessel.
    // The slot is configured lazily from the ingredient's LiquidData asset.
    public float AddRenderedFat(LiquidData source, float grams, float sourceTemperature, Vector3 contactPoint)
    {
        if (source == null || grams <= 0f ||
            source == waterLiquid || source == oilLiquid || source == butterLiquid || source == stockLiquid) return 0f;
        if (renderedFatLiquid != null && renderedFatLiquid != source && renderedFatAmount > .001f)
            return 0f;
        renderedFatLiquid = source;
        return AddLiquid(source, grams, sourceTemperature, contactPoint);
    }

    void StimulateReaction(Vector3 point, float strength)
    {
        if (strength <= 0f) return;
        reactionIntensity = Mathf.Clamp01(reactionIntensity + strength);
        reactionPosition = point;
    }

    void UpdateEvaporation(float dt)
    {
        // A short exponential tail lets small, repeated melts accumulate into
        // visible foam without holding a permanent reaction.
        reactionIntensity *= Mathf.Exp(-1.5f * dt);
        if (reactionIntensity < 0.0001f) reactionIntensity = 0f;
        if (!HasWater || dt <= 0f) return;

        float simmer = Mathf.InverseLerp(85f, 100f, temperature);
        float steam = HasFat ? Mathf.InverseLerp(100f, 175f, temperature) : 0f;
        float rate = ordinaryEvaporationRate * simmer + hotFatEvaporationRate * steam;
        if (HasSauce)
        {
            // Game-time reduction: a low simmer is controllable, high heat
            // finishes faster but can quickly over-reduce the same stock.
            float reduction = !on ? .25f : heatLevel == HeatIntensity.Low ? .65f :
                              heatLevel == HeatIntensity.Medium ? 1.65f : 2.85f;
            rate = reduction * Mathf.InverseLerp(82f, 94f, temperature);
        }
        float evaporated = Mathf.Min(waterAmount, rate * dt);
        if (evaporated <= 0f) return;

        waterAmount -= evaporated;
        evaporatedWater += evaporated;
        temperature = Mathf.Max(20f, temperature - evaporated * 0.16f);
        if (steam > 0f)
            StimulateReaction(reactionIntensity > 0.02f ? reactionPosition : transform.position,
                evaporated * 0.035f);
        RefreshMixture();
    }

    public SaucePortion TakeSauce(float grams)
    {
        EnsureMixture();
        if (!HasSauce || grams <= 0f) return default;
        SaucePortion removed = Sauce.Fraction(grams / Mathf.Max(.000001f, TotalLiquidAmount));
        waterAmount = Mathf.Max(0f, waterAmount - removed.Water);
        stockSolids = Mathf.Max(0f, stockSolids - removed.Solids);
        butterAmount = Mathf.Max(0f, butterAmount - removed.Butter);
        oilAmount = Mathf.Max(0f, oilAmount - removed.Oil);
        renderedFatAmount = Mathf.Max(0f, renderedFatAmount - removed.BeefFat);
        scorchedStockSolids = Mathf.Max(0f, scorchedStockSolids - removed.ScorchedSolids);
        RefreshMixture();
        RefreshVisuals();
        return removed;
    }

    void RefreshVisuals()
    {
        if (HasSauce)
        {
            // One visible sauce surface, but the original component amounts
            // still own heat, reduction and mass. No hidden ingredient losses.
            UpdateLayer(ref waterVisual, "Water layer", level, 0f, stockLiquid);
            UpdateLayer(ref fatVisual, "Fat layer", 0f, 0f, null);
            if (waterVisual)
            {
                sauceProperties ??= new MaterialPropertyBlock();
                sauceProperties.SetColor("_BaseColor", Sauce.Color);
                waterVisual.GetComponent<Renderer>().SetPropertyBlock(sauceProperties);
            }
            return;
        }
        UpdateLayer(ref waterVisual, "Water layer", WaterDepth, 0f, waterLiquid);
        if (waterVisual) waterVisual.GetComponent<Renderer>().SetPropertyBlock(null);
        UpdateLayer(ref fatVisual, "Fat layer", FatDepth, WaterDepth, DominantFat);
        if (!fatVisual) return;
        Renderer renderer = fatVisual.GetComponent<Renderer>();
        // A single visible fat phase blends all its conserved constituents.
        // Match the dominant material's shader while mass-weighting color.
        Color blended = Color.white;
        float coloredMass = 0f;
        void Include(LiquidData data, float grams)
        {
            if (grams <= .001f || data == null || data.material == null ||
                !data.material.HasProperty("_BaseColor")) return;
            Color color = data.material.GetColor("_BaseColor");
            blended = coloredMass <= 0f ? color : Color.Lerp(blended, color, grams / (coloredMass + grams));
            coloredMass += grams;
        }
        Include(oilLiquid, oilAmount);
        Include(butterLiquid, butterAmount);
        Include(renderedFatLiquid, renderedFatAmount);
        if (coloredMass > 0f)
        {
            fatProperties ??= new MaterialPropertyBlock();
            fatProperties.SetColor("_BaseColor", blended);
            renderer.SetPropertyBlock(fatProperties);
        }
        else renderer.SetPropertyBlock(null);
    }

    void UpdateLayer(ref Transform visual, string visualName, float depth, float offset, LiquidData data)
    {
        if (depth <= 0.00001f || data == null)
        {
            if (visual) visual.gameObject.SetActive(false);
            return;
        }
        if (!visual)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = visualName;
            Collider col = go.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            visual = go.transform;
            visual.SetParent(transform, false);
        }

        visual.gameObject.SetActive(true);
        var renderer = visual.GetComponent<Renderer>();
        if (data.material != null && renderer.sharedMaterial != data.material)
            renderer.sharedMaterial = data.material;

        Vector3 s = transform.lossyScale;
        visual.localScale = new Vector3(0.96f, depth / (2f * s.y), 0.96f);
        visual.localPosition = new Vector3(0f, (s.y + offset + depth / 2f) / s.y, 0f);
    }

    public bool CanReceivePour(Vector3 point)
    {
        Vector3 local = transform.InverseTransformPoint(point);
        return new Vector2(local.x, local.z).magnitude < 0.48f &&
               point.y >= Bottom && point.y <= LiquidSurfaceY + 1.2f;
    }

    public bool Submerged(FoodState f, int side)
    {
        if (liquid == null || level <= 0f || !Contains(f)) return false;
        Vector3 point = f.transform.TransformPoint(FoodState.Sides[side] * 0.5f);
        Vector3 localPoint = transform.InverseTransformPoint(point);
        bool insideHorizontal = localPoint.x * localPoint.x + localPoint.z * localPoint.z < 0.48f * 0.48f;
        return insideHorizontal && point.y >= Bottom - ContactTolerance && point.y <= LiquidSurfaceY;
    }

    public LiquidData LiquidAtSide(FoodState food, int side)
    {
        if (!Submerged(food, side)) return null;
        Vector3 point = food.transform.TransformPoint(FoodState.Sides[side] * 0.5f);
        // Water forms the lower phase; oil and melted butter form the upper fat phase.
        if (HasWater && point.y <= Bottom + WaterDepth) return waterLiquid;
        return HasFat ? DominantFat : waterLiquid;
    }

    public float LiquidTemperature(LiquidData contact) =>
        contact == null ? temperature :
        contact == waterLiquid ? Mathf.Min(temperature, waterLiquid.maxTemp) :
        Mathf.Min(temperature, FatMaximumTemperature);

    public float LiquidHeatTransfer(LiquidData contact) =>
        contact == null ? 1f : contact == waterLiquid ? waterLiquid.heatTransfer : FatHeatTransfer;

    public float ContactCoreTemperatureLimit(LiquidData contact)
    {
        if (contact == null) return float.PositiveInfinity;
        float limit = contact.limitsCoreTemperature ? contact.coreTemperatureLimit : float.PositiveInfinity;
        if (contact != waterLiquid && oilAmount > 0.001f && oilLiquid != null &&
            oilLiquid.limitsCoreTemperature)
            limit = Mathf.Min(limit, oilLiquid.coreTemperatureLimit);
        if (contact != waterLiquid && renderedFatAmount > .001f && renderedFatLiquid != null &&
            renderedFatLiquid.limitsCoreTemperature)
            limit = Mathf.Min(limit, renderedFatLiquid.coreTemperatureLimit);
        return limit;
    }


    public bool OnBottom(FoodState f) =>
        Contains(f) && Mathf.Abs(f.GetComponent<Renderer>().bounds.min.y - Bottom) <= ContactTolerance;

    public bool Touches(FoodState f, int side) =>
        Submerged(f, side) || (side == f.DownSide() && OnBottom(f));

    public bool Contains(FoodState f)
    {
        if (!f.GetComponent<Collider>().enabled) return false;
        Vector3 d = f.transform.position - transform.position;
        if (new Vector2(d.x, d.z).magnitude >= transform.lossyScale.x * 0.5f) return false;
        Bounds bounds = f.GetComponent<Renderer>().bounds;
        return bounds.min.y >= Bottom - ContactTolerance &&
               bounds.min.y <= LiquidSurfaceY + ContactTolerance;
    }

    void OnGUI()
    {
        int x = 10 + (key == Key.H ? 0 : key == Key.J ? 250 : 500);
        string basting = HasBastingButter ? (IsBasting ? " | BASTING" : " | Hold B") : "";
        GUI.Label(new Rect(x, 10, 250, 24),
            $"{name} {temperature:0}°C | {key}: {(on ? heatLevel.ToString() : "Off")}{basting}");
        string contents = "";
        if (oilAmount > 0.1f) contents += $"Oil {oilAmount:0}g ";
        if (butterAmount > 0.1f) contents += $"Butter {butterAmount:0}g ";
        if (renderedFatAmount > 0.1f) contents += $"Fat {renderedFatAmount:0.0}g ";
        if (waterAmount > 0.1f) contents += $"Water {waterAmount:0}g";
        if (HasSauce) contents = $"Sauce {Sauce.Grams:0}g | {Sauce.Stage} | {Sauce.Quality*100:0}%";
        if (contents.Length == 0) contents = "Dry";
        if (reactionIntensity > 0.25f) contents += " | ! SPLASH";
        GUI.Label(new Rect(x, 32, 250, 24), contents);
    }
}
