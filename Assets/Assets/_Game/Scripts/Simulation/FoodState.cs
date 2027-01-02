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

    // Double extensive ledgers prevent thousands of tiny accepted packets
    // drifting by float subtraction from a 100+ gram solid. The public
    // amount remains the existing float gameplay/geometry interface.
    [SerializeField, HideInInspector] double initialWaterGrams=-1,remainingWaterGrams,evaporatedWaterGrams,releasedWaterGrams;
    [SerializeField, HideInInspector] double profileNonWaterMass=-1;
    [SerializeField, HideInInspector] double initialFlavorBasisGrams,flavorBasisGrams,releasedFlavorBasisGrams;
    [SerializeField, HideInInspector] float softening;
    [SerializeField, HideInInspector] float[] burn=new float[6];
    [SerializeField, HideInInspector] float[] profileFaceHeatFractions;
    [SerializeField, HideInInspector] bool ovenEntered,ovenWaterOwned;
    [SerializeField, HideInInspector] float ovenProgress,ovenExpansion=1f,ovenSpecificHeat=3.6f;
    // Potential drip credit, not material. Small offers accumulate to the
    // existing MixBatch physical epsilon before an accepted source debit.
    [SerializeField, HideInInspector] float ovenWaterOffer,ovenFatOffer,ovenMeltOffer;
    public float QueueOvenDrip(int channel,float request,float available)
    {
        if(request<=0||available<=0)return 0;
        float pending=channel==0?ovenWaterOffer:channel==1?ovenFatOffer:ovenMeltOffer;
        pending=Mathf.Min(available,.25f,pending+request);
        if(channel==0)ovenWaterOffer=pending;else if(channel==1)ovenFatOffer=pending;else ovenMeltOffer=pending;
        return pending>=.012f||available<=.012f&&pending>=available-.000001f?pending:0;
    }
    public void DebitOvenDrip(int channel,float accepted)
    {
        if(accepted<=0)return;
        if(channel==0)ovenWaterOffer=Mathf.Max(0,ovenWaterOffer-accepted);
        else if(channel==1)ovenFatOffer=Mathf.Max(0,ovenFatOffer-accepted);
        else ovenMeltOffer=Mathf.Max(0,ovenMeltOffer-accepted);
    }
    public bool HasOvenHistory=>ovenEntered;
    public float BakingProgress=>Mathf.Clamp01(ovenProgress);
    public bool UsesConservedFlavorBasis=>PhysicalProfile!=null||ovenWaterOwned;
    bool UsesConservedThermalShell=>PhysicalProfile!=null||ovenEntered;
    public float OvenSpecificHeat=>PhysicalProfile!=null?PhysicalProfile.specificHeat:ovenSpecificHeat;
    public float OvenExpansion=>Mathf.Max(1f,ovenExpansion);
    public void InitializeOvenThermal(float specificHeat,bool composite)
    {
        if(data==null||amount<=0)return;
        if(!ovenEntered)
        {
            ovenEntered=true;ovenExpansion=1f;
            if(profileFaceHeatFractions==null||profileFaceHeatFractions.Length!=6)InitializeProfileHeatFractions();
        }
        ovenSpecificHeat=Mathf.Max(.1f,specificHeat);
        if(PhysicalProfile!=null){InitializePhysical();return;}
        if(composite)return; // MixBatch, never a second solid water ledger.
        if(!ovenWaterOwned)
        {
            ovenWaterOwned=true;InitializeFat();
            initialWaterGrams=System.Math.Max(0,(double)amount*Mathf.Clamp01(data.water));
            remainingWaterGrams=initialWaterGrams;profileNonWaterMass=System.Math.Max(0,amount-initialWaterGrams);
            initialFlavorBasisGrams=Mathf.Max(0,amount-(HasRenderableFat?remainingFatGrams:0f));
            flavorBasisGrams=initialFlavorBasisGrams;
            evaporatedWaterGrams=releasedWaterGrams=releasedFlavorBasisGrams=0;
        }
    }
    public void SetOvenProgress(float value)=>ovenProgress=Mathf.Max(ovenProgress,Mathf.Clamp01(value));
    public void AddOvenBurn(int side,float increment)
    {
        if(!ovenEntered||side<0||side>=6||increment<=0)return;
        if(burn==null||burn.Length!=6)burn=new float[6];
        burn[side]=Mathf.Clamp01(burn[side]+increment);
    }
    public void AdjustOvenPortionMass(float newMass,float shrink=.45f)
    {
        if(!ovenEntered||newMass<0||newMass>amount)return;
        float old=amount;amount=newMass;ShrinkForLostMass(old,shrink);
    }
    public void ApplyOvenExpansion(float target)
    {
        if(!ovenEntered||target<=ovenExpansion||target>1.5f)return;
        var rend=GetComponent<Renderer>();float bottom=rend!=null?rend.bounds.min.y:transform.position.y;
        Vector3 size=transform.localScale;size.y*=target/Mathf.Max(1f,ovenExpansion);transform.localScale=size;
        ovenExpansion=target;
        if(rend!=null)transform.position+=Vector3.up*(bottom-rend.bounds.min.y);
    }
    // Effective surface shell thickness remains below the cutter's 15mm
    // minimum piece width, keeping extensive face capacities finite when
    // the same piece is cut repeatedly in different directions.
    const float ProfileShellDepth=.00225f;
    public float ProfileFaceHeatFraction(int side)
    {
        if(side<0||side>=6)return 0;
        InitializePhysical();
        if(UsesConservedThermalShell)
        {
            if(profileFaceHeatFractions==null||profileFaceHeatFractions.Length!=6)InitializeProfileHeatFractions();
            return profileFaceHeatFractions[side];
        }
        return ShellHeatCapacity*TasteCookingLedger.MassShare(transform.lossyScale,side);
    }
    public float ProfileCoreHeatFraction
    {
        get {float shell=0;for(int side=0;side<6;side++)shell+=ProfileFaceHeatFraction(side);return Mathf.Max(.001f,1f-shell);}
    }
    public float ProfileSensibleHeatJoules
    {
        get
        {
            if(!UsesConservedThermalShell)return 0;
            float mean=ProfileCoreHeatFraction*core;
            for(int side=0;side<6;side++)mean+=ProfileFaceHeatFraction(side)*surfaceTemp[side];
            return amount*OvenSpecificHeat*mean;
        }
    }
    void InitializeProfileHeatFractions()
    {
        Vector3 size=transform.lossyScale;
        float area=Mathf.Max(.000001f,IngredientPhysicalPolicy.TotalArea(size));
        float volume=Mathf.Max(.000000001f,Mathf.Abs(size.x*size.y*size.z));
        profileFaceHeatFractions=new float[6];
        for(int i=0;i<6;i++)
        {
            float face=IngredientPhysicalPolicy.Area(size,i);
            profileFaceHeatFractions[i]=Mathf.Min(ShellHeatCapacity*face/area,ProfileShellDepth*face/volume);
        }
    }
    public IngredientPhysicalProfile PhysicalProfile=>data!=null?data.PhysicalProfile:null;
    public float InitialWaterGrams {get{InitializePhysical();return (float)System.Math.Max(0,initialWaterGrams);}}
    public float RemainingWaterGrams {get{InitializePhysical();return (float)remainingWaterGrams;}}
    public float EvaporatedWaterGrams {get{InitializePhysical();return (float)evaporatedWaterGrams;}}
    public float ReleasedWaterGrams {get{InitializePhysical();return (float)releasedWaterGrams;}}
    public float AvailableWaterGrams {get{InitializePhysical();return UsesConservedFlavorBasis?
        (float)System.Math.Max(0,remainingWaterGrams-initialWaterGrams*Mathf.Clamp01(PhysicalProfile!=null?PhysicalProfile.waterRetentionFraction:.40f)):0;}}
    public float Softening=>Mathf.Clamp01(softening);
    public float Burn(int side)=>burn!=null&&side>=0&&side<burn.Length?Mathf.Clamp01(burn[side]):0;
    public float InitialFlavorBasisGrams{get{InitializePhysical();return UsesConservedFlavorBasis?(float)initialFlavorBasisGrams:amount;}}
    public float FlavorBasisGrams{get{InitializePhysical();return UsesConservedFlavorBasis?(float)flavorBasisGrams:amount;}}
    public float ReleasedFlavorBasisGrams{get{InitializePhysical();return (float)releasedFlavorBasisGrams;}}
    public float AvailableAromaticFlavorBasisGrams{get{InitializePhysical();return PhysicalProfile!=null&&PhysicalProfile.aromaticReleaseRate>0?
        (float)System.Math.Min(flavorBasisGrams,System.Math.Max(0,initialFlavorBasisGrams*PhysicalProfile.aromaticReleaseFraction-releasedFlavorBasisGrams)):0;}}
    public float CookingFlavorBasisGrams=>UsesConservedFlavorBasis?InitialFlavorBasisGrams:amount;
    public float FreshCutMoisture=>UsesConservedFlavorBasis?(PhysicalProfile!=null?PhysicalProfile.initialSurfaceMoisture:.3f)*
        (InitialWaterGrams>.001f?Mathf.Clamp01(RemainingWaterGrams/InitialWaterGrams):0f):.3f;

    // Lazy because runtime supplies assign data/amount after AddComponent.
    // Unity clones carry the parent ledger until the cut partitions it.
    public void InitializePhysical()
    {
        var p=PhysicalProfile;
        if(p==null||amount<=0)return;
        if(initialWaterGrams>=0)
        {
            if(profileNonWaterMass<0)profileNonWaterMass=System.Math.Max(0,amount-remainingWaterGrams);
            return;
        }
        InitializeFat();
        initialWaterGrams=System.Math.Max(0,(double)amount*Mathf.Clamp01(data.water));
        profileNonWaterMass=System.Math.Max(0,amount-initialWaterGrams);
        remainingWaterGrams=initialWaterGrams;
        initialFlavorBasisGrams=Mathf.Max(0,amount-(HasRenderableFat?remainingFatGrams:0f));
        flavorBasisGrams=initialFlavorBasisGrams;
        evaporatedWaterGrams=releasedWaterGrams=releasedFlavorBasisGrams=0;
        softening=0;burn=new float[6];InitializeProfileHeatFractions();
        edible=p.edible;allowSeasoning=p.allowSeasoning;
        if(moisture!=null)for(int i=0;i<moisture.Length;i++)moisture[i]=p.initialSurfaceMoisture;
    }

    // Only actual lost water changes solid mass. For a released fraction call
    // this AFTER the destination accepts it; rejected/full vessels retain it.
    // Water is flavor-neutral in phase 1; retained extensive taste concentrates.
    public float RemoveProfileWater(float requested,bool released)
    {
        InitializePhysical();
        if(!UsesConservedFlavorBasis||requested<=0||float.IsNaN(requested)||float.IsInfinity(requested))return 0;
        float actual=Mathf.Min(requested,AvailableWaterGrams,amount);
        if(actual<=0)return 0;
        float previous=amount;
        remainingWaterGrams-=actual;
        if(released)releasedWaterGrams+=actual;else evaporatedWaterGrams+=actual;
        amount=(float)System.Math.Max(0,profileNonWaterMass+remainingWaterGrams);
        if(initialWaterGrams>.001f)juice=Mathf.Clamp01((float)(remainingWaterGrams/initialWaterGrams));
        ShrinkForLostMass(previous,PhysicalProfile!=null?PhysicalProfile.shrinkMultiplier:.65f);
        return actual;
    }

    // Flavor extent is separate from food grams. Phase 2 must debit only the
    // amount an actual receiving liquid accepts; no unbacked self-infusion.
    public float RemoveAromaticFlavorBasis(float requested)
    {
        if(requested<=0||float.IsNaN(requested)||float.IsInfinity(requested)||PhysicalProfile==null)return 0;
        float actual=Mathf.Min(requested,AvailableAromaticFlavorBasisGrams);
        flavorBasisGrams-=actual;releasedFlavorBasisGrams+=actual;return actual;
    }
    public void AdvanceProfileSoftening(float dt)
    {
        var p=PhysicalProfile;if(p==null||dt<=0)return;
        InitializePhysical();
        // The contacted outer tissue can soften before a thick center.
        // Weight actual shell and core capacities, not a fictional instant
        // uniform whole-piece temperature.
        float exposure=ProfileCoreHeatFraction*IngredientPhysicalPolicy.Exposure(core,p.softeningStartTemperature,p.softeningFullTemperature);
        for(int i=0;i<6;i++)exposure+=ProfileFaceHeatFraction(i)*
            IngredientPhysicalPolicy.Exposure(surfaceTemp[i],p.softeningStartTemperature,p.softeningFullTemperature);
        softening=IngredientPhysicalPolicy.Progress(softening,p.softeningRate,exposure,dt);
    }
    public void AddProfileBurn(int side,float increment)
    {
        if(PhysicalProfile==null||side<0||side>=6||increment<=0)return;
        if(burn==null||burn.Length!=6)burn=new float[6];
        burn[side]=Mathf.Clamp01(burn[side]+increment);
    }
    public void RemoveProfileMelted(float actual)
    {
        InitializePhysical();
        if(!UsesConservedFlavorBasis||actual<=0||amount<=0)return;
        float fraction=Mathf.Clamp01(actual/amount);
        double water=remainingWaterGrams*fraction;
        remainingWaterGrams-=water;releasedWaterGrams+=water;
        profileNonWaterMass=System.Math.Max(0,profileNonWaterMass-(actual-water));
        amount=(float)System.Math.Max(0,profileNonWaterMass+remainingWaterGrams);
        double flavor=flavorBasisGrams*fraction;
        flavorBasisGrams-=flavor;releasedFlavorBasisGrams+=flavor;
    }
    public void RemoveOvenMelted(float actual)
    {
        if(!ovenEntered||actual<=0)return;
        float old=amount;RemoveProfileMelted(actual);
        ShrinkForLostMass(old,PhysicalProfile!=null?PhysicalProfile.shrinkMultiplier:1f);
    }
    void ShrinkForLostMass(float previous,float multiplier)
    {
        if(previous<=.001f||multiplier<=0)return;
        var rend=GetComponent<Renderer>();
        float oldBottom=rend!=null?rend.bounds.min.y:transform.position.y;
        transform.localScale*=Mathf.Pow(Mathf.Max(.001f,amount/previous),multiplier/3f);
        if(rend!=null)transform.position+=Vector3.up*(oldBottom-rend.bounds.min.y);
    }
    void InheritProfileSlice(FoodState source,int axis,float from,float to)
    {
        if(!source.UsesConservedThermalShell)return;
        source.InitializePhysical();
        float fraction=Mathf.Clamp01(to-from);
        ovenEntered=source.ovenEntered;ovenWaterOwned=source.ovenWaterOwned;
        ovenProgress=source.ovenProgress;ovenExpansion=source.ovenExpansion;ovenSpecificHeat=source.ovenSpecificHeat;
        ovenWaterOffer=ovenFatOffer=ovenMeltOffer=0;
        if(source.UsesConservedFlavorBasis)
        {
            initialWaterGrams=source.initialWaterGrams*fraction;
            remainingWaterGrams=source.remainingWaterGrams*fraction;
            profileNonWaterMass=source.HasRenderableFat&&(source.PhysicalProfile==null||!source.PhysicalProfile.uniformRenderFat)?
                System.Math.Max(0,amount-remainingWaterGrams):source.profileNonWaterMass*fraction;
            amount=(float)(profileNonWaterMass+remainingWaterGrams);
            evaporatedWaterGrams=source.evaporatedWaterGrams*fraction;
            releasedWaterGrams=source.releasedWaterGrams*fraction;
            initialFlavorBasisGrams=source.initialFlavorBasisGrams*fraction;
            flavorBasisGrams=source.flavorBasisGrams*fraction;
            releasedFlavorBasisGrams=source.releasedFlavorBasisGrams*fraction;
        }
        softening=source.Softening;juice=source.juice;
        edible=source.edible;allowSeasoning=source.allowSeasoning;
        burn=new float[6];for(int i=0;i<6;i++)burn[i]=source.Burn(i);
        int plus=axis==0?3:axis==1?0:4,minus=axis==0?2:axis==1?1:5;
        if(from>-.499999f)burn[minus]=0;
        if(to<.499999f)burn[plus]=0;
        // The original exterior heat capacity is extensive. Apportion it by
        // actual face cut shares and actual child grams; do not generate a
        // fresh fixed 25% hot shell on every piece. Newly exposed faces take
        // a small capacity from that child's unchanged interior at core T.
        profileFaceHeatFractions=new float[6];
        core=source.core;
        float exterior=0;
        for(int i=0;i<6;i++)
        {
            int faceAxis=i<2?1:i<4?0:2;
            bool negative=i==1||i==2||i==5;
            float share=faceAxis!=axis?fraction:negative?(from<=-.499999f?1f:0f):(to>=.499999f?1f:0f);
            profileFaceHeatFractions[i]=source.amount*source.ProfileFaceHeatFraction(i)*share/Mathf.Max(.000001f,amount);
            exterior+=profileFaceHeatFractions[i];
            surfaceTemp[i]=share>0?source.surfaceTemp[i]:source.core;
        }
        // Valid knife slices have finite width and respect the shell-depth
        // cap. The guard is for malformed zero-width external API calls.
        if(exterior>.95f)
        {
            for(int i=0;i<6;i++)profileFaceHeatFractions[i]*=.95f/exterior;
            exterior=.95f;
        }
        Vector3 childSize=transform.lossyScale;
        float childArea=Mathf.Max(.000001f,IngredientPhysicalPolicy.TotalArea(childSize));
        float childVolume=Mathf.Max(.000000001f,Mathf.Abs(childSize.x*childSize.y*childSize.z));
        float totalTemp=0;
        for(int i=0;i<6;i++)
        {
            bool fresh=(i==minus&&from>-.499999f)||(i==plus&&to<.499999f);
            if(fresh)
            {
                float area=IngredientPhysicalPolicy.Area(childSize,i);
                float addition=Mathf.Min(Mathf.Min(ShellHeatCapacity*area/childArea,ProfileShellDepth*area/childVolume),Mathf.Max(0,.95f-exterior));
                profileFaceHeatFractions[i]=addition;exterior+=addition;surfaceTemp[i]=source.core;
            }
            totalTemp+=surfaceTemp[i];
        }
        temperature=totalTemp/6f;
    }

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
        if (dt <= 0f || data == null || data.canMelt ||
            (PhysicalProfile!=null?!PhysicalProfile.grayBand:data.protein<=.1f||data.starch>=.05f))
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
        InitializePhysical();
        lastCookingFrame = Time.frameCount;
        return true;
    }

    void LateUpdate()
    {
        // Custom ingredients write the shared temperatures/doneness themselves.
        if (customCooking) { RecordDoneness(); return; }
        InitializePhysical();
        // Exactly one thermal step per frame: the pan owns contact heating.
        if (lastCookingFrame != Time.frameCount)
        {
            AdvanceRest(Time.deltaTime);
            for (int i=0;i<6;i++) UpdateVisualOilFilm(i,false,false,Time.deltaTime);
        }
        RecordDoneness();
        AdvanceGrayBand(Time.deltaTime);
        AdvanceProfileSoftening(Time.deltaTime);
        if(ovenEntered&&PhysicalProfile==null)
        {
            float exposure=ProfileCoreHeatFraction*IngredientPhysicalPolicy.Exposure(core,55,89);
            for(int i=0;i<6;i++)exposure+=ProfileFaceHeatFraction(i)*IngredientPhysicalPolicy.Exposure(surfaceTemp[i],55,89);
            softening=IngredientPhysicalPolicy.Progress(softening,.05f,exposure,Time.deltaTime);
        }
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
        if(PhysicalProfile!=null){conduction*=IngredientPhysicalPolicy.CoreFactor(PhysicalProfile);ambientRate*=IngredientPhysicalPolicy.Diffusion(PhysicalProfile);}
        float coreShare=UsesConservedThermalShell?ProfileCoreHeatFraction:CoreHeatCapacity;
        float exchange = coreShare * (1f - Mathf.Exp(-conduction * dt / coreShare));
        float cooling = 1f - Mathf.Exp(-ambientRate * dt);
        float oldCore = core;
        float heatIn = 0f, total = 0f;
        for (int i = 0; i < 6; i++)
        {
            float faceArea = i < 2 ? xz : i < 4 ? yz : xy;
            float flux = (surfaceTemp[i] - oldCore) * exchange;
            heatIn += flux * (UsesConservedThermalShell?ProfileFaceHeatFraction(i):faceArea/area);
            float shellTemperature = surfaceTemp[i] - flux;
            surfaceTemp[i] = Mathf.Lerp(shellTemperature, AmbientTemperature, cooling);
            total += surfaceTemp[i];
        }
        float next = UsesConservedThermalShell?oldCore+heatIn/coreShare:oldCore+heatIn*(ShellHeatCapacity/CoreHeatCapacity);

        // A moist center below boiling spends any excess energy evaporating
        // water rather than jumping past its in-game boiling limit.
        if (data != null && oldCore <= 100f && (PhysicalProfile!=null?PhysicalProfile.moistCoreLimit&&RemainingWaterGrams>amount*.05f:data.water>=.5f))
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
        InitializePhysical();
        InitializeFat();
        if (!HasRenderableFat || grams <= 0f || amount <= .001f) return 0f;
        float lost = Mathf.Min(Mathf.Min(grams, remainingFatGrams), amount);
        if (lost <= 0f) return 0f;
        float oldAmount = amount;
        remainingFatGrams = Mathf.Max(0f, remainingFatGrams - lost);
        if(UsesConservedFlavorBasis)
        {
            profileNonWaterMass=System.Math.Max(0,profileNonWaterMass-lost);
            amount=(float)(profileNonWaterMass+remainingWaterGrams);
        }
        else amount=Mathf.Max(0f,amount-lost);
        fatLeft = RemainingFatFraction;
        ShrinkForLostMass(oldAmount,PhysicalProfile!=null?PhysicalProfile.shrinkMultiplier:1f);
        return lost;
    }

    // A cut piece maps back into the original ingredient coordinates. Split
    // both remaining and original lipid budgets by the integrated mask weight;
    // split non-fat mass by volume. Their sum conserves the parent's mass.
    public void InheritFatSlice(FoodState source, int axis, float from, float to)
    {
        source.InitializePhysical();
        source.InitializeFat();
        InheritGrayBand(source, axis, from, to);
        FatMaskGeometry.Slice(source.fatMaskMin, source.fatMaskSize, axis, from, to,
            out fatMaskMin, out fatMaskSize);
        float volumeRatio = Mathf.Clamp01(to - from);
        if (!source.HasRenderableFat)
        {
            amount = source.amount * volumeRatio;
            InheritProfileSlice(source,axis,from,to);
            return;
        }
        float parentWeight = FatMaskGeometry.Weight(source.fatMaskMin, source.fatMaskSize);
        float ratio = source.PhysicalProfile!=null&&source.PhysicalProfile.uniformRenderFat?volumeRatio:parentWeight > .000001f
            ? Mathf.Clamp01(FatMaskGeometry.Weight(fatMaskMin, fatMaskSize) / parentWeight)
            : volumeRatio;
        initialFatGrams = source.initialFatGrams * ratio;
        remainingFatGrams = source.remainingFatGrams * ratio;
        amount = Mathf.Max(0f, source.amount - source.remainingFatGrams) * volumeRatio + remainingFatGrams;
        fatLeft = RemainingFatFraction;
        InheritProfileSlice(source,axis,from,to);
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
        InitializePhysical();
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
        InitializePhysical();
        if (!allowSeasoning) return;
        var dose = seasonings.Find(d => d.type == s);
        if (dose == null) seasonings.Add(dose = new Dose { type = s });
        dose.sides[side] += amount;
        if(!mirrorOnly && s)
            TasteSeasoning.Add(s.FlavorIngredient,amount*SeasoningData.GramsPerDose,side);
    }
}