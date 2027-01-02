using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum HeatIntensity { Low, Medium, High }

// Native separately conserved water/fat layers can now be sampled and
// withdrawn by a transfer utensil without duplicating their contents.
public readonly struct NativePanPortion
{
    public readonly float Water,Oil,Butter,RenderedFat,Temperature;
    public readonly FlavorLedger Flavor;
    public float Mass=>Water+Oil+Butter+RenderedFat;
    public NativePanPortion(float water,float oil,float butter,float rendered,float temperature,FlavorLedger flavor=null)
    {Water=water;Oil=oil;Butter=butter;RenderedFat=rendered;Temperature=temperature;Flavor=flavor;}
    public NativePanPortion Scaled(float fraction)=>new NativePanPortion(
        Water*fraction,Oil*fraction,Butter*fraction,RenderedFat*fraction,Temperature,Flavor?.Preview(fraction));
}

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
    private MaterialPropertyBlock fatProperties,waterProperties;
    private bool initialized;
    readonly NativeLiquidThermalState thermal=new();
    FlavorLedger waterFlavor,fatFlavor;
    PanFlavorState flavorState;
    Vector3 lastWaterFlavorPoint,lastFatFlavorPoint;
    public PanFlavorState FlavorState=>flavorState??=new PanFlavorState(this);
    public FlavorLedger NativeFlavor(bool fat)=>fat?(fatFlavor??=new FlavorLedger()):(waterFlavor??=new FlavorLedger());
    public string NativeFlavorDescription(bool fat)
    {
        var ledger=fat?fatFlavor:waterFlavor;
        if(ledger==null||ledger.IsEmpty)return "";
        return $"{(fat?"Fat":"Water")}: {ledger.Describe(2)} ({FlavorLedger.Units(ledger.Total):0.0}u)";
    }
    public bool AcceptNativeFlavor(bool fat,FlavorLedger offered,Vector3? impact=null)
    {
        EnsureMixture();
        if(offered==null||offered.IsEmpty||(fat?FatAmount:waterAmount)<=.000001f)return false;
        NativeFlavor(fat).Receive(offered);
        if(fat)lastFatFlavorPoint=impact??impactPosition;else lastWaterFlavorPoint=impact??impactPosition;
        DepositDryNativeResidue(fat);return true;
    }
    FlavorLedger PreviewNativeFlavor(bool fat,float fraction)
    {
        var ledger=fat?fatFlavor:waterFlavor;
        return ledger!=null&&!ledger.IsEmpty?ledger.Preview(Mathf.Clamp01(fraction)):null;
    }
    FlavorLedger ExtractNativeFlavor(bool fat,float fraction)
    {
        var ledger=fat?fatFlavor:waterFlavor;
        return ledger!=null&&!ledger.IsEmpty?ledger.Take(Mathf.Clamp01(fraction)):null;
    }
    void DepositDryNativeResidue(bool fat)
    {
        var ledger=fat?fatFlavor:waterFlavor;
        if(ledger==null||ledger.IsEmpty||(fat?FatAmount:waterAmount)>.001f)return;
        Vector3 point=fat?lastFatFlavorPoint:lastWaterFlavorPoint;
        Vector3 local=transform.InverseTransformPoint(point);
        if(local.x*local.x+local.z*local.z>=.48f*.48f)point=transform.position;
        // Last drop/residue is still actual retained flavor, never silently
        // discarded. Future local aqueous deglaze provides finite carrier.
        if(FlavorState.DepositFond(point,ledger))ledger.Clear();
    }
    public float WaterTemperature { get {EnsureMixture();return thermal.Water;} }
    public float FatTemperature { get {EnsureMixture();return thermal.Fat;} }
    public float MixtureHeatCapacity {get;set;}
    float PanHeatCapacity=>Mathf.Max(1f,panThermalMass*.9f);
    float WaterHeatCapacity=>waterAmount*MixBatch.SpecificHeat(MixIngredient.Water);
    float FatHeatCapacity=>oilAmount*MixBatch.SpecificHeat(MixIngredient.Oil)+
        butterAmount*MixBatch.SpecificHeat(MixIngredient.Butter)+renderedFatAmount*MixBatch.SpecificHeat(MixIngredient.RenderedFat);
    float WaterMaximumTemperature=>waterLiquid?waterLiquid.maxTemp:100f;
    public float ContactTemperatureAt(Vector3 point)
    {
        return TryLiquidTemperatureAt(point,out float value,out _)?value:temperature;
    }
    public bool TryLiquidTemperatureAt(Vector3 point,out float value,out LiquidData phase)
    {
        EnsureMixture();
        Vector3 p=transform.InverseTransformPoint(point);
        phase=null;value=temperature;
        if(p.x*p.x+p.z*p.z>=.48f*.48f)return false;
        if(HasFat&&LocalFatDepth(p.x,p.z)>VisibleFilmDepth){phase=DominantFat;value=FatTemperature;return phase!=null;}
        if(HasWater&&LocalWaterDepth(p.x,p.z)>VisibleFilmDepth){phase=waterLiquid;value=WaterTemperature;return phase!=null;}
        return false;
    }
    public float AccountMixtureHeat(Vector3 point,float joules,float mixtureTemperature,float mixtureCapacity)
    {
        bool native=TryLiquidTemperatureAt(point,out float sourceTemperature,out LiquidData phase);
        float sourceCapacity=native?(phase==waterLiquid?WaterHeatCapacity:FatHeatCapacity):PanHeatCapacity;
        // Limit a finite exchange against the exact shared equilibrium, so
        // a huge mixture cannot freeze a tiny film in one integration step.
        float equilibrium=(sourceTemperature-mixtureTemperature)*sourceCapacity*mixtureCapacity/
            Mathf.Max(.001f,sourceCapacity+mixtureCapacity);
        float bounded=joules>=0?Mathf.Min(joules,Mathf.Max(0,equilibrium)):Mathf.Max(joules,Mathf.Min(0,equilibrium));
        if(native)return thermal.TakeHeat(phase==waterLiquid,sourceCapacity,bounded,
            phase==waterLiquid?WaterMaximumTemperature:FatMaximumTemperature);
        float actual=Mathf.Clamp(bounded,(temperature-240f)*PanHeatCapacity,(temperature+5f)*PanHeatCapacity);
        temperature-=actual/PanHeatCapacity;return actual;
    }
    public float AccountMixtureEvaporationHeat(Vector3 point,float requestedGrams)
    {
        if(requestedGrams<=0||float.IsNaN(requestedGrams)||float.IsInfinity(requestedGrams)||!CanReceivePour(point))return 0;
        bool native=TryLiquidTemperatureAt(point,out float sourceTemperature,out LiquidData phase);
        float capacity=native?(phase==waterLiquid?WaterHeatCapacity:FatHeatCapacity):PanHeatCapacity;
        // Actual finite sensible heat above warm-simmer threshold buys
        // latent heat at 2256 J/g; an unheated/cold source cannot reduce.
        const float latent=2256f;
        float joules=Mathf.Min(requestedGrams*latent,Mathf.Max(0,sourceTemperature-85f)*capacity);
        if(joules<=0)return 0;
        if(native)joules=thermal.TakeHeat(phase==waterLiquid,capacity,joules,
            phase==waterLiquid?WaterMaximumTemperature:FatMaximumTemperature);
        else temperature-=joules/PanHeatCapacity;
        float paid=joules/latent;
        if(paid>0)StimulateReaction(point,paid*.045f);
        return paid;
    }
    private bool heatKeyWasDown;
    private float reactionIntensity, evaporatedWater;
    // Actual exudate from opt-in solid profiles, not water poured by the
    // player. A shallow sauté film does not turn the metal thermostat into
    // a stockpot; its water phase is still capped and paid by latent heat.
    float profiledExudedWater;
    public float ProfileExudedWater=>profiledExudedWater;
    public bool ShowingTraceExudate=>ShallowProfileWater;
    bool ShallowProfileWater=>HasWater&&WaterDepth<.003f&&profiledExudedWater>=waterAmount-.001f;
    bool ShallowProfileExudate=>ShallowProfileWater&&!HasFat;
    // A trace of self-released water cannot support a solid above metal. The
    // real visible water remains in the field and still heats/evaporates;
    // the physically contacting lower face is not a fully immersed face.
    public const float SearableLocalExudateDepth=.008f;
    private Vector3 reactionPosition;
    // Two independent conserved local-depth fields. Global grams/depth still
    // define capacity and total heat mass.
    readonly LiquidSurfaceField waterField=new(), fatField=new();
    readonly HashSet<FoodState> wetLastFrame=new(), wetThisFrame=new();
    float impactIntensity, impactAge=10f, impactCooldown;
    Vector3 impactPosition;
    int impactSequence;
    // Owned by PanMixture, independent of the legacy native liquid fields.
    // The total capacity is shared rather than allowing two full pans at once.
    public float MixtureReservedDepth { get; set; }
    public string MixtureSummary { get; set; }
    public float FreeLiquidDepth=>Mathf.Max(0f,maxLiquidLevel-level-MixtureReservedDepth);
    public float LiquidImpactIntensity => impactIntensity;
    public float LiquidImpactAge => impactAge;
    public Vector3 LiquidImpactPosition => impactPosition;
    public int LiquidImpactSequence => impactSequence;
    public float WaterCoverage => waterField.Coverage(.00015f);
    public float FatCoverage => fatField.Coverage(.00015f);
    public float LocalWaterDepth(float x,float z)=>waterField.Sample(x,z);
    public float LocalFatDepth(float x,float z)=>fatField.Sample(x,z);
    public bool LocalLayerSpreading(bool fat)=>fat?fatField.IsSpreading:waterField.IsSpreading;
    public float LocalLiquidSurfaceY(Vector3 worldPoint)
    {
        Vector3 p=transform.InverseTransformPoint(worldPoint);
        return Bottom+Mathf.Min(maxLiquidLevel,LocalWaterDepth(p.x,p.z)+LocalFatDepth(p.x,p.z));
    }
    public float BottomY=>Bottom;
    public const float VisibleFilmDepth=.00012f;

    public float ReactionIntensity => reactionIntensity;
    public Vector3 ReactionPosition => reactionPosition;
    public float EvaporatedWater => evaporatedWater;
    public float FatAmount => butterAmount + oilAmount + renderedFatAmount;
    public float TotalLiquidAmount => FatAmount + waterAmount;
    public float WaterDepth => Depth(waterAmount, waterLiquid);
    public float FatDepth => Depth(butterAmount, butterLiquid) + Depth(oilAmount, oilLiquid) +
                             Depth(renderedFatAmount, renderedFatLiquid);
    public bool HasWater => waterAmount > 0.001f;
    public bool HasFat => FatAmount > 0.001f;
    public bool MixedWaterAndFat => HasWater && HasFat;
    public bool HasBastingButter => butterAmount >= minBastingButter &&
                                    FatDepth > 0f && level <= 0.06f &&
                                    WaterDepth <= 0.002f;

    // Basting is an active finishing technique in a shallow layer of fat.
    public bool IsBasting => HasBastingButter && FatTemperature >= 100f &&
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
        PanLiquidArt.Setup(this);
        if(key==Key.K)FryerBasket.Install(this);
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
        thermal.Initialize(temperature,waterAmount,FatAmount,WaterMaximumTemperature,FatMaximumTemperature);
        waterField.SetUniform(WaterDepth);
        fatField.SetUniform(FatDepth);
        reactionPosition = transform.position;
        impactPosition = transform.position;
        lastWaterFlavorPoint=lastFatFlavorPoint=transform.position;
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
        liquid = HasFat ? DominantFat : HasWater ? waterLiquid : null;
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
            if (HasWater && !HasFat && !ShallowProfileExudate)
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
        float target=TargetTemperature;
        // A boiling water thermostat needs modest metal headroom to deliver
        // latent heat at 100 C. Lower settings remain 85/95 C.
        if(on&&HasWater&&!HasFat&&!ShallowProfileExudate&&heatLevel==HeatIntensity.High)target+=6f;
        thermal.Advance(ref temperature,PanHeatCapacity,waterAmount,FatHeatCapacity,
            WaterMaximumTemperature,FatMaximumTemperature,target,speed,on,dt,MixtureHeatCapacity);

        UpdateEvaporation(dt);
        waterField.MatchMean(WaterDepth);
        fatField.MatchMean(FatDepth);
        waterField.Advance(dt,13f);
        fatField.Advance(dt,Mathf.Lerp(5f,12f,Mathf.InverseLerp(30f,130f,FatTemperature)));
        if(CookerGameFlow.IsFreeCooking&&flavorState!=null)flavorState.DissolveNativeWater(dt);
        impactCooldown=Mathf.Max(0f,impactCooldown-dt);
        impactAge+=dt;
        impactIntensity*=Mathf.Exp(-2.2f*dt);
        wetThisFrame.Clear();
        RefreshVisuals();

        var foods = FoodState.All.ToArray();
        foreach (var food in foods)
        {
            if (food == null) continue;
            if (Contains(food))
            {
                int down=food.DownSide();
                Vector3 contact=food.transform.TransformPoint(FoodState.Sides[down]*.5f);
                Vector3 local=transform.InverseTransformPoint(contact);
                float depth=LocalWaterDepth(local.x,local.z)+LocalFatDepth(local.x,local.z);
                if(depth>.002f && contact.y<=Bottom+depth+ContactTolerance)
                {
                    wetThisFrame.Add(food);
                    if(!wetLastFrame.Contains(food))
                    {
                        float strength=Mathf.Clamp01(food.amount/180f)*Mathf.InverseLerp(.002f,.065f,depth);
                        NotifyLiquidImpact(contact,strength,true);
                        if(ContactTemperatureAt(contact)>95f) StimulateReaction(contact,strength*.32f);
                    }
                }
            }
            if (Contains(food) && food.TryBeginCooking())
            {
                bool sauce=CookerGameFlow.IsFreeCooking;
                int side=sauce?food.DownSide():0;
                float before=sauce?food.browning[side]:0;
                LiquidData contact=sauce?LiquidAtSide(food,side):null;
                foreach (var rule in rules)
                    rule.Apply(food, this, dt);
                if(sauce&&food&&food.data&&food.amount>.001f)
                {
                    if(food.browning[side]>before+.000001f)FlavorState.ObserveCookedContact(food,side,before,contact,dt);
                    ReleaseProfileAroma(food,side,dt);
                    TransferBasteFlavor(food,side,dt);
                }
            }
        }
        wetLastFrame.Clear();
        foreach(var food in wetThisFrame)wetLastFrame.Add(food);
    }

    void ReleaseProfileAroma(FoodState food,int side,float dt)
    {
        var profile=food.PhysicalProfile;
        if(profile==null||!food.edible||profile.aromaticReleaseRate<=0||food.AvailableAromaticFlavorBasisGrams<=0||!Touches(food,side))return;
        Vector3 point=food.transform.TransformPoint(FoodState.Sides[side]*.5f);
        point.y=Mathf.Max(point.y,Bottom+.001f);
        var mixture=GetComponent<PanMixture>();
        // Honor the actual contacted lower water/fat face first; only use
        // a reachable adjacent film when that face directly touches metal.
        LiquidData nativePhase=LiquidAtSide(food,side);
        float carrierTemp=temperature;
        bool native=nativePhase!=null;
        if(native)carrierTemp=LiquidTemperature(nativePhase);
        else native=TryLiquidTemperatureAt(point,out carrierTemp,out nativePhase);
        if(mixture&&mixture.TryTemperatureAt(point,out float mixedTemp))carrierTemp=mixedTemp;
        float heat=Mathf.InverseLerp(profile.aromaticReleaseStartTemperature,profile.aromaticReleaseStartTemperature+40f,
            Mathf.Min(food.surfaceTemp[side],carrierTemp));
        float basis=Mathf.Min(food.AvailableAromaticFlavorBasisGrams,
            food.InitialFlavorBasisGrams*profile.aromaticReleaseRate*heat*dt);
        if(basis<=.000001f)return;
        TasteLoad load=food.data.taste.Load.Scale(basis);
        // Prefer actual reachable compositional sauce. It alone determines
        // whether its region is a real wet carrier. A dry/remote/full patch
        // cannot gain flavor from a nearby ingredient.
        bool accepted=mixture&&mixture.TryAcceptFlavor(point,profile.stableId,load,basis);
        if(!accepted&&native)
        {
            bool fat=nativePhase!=waterLiquid;
            if((fat?FatAmount:waterAmount)>.001f)
            {
                NativeFlavor(fat).Add(profile.stableId,load,basis);
                if(fat)lastFatFlavorPoint=point;else lastWaterFlavorPoint=point;
                accepted=true;
            }
        }
        if(accepted)food.RemoveAromaticFlavorBasis(basis);
    }

    void TransferBasteFlavor(FoodState food,int down,float dt)
    {
        if(fatFlavor==null||fatFlavor.IsEmpty||!IsBastingFood(food)||!food.edible||FatAmount<=.001f||!Contains(food))return;
        // Active butter baste circulates a finite equivalent amount of the
        // real fat phase. Only its dissolved flavor load retained by the
        // food transfers; the circulating oil/butter grams remain in the
        // pan (existing basting path does not conjure extra edible mass).
        float fraction=Mathf.Clamp01(1.5f*dt/FatAmount);
        if(fraction<=0)return;
        FlavorLedger offered=fatFlavor.Preview(fraction);
        if(!offered.IsEmpty&&FoodInfusion.Receive(food,down^1,offered))
            fatFlavor.Take(fraction);
    }

    // Both poured and melted liquids use the same mass and capacity contract.
    // Return the amount accepted; callers retain any unaccepted supply.
    public float AddLiquid(LiquidData source, float grams, float sourceTemperature, Vector3 contactPoint, bool pouring=true)
    {
        EnsureMixture();
        if (source == null || grams <= 0f || float.IsNaN(grams)||float.IsInfinity(grams)||float.IsNaN(sourceTemperature)||float.IsInfinity(sourceTemperature)||
            (source != butterLiquid && source != oilLiquid && source != waterLiquid && source != renderedFatLiquid)) return 0f;

        float freeDepth = FreeLiquidDepth;
        // Treat floating-point surface-depth residue as full, not as room
        // for an invisible trace of fat to leave the solid ingredient.
        if (freeDepth <= 0.0000001f) return 0f;
        float accepted = Mathf.Min(grams, freeDepth / DepthPerGram(source));
        if (accepted <= 0.000001f) return 0f;

        float oldTemperature = HasFat?FatTemperature:HasWater?WaterTemperature:temperature;
        bool waterIntoFat = source == waterLiquid && HasFat;
        bool fatIntoWater = source != waterLiquid && HasWater;
        bool butterIntoOil = source == butterLiquid && (oilAmount + renderedFatAmount) > .001f;
        bool oilIntoButter = (source == oilLiquid || source == renderedFatLiquid) && butterAmount > 0f;

        // A cold addition mixes only with its actual receiving phase.
        // Metal remains hot until subsequent finite conduction.
        if(source==waterLiquid)
            thermal.AddWater(waterAmount,accepted,Mathf.Clamp(sourceTemperature,-5f,WaterMaximumTemperature));
        else
        {
            float specific=MixBatch.SpecificHeat(source==butterLiquid?MixIngredient.Butter:
                source==oilLiquid?MixIngredient.Oil:MixIngredient.RenderedFat);
            thermal.AddFat(FatHeatCapacity,accepted*specific,Mathf.Clamp(sourceTemperature,-5f,220f));
        }

        if (source == butterLiquid) butterAmount += accepted;
        else if (source == oilLiquid) oilAmount += accepted;
        else if (source == renderedFatLiquid) renderedFatAmount += accepted;
        else waterAmount += accepted;

        Vector3 local=transform.InverseTransformPoint(contactPoint);
        if(source==waterLiquid)waterField.Deposit(Depth(accepted,source),local.x,local.z);
        else fatField.Deposit(Depth(accepted,source),local.x,local.z);
        RefreshMixture();
        // Bottle impact is reactive even when cold; melting/rendering grows
        // a quiet local puddle instead of throwing a splash for every gram.
        if(pouring)NotifyLiquidImpact(contactPoint,Mathf.Clamp01(.14f+accepted*.025f),false);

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

    public float AddProfileReleasedWater(float grams,float sourceTemperature,Vector3 contactPoint)
    {
        float accepted=AddLiquid(waterLiquid,grams,sourceTemperature,contactPoint,false);
        profiledExudedWater=Mathf.Min(waterAmount,profiledExudedWater+accepted);
        return accepted;
    }
    void DebitProfileExudate(float removed,float previousWater)
    {
        if(previousWater>0&&removed>0)profiledExudedWater*=Mathf.Clamp01(1f-removed/previousWater);
        if(waterAmount<=.000001f)profiledExudedWater=0;
    }

    const float ScoopRadius=.23f;
    bool ScoopLocation(Vector3 point,out Vector3 local)
    {
        local=transform.InverseTransformPoint(point);
        return new Vector2(local.x,local.z).magnitude<.48f&&
            point.y>=Bottom-.005f&&point.y<=LiquidSurfaceY+1.2f;
    }

    // The fat phase floats above water. Expose individual phase operations
    // for intentional stirring, and a top-phase default for ordinary scooping.
    public NativePanPortion PreviewNativePhase(float requested,Vector3 point,bool fat)
    {
        EnsureMixture();
        if(float.IsNaN(requested)||float.IsInfinity(requested)||requested<=0f||
            !ScoopLocation(point,out Vector3 local))return default;
        float total=fat?FatAmount:waterAmount,depth=fat?FatDepth:WaterDepth;
        if(total<=.000001f||depth<=.0000001f)return default;
        var field=fat?fatField:waterField;
        if(field.Sample(local.x,local.z)<VisibleFilmDepth)return default;
        float localDepth=field.AvailableDepth(local.x,local.z,ScoopRadius);
        float mass=Mathf.Min(requested,Mathf.Min(total,total*localDepth/depth));
        if(mass<=.000001f)return default;
        float ratio=mass/total;
        FlavorLedger flavor=PreviewNativeFlavor(fat,ratio);
        if(!fat)return new NativePanPortion(mass,0,0,0,LiquidTemperature(waterLiquid),flavor);
        return new NativePanPortion(0,oilAmount*ratio,butterAmount*ratio,
            renderedFatAmount*ratio,LiquidTemperature(DominantFat),flavor);
    }

    public NativePanPortion PreviewNativeLiquid(float requested,Vector3 point)
    {
        var fat=PreviewNativePhase(requested,point,true);
        return fat.Mass>.000001f?fat:PreviewNativePhase(requested,point,false);
    }

    public NativePanPortion ExtractNativePhase(float requested,Vector3 point,bool fat)
    {
        var preview=PreviewNativePhase(requested,point,fat);
        if(preview.Mass<=.000001f)return default;
        float total=fat?FatAmount:waterAmount,depth=fat?FatDepth:WaterDepth;
        Vector3 local=transform.InverseTransformPoint(point);
        var field=fat?fatField:waterField;
        float volume=depth*preview.Mass/total;
        float actual=field.Withdraw(volume,local.x,local.z,ScoopRadius);
        if(actual<=0f)return default;
        var portion=preview.Scaled(Mathf.Clamp01(actual/Mathf.Max(.000000001f,volume)));
        var flavor=ExtractNativeFlavor(fat,portion.Mass/total);
        portion=new NativePanPortion(portion.Water,portion.Oil,portion.Butter,portion.RenderedFat,portion.Temperature,flavor);
        float previousWater=waterAmount;
        waterAmount-=portion.Water;oilAmount-=portion.Oil;
        DebitProfileExudate(portion.Water,previousWater);
        butterAmount-=portion.Butter;renderedFatAmount-=portion.RenderedFat;
        RefreshMixture();
        thermal.ClearEmpty(waterAmount,FatHeatCapacity);
        DepositDryNativeResidue(fat);
        waterField.MatchMean(WaterDepth);
        fatField.MatchMean(FatDepth);
        RefreshVisuals();
        return portion;
    }

    public NativePanPortion ExtractNativeLiquid(float requested,Vector3 point)
    {
        var fat=PreviewNativePhase(requested,point,true);
        return ExtractNativePhase(requested,point,fat.Mass>.000001f);
    }

    // Actual accepted composition changes the pan's thermal load and splash
    // response without treating bound water as a free native liquid.
    public void RegisterMixtureInput(float mass,float sourceTemperature,float waterMass,
                                     float existingMixtureMass,Vector3 point,bool pouring=true)
    {
        if(mass<=0f)return;
        EnsureMixture();
        // The accepted MixBatch already owns its incoming sensible heat.
        // No second instantaneous average with the cookware.
        float oldTemperature=HasFat?FatTemperature:temperature;
        if(pouring&&waterMass>.001f)
        {
            NotifyLiquidImpact(point,Mathf.Clamp01(.08f+waterMass*.025f),false);
            if(HasFat)
                StimulateReaction(point,waterMass*.045f*Mathf.InverseLerp(90f,170f,oldTemperature));
        }
    }

    public float AddMeltedIngredient(float grams, IngredientData ingredient,
                                     float sourceTemperature, Vector3 contactPoint)
    {
        if (ingredient == null || ingredient.meltedLiquid == null) return 0f;
        return AddLiquid(ingredient.meltedLiquid, grams, sourceTemperature, contactPoint,false);
    }

    // Rendering solid fat enters the same conserved liquid capacity as
    // oil and butter. The ingredient keeps whatever cannot fit in the vessel.
    // The slot is configured lazily from the ingredient's LiquidData asset.
    public float AddRenderedFat(LiquidData source, float grams, float sourceTemperature, Vector3 contactPoint)
    {
        if (source == null || grams <= 0f ||
            source == waterLiquid || source == oilLiquid || source == butterLiquid) return 0f;
        if (renderedFatLiquid != null && renderedFatLiquid != source && renderedFatAmount > .001f)
            return 0f;
        renderedFatLiquid = source;
        return AddLiquid(source, grams, sourceTemperature, contactPoint,false);
    }

    void NotifyLiquidImpact(Vector3 point,float strength,bool discrete)
    {
        if(strength<=0f)return;
        if(!discrete && impactCooldown>0f)return;
        impactCooldown=.095f;
        Vector3 local=transform.InverseTransformPoint(point);
        float radius=new Vector2(local.x,local.z).magnitude;
        if(radius>.455f){local.x*=.455f/radius;local.z*=.455f/radius;}
        impactPosition=transform.TransformPoint(local);
        impactIntensity=Mathf.Clamp01(Mathf.Max(impactIntensity*.5f,strength));
        impactAge=0f;impactSequence++;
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

        float simmer = Mathf.InverseLerp(85f, 100f, WaterTemperature);
        float steam = HasFat ? Mathf.InverseLerp(100f,175f,FatTemperature)*Mathf.InverseLerp(60f,95f,WaterTemperature) : 0f;
        float rate = ordinaryEvaporationRate * simmer + hotFatEvaporationRate * steam;
        float evaporated = thermal.Evaporate(waterAmount,FatHeatCapacity,rate*dt,steam>0f);
        if (evaporated <= 0f) return;

        float previousWater=waterAmount;
        waterAmount -= evaporated;
        DebitProfileExudate(evaporated,previousWater);
        evaporatedWater += evaporated;
        thermal.ClearEmpty(waterAmount,FatHeatCapacity);
        DepositDryNativeResidue(false);
        if (steam > 0f)
            StimulateReaction(reactionIntensity > 0.02f ? reactionPosition : transform.position,
                evaporated * 0.035f);
        RefreshMixture();
    }

    void RefreshVisuals()
    {
        UpdateLayer(ref waterVisual, "Water layer", WaterDepth, 0f, waterLiquid);
        UpdateLayer(ref fatVisual, "Fat layer", FatDepth, WaterDepth, DominantFat);
        if(waterVisual)
        {
            Renderer waterRenderer=waterVisual.GetComponent<Renderer>();
            float fondTint=waterFlavor?.FondTint(waterAmount)??0;
            if(ShowingTraceExudate||fondTint>0)
            {
                waterProperties??=new MaterialPropertyBlock();
                // Real tiny self-exuded film, not an opaque gray puddle.
                // Coverage and height still come from the conserved field.
                float alpha=Mathf.Lerp(.065f,.20f,Mathf.InverseLerp(.00005f,.003f,WaterDepth));
                Color tint=new Color(.78f,.81f,.80f,alpha);
                if(fondTint>0)
                {
                    if(!ShowingTraceExudate)alpha=Mathf.Max(.22f,alpha);
                    tint=Color.Lerp(tint,new Color(.48f,.27f,.11f,alpha+.22f*fondTint),fondTint);
                }
                waterProperties.SetColor("_BaseColor",tint);
                waterProperties.SetFloat("_Smoothness",fondTint>0?.68f:.94f);
                waterRenderer.SetPropertyBlock(waterProperties);
            }
            else waterRenderer.SetPropertyBlock(null);
        }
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
            // Thin films reveal the cast-iron surface; deeper oil becomes
            // more saturated. Specular is alpha-weighted on the materials.
            blended.a*=Mathf.Lerp(.58f,1f,Mathf.InverseLerp(.002f,.025f,FatDepth));
            fatProperties.SetColor("_BaseColor", blended);
            // Only a fond-bearing pan gets the less reflective beef-fat
            // layer; untouched legacy cooking retains its existing values.
            if(flavorState!=null&&flavorState.FondCount>0&&renderedFatAmount>0)
            {
                float renderedShare=renderedFatAmount/Mathf.Max(.001f,coloredMass);
                blended.a*=Mathf.Lerp(1f,.77f,renderedShare);
                fatProperties.SetColor("_BaseColor",blended);
                fatProperties.SetFloat("_Smoothness",Mathf.Lerp(.80f,.58f,renderedShare));
            }
            else if(renderer.sharedMaterial&&renderer.sharedMaterial.HasProperty("_Smoothness"))
                fatProperties.SetFloat("_Smoothness",renderer.sharedMaterial.GetFloat("_Smoothness"));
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
            PanLiquidArt.Apply(go);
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

        // Each layer owns its local height mesh, rather than a full-vessel disk
        // that appeared as soon as the first drop melted.
        PanLiquidArt.UpdateLayer(visual.gameObject,this,visualName=="Fat layer");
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
        float depth=LocalWaterDepth(localPoint.x,localPoint.z)+LocalFatDepth(localPoint.x,localPoint.z);
        return insideHorizontal && depth>VisibleFilmDepth &&
            point.y>=Bottom-ContactTolerance && point.y<=Bottom+Mathf.Min(maxLiquidLevel,depth);
    }

    public LiquidData LiquidAtSide(FoodState food, int side)
    {
        if (!Submerged(food, side)) return null;
        Vector3 point = food.transform.TransformPoint(FoodState.Sides[side] * 0.5f);
        // Water forms the lower phase; oil and melted butter form the upper fat phase.
        Vector3 local=transform.InverseTransformPoint(point);
        float water=LocalWaterDepth(local.x,local.z),fat=LocalFatDepth(local.x,local.z);
        if(water>VisibleFilmDepth && point.y<=Bottom+water)
        {
            if(ShallowProfileWater&&water<SearableLocalExudateDepth&&side==food.DownSide()&&OnBottom(food))
                return fat>VisibleFilmDepth?DominantFat:null;
            return waterLiquid;
        }
        return fat>VisibleFilmDepth?DominantFat:water>VisibleFilmDepth?waterLiquid:null;
    }

    public float LiquidTemperature(LiquidData contact) =>
        contact == null ? temperature :
        contact == waterLiquid ? WaterTemperature : FatTemperature;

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
               bounds.min.y <= Mathf.Max(LiquidSurfaceY,LocalLiquidSurfaceY(f.transform.position)) + ContactTolerance;
    }

    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        int x = 10 + (key == Key.H ? 0 : key == Key.J ? 250 : 500);
        string basting = HasBastingButter ? (IsBasting ? " | BASTING" : " | Hold B") : "";
        GUI.Label(new Rect(x, 10, 250, 24),
            $"{name} body {temperature:0}°C | {key}: {(on ? heatLevel.ToString() : "Off")}{basting}");
        string contents = "";
        if (oilAmount > 0.1f) contents += $"Oil {oilAmount:0}g ";
        if (butterAmount > 0.1f) contents += $"Butter {butterAmount:0}g ";
        if (renderedFatAmount > 0.1f) contents += $"Fat {renderedFatAmount:0.0}g ";
        if (HasFat) contents += $"@ {FatTemperature:0}°C ";
        if (waterAmount > 0.1f) contents += $"Water {waterAmount:0}g @ {WaterTemperature:0}°C ";
        if(!string.IsNullOrEmpty(MixtureSummary))contents+=MixtureSummary;
        if (contents.Length == 0) contents = "Dry";
        if (reactionIntensity > 0.25f) contents += " | ! SPLASH";
        GUI.Label(new Rect(x, 32, 250, 24), contents);
        if(CookerGameFlow.IsFreeCooking)
        {
            int y=54;
            string fatNote=NativeFlavorDescription(true),waterNote=NativeFlavorDescription(false);
            if(!string.IsNullOrEmpty(fatNote)){GUI.Label(new Rect(x,y,250,22),fatNote);y+=21;}
            if(!string.IsNullOrEmpty(waterNote)){GUI.Label(new Rect(x,y,250,22),waterNote);y+=21;}
            if(flavorState!=null&&flavorState.FondCount>0)GUI.Label(new Rect(x,y,250,22),flavorState.DescribeFond());
        }
    }
}
