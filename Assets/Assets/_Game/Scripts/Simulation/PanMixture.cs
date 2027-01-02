using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// A pressure-free, localized compositional layer for any non-native liquid,
// dry ingredient or mixture. Native water/oil/butter still own their existing
// fields. Every region owns finite real grams, not a recipe-specific prefab.
[RequireComponent(typeof(Pan))]
public sealed class PanMixture : MonoBehaviour
{
    const float Eps=.001f,EquivalentDepthPerGram=.0001f;
    const float InteriorRadius=.475f;
    sealed class Region
    {
        public readonly MixBatch Batch;
        public Vector2 Center;
        public PanMixtureArt Art;
        public Region(Vector2 center,float capacity)
        {
            Center=center;Batch=new MixBatch(capacity);
        }
    }

    readonly List<Region> regions=new();
    Pan pan;
    GrabController grab;
    float evaporated;
    public int RegionCount=>regions.Count;
    public float TotalMass
    {
        get {float sum=0;foreach(var r in regions)sum+=r.Batch.Mass;return sum;}
    }
    public float EvaporatedWater=>evaporated;
    public float Capacity=>pan?pan.maxLiquidLevel/EquivalentDepthPerGram:0f;
    public float Room=>pan?Mathf.Max(0,pan.FreeLiquidDepth/EquivalentDepthPerGram):0f;

    public static PanMixture FindOrAdd(Pan target)
    {
        if(!target)return null;
        var found=target.GetComponent<PanMixture>();
        if(!found)found=target.gameObject.AddComponent<PanMixture>();
        return found;
    }

    void Awake()=>pan=GetComponent<Pan>();

    static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    static float Distance(Vector2 a,Vector2 b)=>(a-b).magnitude;
    Vector2 LocalPoint(Vector3 world)
    {
        var local=transform.InverseTransformPoint(world);
        return new Vector2(local.x,local.z);
    }
    Vector3 WorldPoint(Vector2 local,float y)
    {
        Vector3 p=transform.TransformPoint(new Vector3(local.x,0f,local.y));
        p.y=y;return p;
    }
    static float Radius(float mass)=>Mathf.Min(.46f,.028f+Mathf.Sqrt(Mathf.Max(0f,mass)/360f)*.34f);
    static Vector2 ClampCenter(Vector2 center,float radius)
    {
        float allowed=Mathf.Max(0f,InteriorRadius-radius);
        return center.magnitude>allowed?center.normalized*allowed:center;
    }
    Region RegionAt(Vector2 point,float newRadius=0)
    {
        Region best=null;float score=float.PositiveInfinity;
        foreach(var r in regions)
        {
            if(r.Batch.Mass<=Eps)continue;
            float radius=Radius(r.Batch.Mass)+newRadius;
            float dist=Distance(point,r.Center);
            if(dist>radius+.006f||dist>=score)continue;
            score=dist;best=r;
        }
        return best;
    }

    // The existing native liquid surface remains the receiving surface;
    // compositional material adds only its own actual local visible depth.
    public float SurfaceYAt(Vector3 point)
    {
        if(!pan)return point.y;
        float surface=pan.LocalLiquidSurfaceY(point);
        var r=RegionAt(LocalPoint(point));
        if(r==null)return surface;
        return Mathf.Min(pan.BottomY+pan.maxLiquidLevel,
            surface+RegionThickness(r));
    }

    public float VisualSurfaceYAt(Vector3 point)
    {
        if(!pan)return point.y;
        Vector2 local=LocalPoint(point);
        var r=RegionAt(local);
        if(r!=null&&r.Art&&r.Art.ShowingLiquidFilm)return r.Art.FilmSurfaceY(pan,local);
        return SurfaceYAt(point);
    }

    public bool TryTemperatureAt(Vector3 point,out float temperature)
    {
        temperature=pan?pan.temperature:20f;
        if(!pan)return false;
        Vector2 local=LocalPoint(point);
        if(local.sqrMagnitude>=.48f*.48f)return false;
        var region=RegionAt(local);
        if(region==null)return false;
        temperature=region.Batch.Temperature;return true;
    }

    static float AqueousCarrier(MixBatch batch)=>batch[MixIngredient.Water]+batch[MixIngredient.Acid]+batch[MixIngredient.Milk];
    static float WetCarrier(MixBatch batch)=>AqueousCarrier(batch)+batch[MixIngredient.Oil]+batch[MixIngredient.RenderedFat]+
        batch[MixIngredient.Butter]+batch[MixIngredient.White]+batch[MixIngredient.Yolk];
    public bool HasAqueousCarrierAt(Vector3 center)
    {
        var region=RegionAt(LocalPoint(center));return region!=null&&AqueousCarrier(region.Batch)>.001f;
    }
    public bool TryAcceptFlavor(Vector3 contact,string id,TasteLoad load,double basis=0)
    {
        var region=RegionAt(LocalPoint(contact));
        if(region==null||WetCarrier(region.Batch)<=Eps||region.Batch.Mass<=Eps)return false;
        if(string.IsNullOrWhiteSpace(id)||(FlavorLedger.Units(load)<=0&&basis<=0))return false;
        region.Batch.ExtraFlavor.Add(id,load,basis);return true;
    }

    float RegionThickness(Region region)
    {
        float radius=Radius(region.Batch.Mass);
        Vector3 scale=transform.lossyScale;
        float area=Mathf.PI*Mathf.Max(.001f,radius*Mathf.Abs(scale.x))*
            Mathf.Max(.001f,radius*Mathf.Abs(scale.z));
        // Approximate 1 gram / ml density, compressed visual thickness
        // on the existing authored cooking surface.
        return Mathf.Clamp(region.Batch.Mass*.000001f/area,.002f,.065f);
    }

    void SyncReservation()
    {
        pan.MixtureReservedDepth=TotalMass*EquivalentDepthPerGram;
        if(regions.Count==0){pan.MixtureSummary=null;pan.MixtureHeatCapacity=0;return;}
        float mass=0,temp=0,progress=0,heatCapacity=0;
        foreach(var r in regions)
        {
            float m=r.Batch.Mass;mass+=m;
            temp+=r.Batch.Temperature*m;progress+=r.Batch.CookProgress*m;heatCapacity+=r.Batch.HeatCapacity;
        }
        pan.MixtureHeatCapacity=heatCapacity;
        string label=regions.Count==1?
            (regions[0].Batch.HasSolubleSolids?(regions[0].Batch.SauceViscosity>.5f?"Reduction":"Sauce"):
             regions[0].Batch.Only(MixIngredient.White)?"White":
             regions[0].Batch.Only(MixIngredient.Yolk)?"Yolk":"Mix"):"Mix";
        pan.MixtureSummary=regions.Count==1&&regions[0].Batch.HasSolubleSolids?
            $"{label} {mass:0}g {temp/Mathf.Max(Eps,mass):0}° {100*regions[0].Batch.SolubleConcentration:0}% solids ":
            $"{label} {mass:0}g {temp/Mathf.Max(Eps,mass):0}° {100*progress/Mathf.Max(Eps,mass):0}% ";
    }

    LiquidData FindRenderedFat()
    {
        if(pan.renderedFatLiquid)return pan.renderedFatLiquid;
        foreach(var other in Pan.All)
            if(other&&other.renderedFatLiquid)return other.renderedFatLiquid;
        foreach(var food in FoodState.All)
            if(food&&food.data&&food.data.renderedFat)return food.data.renderedFat;
        return null;
    }

    bool TryNative(MixBatch portion,Vector3 impact,out float accepted)
    {
        accepted=0f;
        LiquidData native=null;
        if(portion.Only(MixIngredient.Water))native=pan.waterLiquid;
        else if(portion.Only(MixIngredient.Oil))native=pan.oilLiquid;
        else if(portion.Only(MixIngredient.Butter))
        {
            // Cold butter from a bowl is still a solid patch. Only warm
            // butter can join the original liquid fat field immediately.
            if(portion.Temperature<30f)return false;
            native=pan.butterLiquid;
        }
        else if(portion.Only(MixIngredient.RenderedFat))
        {
            native=FindRenderedFat();
            if(!native)return false;
            if(pan.renderedFatLiquid&&pan.renderedFatLiquid!=native&&pan.renderedFatAmount>Eps)
                return true;
            pan.renderedFatLiquid=native;
            accepted=pan.AddLiquid(native,portion.Mass,portion.Temperature,impact);
            if(accepted>0&&!portion.ExtraFlavor.IsEmpty)
                pan.AcceptNativeFlavor(true,portion.ExtraFlavor.Preview(accepted/portion.Mass),impact);
            return true;
        }
        else return false;
        // These types still enter native phases (including a zero acceptance
        // when full). A full native pan must not secretly accept a second layer.
        if(native)
        {
            accepted=pan.AddLiquid(native,portion.Mass,portion.Temperature,impact);
            if(accepted>0&&!portion.ExtraFlavor.IsEmpty)
                pan.AcceptNativeFlavor(native!=pan.waterLiquid,portion.ExtraFlavor.Preview(accepted/portion.Mass),impact);
        }
        return true;
    }

    // Synchronous accepted-mass contract. The source remains untouched, even
    // when the destination clips to its physical free volume.
    public float Accept(MixBatch offered,float requested,Vector3 impact)
    {
        if(!pan||offered==null||!Finite(requested)||requested<=Eps||
           !pan.CanReceivePour(impact)||Room<=Eps)return 0;
        float mass=Mathf.Min(requested,Mathf.Min(offered.Mass,Room));
        var portion=offered.Preview(mass);
        if(portion==null||portion.Mass<=Eps)return 0;
        if(TryNative(portion,impact,out float nativeAccepted))return nativeAccepted;
        Vector2 point=LocalPoint(impact);
        var r=RegionAt(point,Radius(portion.Mass)*.5f);
        bool created=r==null;
        if(created)
        {
            r=new Region(ClampCenter(point,Radius(portion.Mass)),Mathf.Max(Capacity,portion.Mass));
            regions.Add(r);
        }
        float oldMass=r.Batch.Mass, before=TotalMass;
        float accepted=r.Batch.Receive(portion,portion.Mass);
        if(accepted<=Eps)
        {
            if(created)regions.Remove(r);
            return 0f;
        }
        float fraction=accepted/portion.Mass;
        r.Center=ClampCenter(Vector2.Lerp(r.Center,point,accepted/Mathf.Max(Eps,oldMass+accepted)),Radius(r.Batch.Mass));
        float aqueous=portion[MixIngredient.Water]+.87f*portion[MixIngredient.Milk]+
            .88f*portion[MixIngredient.White]+.48f*portion[MixIngredient.Yolk]+.9f*portion[MixIngredient.Acid];
        pan.RegisterMixtureInput(accepted,portion.Temperature,aqueous*fraction,before,impact);
        MergeAround(r,false);
        SyncReservation();
        RefreshArt(r,true);
        return accepted;
    }

    // Non-set patches which contact physically coalesce. Two separately set
    // patches remain distinct until the player intentionally stirs them.
    void MergeAround(Region r,bool stir)
    {
        for(int i=regions.Count-1;i>=0;i--)
        {
            Region other=regions[i];
            if(other==r||other.Batch.Mass<=Eps)continue;
            if(!stir&&other.Batch.CookProgress>.72f&&r.Batch.CookProgress>.72f)continue;
            if(Distance(other.Center,r.Center)>Radius(other.Batch.Mass)+Radius(r.Batch.Mass))continue;
            float old=r.Batch.Mass;
            float accepted=other.Batch.TransferTo(r.Batch,other.Batch.Mass);
            if(accepted<=Eps)continue;
            r.Center=ClampCenter(Vector2.Lerp(r.Center,other.Center,accepted/(old+accepted)),Radius(r.Batch.Mass));
            if(other.Batch.Mass<=Eps)RemoveAt(i);
        }
    }

    static MixBatch NativeBatch(NativePanPortion portion)
    {
        if(portion.Mass<=Eps)return null;
        var result=new MixBatch(Mathf.Max(1f,portion.Mass));
        result.Add(MixIngredient.Water,portion.Water,portion.Temperature);
        result.Add(MixIngredient.Oil,portion.Oil,portion.Temperature);
        result.Add(MixIngredient.Butter,portion.Butter,portion.Temperature);
        result.Add(MixIngredient.RenderedFat,portion.RenderedFat,portion.Temperature);
        result.ExtraFlavor.Receive(portion.Flavor);
        return result;
    }

    // A physical scoop chooses the localized mixture beneath it first, then
    // the native top liquid phase. A dry location cannot access remote contents.
    public MixBatch Preview(float requested,Vector3 point)
    {
        if(!pan||!Finite(requested)||requested<=Eps||!pan.CanReceivePour(point))return null;
        Region r=RegionAt(LocalPoint(point));
        if(r!=null)return r.Batch.Preview(requested);
        return NativeBatch(pan.PreviewNativeLiquid(requested,point));
    }

    public MixBatch Extract(float requested,Vector3 point)
    {
        if(!pan||!Finite(requested)||requested<=Eps||!pan.CanReceivePour(point))return null;
        Region r=RegionAt(LocalPoint(point));
        if(r==null)return NativeBatch(pan.ExtractNativeLiquid(requested,point));
        MixBatch portion=r.Batch.Take(requested);
        if(r.Batch.Mass<=Eps)RemoveAt(regions.IndexOf(r));
        else RefreshArt(r,true);
        SyncReservation();
        return portion;
    }

    // A genuinely set structural mixture can be lifted like ordinary
    // food. Fluid sauce, oil and unstirred liquid still need the scoop.
    public FoodState TryLiftSetPortion(Vector3 point)
    {
        if(!pan)return null;
        var local=LocalPoint(point);
        var r=RegionAt(local);
        if(r==null||r.Batch.CookProgress<.70f)return null;
        float structural=r.Batch[MixIngredient.White]+r.Batch[MixIngredient.Yolk]+
            r.Batch[MixIngredient.Flour]+r.Batch[MixIngredient.Crumbs];
        if(structural<r.Batch.Mass*.30f)return null;
        float mass=Mathf.Min(r.Batch.Mass,90f);
        Vector3 size=MixingSupply.PortionSize(r.Batch.Result,mass);
        Vector3 center=new Vector3(point.x,pan.BottomY+size.y*.5f,point.z);
        if(!EggSupply.ClearPanFootprint(pan,center,size))return null;
        var part=r.Batch.Take(mass);
        if(part==null)return null;
        if(r.Batch.Mass<=Eps)RemoveAt(regions.IndexOf(r));
        else RefreshArt(r,true);
        SyncReservation();
        return MixingSupply.SpawnPortion(center,size,part.Result,part);
    }

    void RemoveAt(int index)
    {
        var r=regions[index];
        if(r.Art)Destroy(r.Art.gameObject);
        regions.RemoveAt(index);
    }

    bool StirPoint(out Vector2 point)
    {
        point=Vector2.zero;
        if(!grab)grab=FindAnyObjectByType<GrabController>();
        if(!grab||!grab.InputActive||grab.Holding||!Camera.main||
            Keyboard.current==null||!Keyboard.current.mKey.isPressed)return false;
        Ray ray=Camera.main.ScreenPointToRay(grab.Pointer);
        if(!Physics.Raycast(ray,out RaycastHit hit,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
        var receiver=hit.collider.GetComponentInParent<Pan>();
        var food=hit.collider.GetComponent<FoodState>();
        if(receiver!=pan&&(!food||!pan.Contains(food)))return false;
        point=LocalPoint(hit.point);
        return point.magnitude<.48f;
    }

    void PullNative(Region r,float requested,bool fat)
    {
        if(requested<=Eps||r.Batch.Room<=Eps)return;
        Vector3 point=WorldPoint(r.Center,pan.BottomY+.005f);
        var preview=pan.PreviewNativePhase(Mathf.Min(requested,r.Batch.Room),point,fat);
        if(preview.Mass<=Eps)return;
        // Receiving capacity and the exact scoop were checked synchronously.
        // Debit native mass, then adopt the same components (no new liquid).
        var extracted=NativeBatch(pan.ExtractNativePhase(preview.Mass,point,fat));
        if(extracted==null)return;
        r.Batch.Receive(extracted,extracted.Mass);
    }

    void LateUpdate()
    {
        if(!pan||regions.Count==0)return;
        float dt=Time.deltaTime;
        bool stirring=StirPoint(out Vector2 aim);
        // Keep a player-stirred region coherent while drawing in reachable
        // water/fat. Unstirred dry flour/crumbs/sugar hydrate only from the
        // actual local water layer, without soaking up an entire oil fryer.
        Region stirRegion=stirring?RegionAt(aim,.08f):null;
        if(stirRegion!=null)MergeAround(stirRegion,true);
        for(int i=regions.Count-1;i>=0;i--)
        {
            var r=regions[i];
            float localWater=pan.LocalWaterDepth(r.Center.x,r.Center.y);
            float localFat=pan.LocalFatDepth(r.Center.x,r.Center.y);
            bool stir=r==stirRegion;
            float absorbable=r.Batch[MixIngredient.Flour]*1.3f+
                r.Batch[MixIngredient.Crumbs]*.7f+r.Batch[MixIngredient.Sugar]*.8f;
            float hydration=Mathf.Max(0,absorbable-r.Batch[MixIngredient.Water]);
            if(localWater>Pan.VisibleFilmDepth&&(stir||hydration>Eps))
                PullNative(r,stir?72f*dt:Mathf.Min(hydration,20f*dt),false);
            if(stir&&localFat>Pan.VisibleFilmDepth)PullNative(r,32f*dt,true);
            Vector3 heatPoint=WorldPoint(r.Center,pan.BottomY+.005f);
            float target=pan.ContactTemperatureAt(heatPoint);
            float oldEvaporated=r.Batch.EvaporatedWater;
            float beforeTemp=r.Batch.Temperature,capacity=r.Batch.HeatCapacity;
            r.Batch.AdvanceCooking(dt,target,stir?1.4f:0f,pan.on||target>r.Batch.Temperature);
            // The recipe's existing finite warm-up changes sensible heat.
            // Account that same energy against actual metal/phase, not an
            // instantaneous input average. Correct rare depleted reservoirs.
            float requestedHeat=(r.Batch.Temperature-beforeTemp)*capacity;
            if(capacity>.001f&&Mathf.Abs(requestedHeat)>.001f)
            {
                float actual=pan.AccountMixtureHeat(heatPoint,requestedHeat,beforeTemp,capacity);
                if(Mathf.Abs(actual-requestedHeat)>.001f)
                    r.Batch.RecordCookedState(beforeTemp+actual/capacity,r.Batch.CookProgress,r.Batch.CookBrowning);
            }
            // Stock and any dissolved-solid liquid reduce only with latent
            // heat actually available after sensible heat exchange.
            float reduction=r.Batch.ReductionWaterRequest(dt,pan.ContactTemperatureAt(heatPoint));
            if(reduction>0f)r.Batch.EvaporateSauceWater(pan.AccountMixtureEvaporationHeat(heatPoint,reduction));
            r.Batch.AdvanceSauceScorch(dt,pan.ContactTemperatureAt(heatPoint),stir?1.4f:0f);
            // Deglaze only reachable real aqueous regions; no dry powder
            // or off-pan region receives fond. Stirring improves dissolution.
            if(AqueousCarrier(r.Batch)>Eps&&r.Batch.Temperature>=45f)
            {
                float rate=stir?1.8f:.42f;
                pan.FlavorState.Dissolve(heatPoint,Radius(r.Batch.Mass),1f-Mathf.Exp(-rate*dt),r.Batch.ExtraFlavor);
            }
            if(r.Batch.Only(MixIngredient.Butter)&&r.Batch.Temperature>=30f&&pan.butterLiquid)
            {
                // Transfer a gradual melted aliquot into native butter
                // capacity, temporarily releasing the same reserved depth.
                float request=Mathf.Min(r.Batch.Mass,5f*dt);
                pan.MixtureReservedDepth=Mathf.Max(0f,TotalMass*EquivalentDepthPerGram-request*EquivalentDepthPerGram);
                float melted=pan.AddLiquid(pan.butterLiquid,request,r.Batch.Temperature,
                    WorldPoint(r.Center,pan.BottomY+.005f),false);
                if(melted>0)
                {
                    var part=r.Batch.Take(melted);
                    if(part!=null&&!part.ExtraFlavor.IsEmpty)
                        pan.AcceptNativeFlavor(true,part.ExtraFlavor,WorldPoint(r.Center,pan.BottomY+.005f));
                }
                pan.MixtureReservedDepth=TotalMass*EquivalentDepthPerGram;
            }
            evaporated+=Mathf.Max(0f,r.Batch.EvaporatedWater-oldEvaporated);
            if(r.Batch.Mass<=Eps)
            {
                // A flavor-bearing water-only region can run dry; its
                // retained extensive load remains as dissolvable residue.
                if(!r.Batch.ExtraFlavor.IsEmpty&&pan.FlavorState.DepositFond(heatPoint,r.Batch.ExtraFlavor))r.Batch.ExtraFlavor.Clear();
                RemoveAt(i);continue;
            }
            r.Center=ClampCenter(r.Center,Radius(r.Batch.Mass));
            RefreshArt(r,false);
        }
        SyncReservation();
    }

    void RefreshArt(Region r,bool force)
    {
        if(!r.Art)
        {
            var root=new GameObject("Cooker pan mixture");
            root.transform.SetParent(transform,false);
            r.Art=root.AddComponent<PanMixtureArt>();
        }
        r.Art.Refresh(pan,r.Batch,r.Center,Radius(r.Batch.Mass),RegionThickness(r),force);
    }

    void OnDisable()
    {
        if(pan){pan.MixtureReservedDepth=0;pan.MixtureSummary=null;pan.MixtureHeatCapacity=0;}
        foreach(var r in regions)if(r.Art)r.Art.gameObject.SetActive(false);
    }
    void OnEnable()
    {
        if(!pan)pan=GetComponent<Pan>();
        if(!pan)return;
        foreach(var r in regions)if(r.Art)r.Art.gameObject.SetActive(true);
        SyncReservation();
    }
    void OnDestroy()
    {
        for(int i=regions.Count-1;i>=0;i--)RemoveAt(i);
    }
}
