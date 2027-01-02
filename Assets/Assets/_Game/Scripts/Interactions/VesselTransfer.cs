using UnityEngine;

// A content-owning source offers a proportional immutable preview, then
// relinquishes exactly the accepted quantity. Geometry and capacity, not a
// named recipe, determine whether vessels can exchange their contents.
public sealed class VesselReceiver
{
    public readonly Component Owner;
    public VesselReceiver(Component owner){Owner=owner;}
    public bool IsPan=>Owner is Pan;
    public bool AcceptsSolid=>Owner is Pan||Owner is MixBowl||Owner is EggBowl||Owner is BreadingTray||Owner is VesselCup||Owner is OvenTray;
    public bool FitsSolid(Vector3 center,Vector3 half,float above)
    {
        if(!AcceptsSolid)return false;
        Vector3 p=center;p.y=above;
        if(!CanReceiveAt(p))return false;
        for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
            if(!CanReceiveAt(p+new Vector3(x*half.x*.90f,0f,z*half.z*.90f)))return false;
        return true;
    }
    public string Name=>Owner?Owner.gameObject.name:"vessel";
    public Vector3 Center=>Owner.transform.position;
    public Collider Body=>Owner?Owner.GetComponent<Collider>():null;
    public float Room
    {
        get
        {
            if(Owner is Pan pan)return PanMixture.FindOrAdd(pan).Room;
            if(Owner is MixBowl bowl)return bowl.Batch.Room;
            if(Owner is EggBowl egg)return egg.Batch.Room;
            if(Owner is BreadingTray tray)return tray.FreeCapacity;
            if(Owner is MixJar jar)return jar.Batch.Room;
            if(Owner is LiquidPourer bottle)return bottle.Batch.Room;
            if(Owner is VesselCup cup)return cup.Batch.Room;
            if(Owner is OvenTray ovenTray)return ovenTray.Accessible?ovenTray.Batch.Room:0f;
            return 0f;
        }
    }
    public bool CanReceiveAt(Vector3 point)
    {
        if(!Owner||!Owner.gameObject.activeInHierarchy||!Body||!Body.enabled)return false;
        if(Owner is Pan pan)return pan.CanReceivePour(point);
        if(Owner is MixBowl bowl)return bowl.CanReceiveAt(point);
        if(Owner is EggBowl egg)return egg.CanReceiveAt(point);
        if(Owner is BreadingTray tray)return tray.CanReceiveAt(point);
        if(Owner is MixJar jar)return jar.CanReceiveAt(point);
        if(Owner is LiquidPourer bottle)return bottle.CanReceiveAt(point);
        if(Owner is VesselCup cup)return cup.CanReceiveAt(point);
        if(Owner is OvenTray ovenTray)return ovenTray.CanReceiveAt(point);
        return false;
    }
    public float SurfaceY(Vector3 point)
    {
        if(Owner is Pan pan)
        {
            var mixture=pan.GetComponent<PanMixture>();
            return mixture?Mathf.Max(pan.LocalLiquidSurfaceY(point),mixture.SurfaceYAt(point)):pan.LocalLiquidSurfaceY(point);
        }
        if(Owner is OvenTray ovenTray)return ovenTray.ContentsSurfaceY(point);
        // Authority uses the actual collider rim; visual streams use the
        // contents surface where available, without bypassing path checks.
        return Body.bounds.max.y-.001f;
    }
    public float ContentsY(Vector3 point)
    {
        if(Owner is Pan pan)
        {
            var mixture=pan.GetComponent<PanMixture>();
            if(mixture)return mixture.VisualSurfaceYAt(point);
        }
        if(Owner is MixBowl bowl)return bowl.ContentsSurfaceY(point);
        if(Owner is EggBowl egg)return egg.ContentsSurfaceY(point);
        if(Owner is VesselCup cup)return cup.ContentsSurfaceY(point);
        return SurfaceY(point);
    }
    public bool AllowsHit(Collider hit)
    {
        if(!hit)return false;
        if(hit==Body||hit.GetComponentInParent(Owner.GetType())==Owner)return true;
        // A docked wire basket lets liquid pass to its own pan. No other
        // parked utensil or obstruction earns this exception.
        if(Owner is Pan fryer&&hit.GetComponentInParent<FryerBasket>() is FryerBasket basket&&basket.Docked&&basket.Fryer==fryer)
            return true;
        if(hit.TryGetComponent(out FoodState food))
        {
            if(Owner is Pan pan)return pan.Contains(food);
            if(Owner is OvenTray ovenTray)return ovenTray.SupportsFood(food);
            // A piece genuinely resting on a bowl/tray may catch a pour;
            // it cannot redirect a stream into a different vessel.
            if(!(Owner is LiquidPourer)&&!(Owner is MixJar)&&BreadingCoating.TouchesSupport(food,Body))return true;
        }
        return false;
    }
    public bool ClearPath(Vector3 point)
    {
        if(!CanReceiveAt(point))return false;
        Vector3 landing=new Vector3(point.x,SurfaceY(point),point.z);
        Physics.SyncTransforms();
        return !Physics.Linecast(point,landing,out RaycastHit hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||AllowsHit(hit.collider);
    }
    public float Accept(MixBatch offered,float requested,Vector3 impact)
    {
        if(offered==null||requested<=0||!Owner)return 0;
        if(Owner is Pan pan)return PanMixture.FindOrAdd(pan).Accept(offered,requested,impact);
        if(Owner is MixBowl bowl){float accepted=bowl.Batch.Receive(offered,requested);bowl.ContentsImpact(impact,accepted);return accepted;}
        if(Owner is EggBowl egg){float accepted=egg.Batch.Receive(offered,requested);egg.ContentsImpact(impact,accepted);return accepted;}
        if(Owner is BreadingTray tray)return tray.ReceiveBatch(offered,requested,impact);
        if(Owner is MixJar jar)return jar.Batch.Receive(offered,requested);
        if(Owner is LiquidPourer bottle)return bottle.ReceiveBatch(offered,requested);
        if(Owner is VesselCup cup){float accepted=cup.Batch.Receive(offered,requested);cup.ContentsImpact(impact,accepted);return accepted;}
        if(Owner is OvenTray ovenTray)return ovenTray.ReceiveBatch(offered,requested,impact);
        return 0;
    }
    public MixBatch Preview(float requested,Vector3 point)
    {
        if(Owner is Pan pan)return PanMixture.FindOrAdd(pan).Preview(requested,point);
        if(Owner is MixBowl bowl)return bowl.Batch.Preview(requested);
        if(Owner is EggBowl egg)return egg.Batch.Preview(requested);
        if(Owner is BreadingTray tray)return tray.PreviewBatch(requested);
        if(Owner is MixJar jar)return jar.Batch.Preview(requested);
        if(Owner is LiquidPourer bottle)return bottle.PreviewBatch(requested);
        if(Owner is VesselCup cup)return cup.Batch.Preview(requested);
        if(Owner is OvenTray ovenTray)return ovenTray.Preview(requested,point);
        return null;
    }
    public MixBatch Extract(float requested,Vector3 point)
    {
        if(Owner is Pan pan)return PanMixture.FindOrAdd(pan).Extract(requested,point);
        if(Owner is MixBowl bowl)return bowl.Batch.Take(requested);
        if(Owner is EggBowl egg)return egg.Batch.Take(requested);
        if(Owner is BreadingTray tray)return tray.ExtractBatch(requested);
        if(Owner is MixJar jar)return jar.Batch.Take(requested);
        if(Owner is LiquidPourer bottle)return bottle.ExtractBatch(requested);
        if(Owner is VesselCup cup)return cup.Batch.Take(requested);
        if(Owner is OvenTray ovenTray)return ovenTray.Extract(requested,point);
        return null;
    }
}

public static class VesselTransfer
{
    // Select the highest real receiving opening under the held source.
    // Obstructed or full openings do not pass through to a lower vessel.
    public static VesselReceiver Find(Vector3 point,Component source,bool clearPath=true)
    {
        VesselReceiver best=null;float height=float.NegativeInfinity;
        void Consider(Component component)
        {
            if(!component||component==source||component.gameObject==source.gameObject)return;
            var target=new VesselReceiver(component);
            if(!target.CanReceiveAt(point))return;
            float y=target.SurfaceY(point);
            if(y>=height){best=target;height=y;}
        }
        foreach(var pan in Pan.All)Consider(pan);
        foreach(var bowl in MixBowl.All)Consider(bowl);
        foreach(var bowl in EggBowl.All)Consider(bowl);
        foreach(var tray in BreadingTray.All)Consider(tray);
        foreach(var jar in MixJar.All)Consider(jar);
        foreach(var bottle in LiquidPourer.All)Consider(bottle);
        foreach(var cup in VesselCup.All)Consider(cup);
        foreach(var ovenTray in OvenTray.All)Consider(ovenTray);
        return best!=null&&(!clearPath||best.ClearPath(point))?best:null;
    }

    public static float Pour(MixBatch source,VesselReceiver target,float requested,Vector3 impact)
    {
        if(source==null||target==null||requested<=0)return 0;
        float accepted=target.Accept(source,requested,impact);
        if(accepted>0)
        {
            var removed=source.Take(accepted);
            // A native dredging inventory receives only edible mass;
            // keep discarded shell attribution on the source as before.
            if(removed!=null&&target.Owner is BreadingTray tray&&tray.CanUseNativeInventory)
                source.AccountShell(removed.ShellWaste);
        }
        return accepted;
    }
    public static float Scoop(VesselReceiver source,MixBatch target,float requested,Vector3 point)
    {
        if(source==null||target==null||requested<=0)return 0;
        var preview=source.Preview(Mathf.Min(target.Room,requested),point);
        if(preview==null)return 0;
        // The source is synchronous; extract only the amount guaranteed to fit.
        var part=source.Extract(preview.Mass,point);
        if(part==null)return 0;
        return target.Receive(part,part.Mass);
    }

    public static string Describe(MixBatch batch)
    {
        if(batch==null||batch.Mass<=.001f)return "Empty";
        if(!string.IsNullOrEmpty(batch.BakingDescription))return batch.BakingDescription;
        if(batch.HasSolubleSolids)return batch.CookBrowning>=1.15f?"Scorched sauce":batch.SauceViscosity>.45f?"Reduced sauce":"Broth / sauce";
        if(batch.Only(batch.Dominant))
        {
            var ingredient=batch.Dominant;
            return batch.CookProgress>=.7f?
                (ingredient==MixIngredient.Sugar?"Caramel":"Cooked "+IngredientLabel(ingredient).ToLowerInvariant()):
                IngredientLabel(ingredient);
        }
        if(batch.Finished||batch.Split||batch.Curdled)return batch.Result.ToString();
        return batch.CookProgress>=.7f?"Cooked mixture":batch.CookProgress>.05f?"Setting mixture":"Mixture";
    }
    public static string FlavorSummary(MixBatch batch)
    {
        if(batch==null||batch.ExtraFlavor.IsEmpty)return "";
        return $"Flavor: {batch.ExtraFlavor.Describe()}  •  load {FlavorLedger.Units(batch.ExtraFlavor.Total):0.#}";
    }
    public static string IngredientLabel(MixIngredient ingredient)=>
        ingredient==MixIngredient.White?"Egg white":
        ingredient==MixIngredient.Yolk?"Egg yolk":
        ingredient==MixIngredient.Acid?"Lemon juice":
        ingredient==MixIngredient.RenderedFat?"Rendered fat":
        ingredient==MixIngredient.Chili?"Chili powder":ingredient==MixIngredient.SolubleSolids?"Soluble solids":ingredient.ToString();

    public static Color ColorOf(MixBatch batch)
    {
        if(batch==null||batch.Mass<=.001f)return new Color(.8f,.8f,.8f);
        Color color=Color.black;
        foreach(MixIngredient i in System.Enum.GetValues(typeof(MixIngredient)))
            color+=MixingSupply.IngredientColor(i)*(batch[i]/batch.Mass);
        color.a=1;
        if(batch.HasSolubleSolids)color=Color.Lerp(color,new Color(.43f,.235f,.095f),Mathf.Clamp01(batch.SolubleConcentration*8f));
        if(batch.Finished)color=Color.Lerp(color,MixingSupply.ResultColor(batch.Result),.65f);
        if(batch.CookProgress>0)color=Color.Lerp(color,new Color(.96f,.86f,.61f),batch.CookProgress*.40f);
        color=Color.Lerp(color,new Color(.35f,.17f,.07f),Mathf.Clamp01(batch.CookBrowning*.75f));
        float fond=batch.ExtraFlavor.FondTint(batch.Mass);
        if(fond>0)color=Color.Lerp(color,new Color(.43f,.245f,.105f),fond);
        if(batch.HasSolubleSolids&&batch.CookBrowning>1f)
            color=Color.Lerp(color,new Color(.075f,.038f,.018f),Mathf.Clamp01((batch.CookBrowning-1f)/.38f));
        return color;
    }

    // A held bowl or scoop aimed over a serving plate dispenses one real,
    // bounded mixed portion, including when aiming at already plated food.
    // Search only this physical plate (never adjacent countertop); do not
    // debit the source if the plate is blocked or lacks a supported space.
    public static FoodState PortionOnPlate(MixBatch source,Vector3 desired,out bool aimed,float nominal=40f)
    {
        aimed=false;
        Plate plate=null;Collider support=null;
        Physics.SyncTransforms();
        foreach(var candidate in Object.FindObjectsByType<Plate>(FindObjectsSortMode.None))
        {
            var body=candidate.GetComponent<Collider>();
            if(!body||!body.enabled||desired.y<=body.bounds.max.y+.005f||desired.y>body.bounds.max.y+1.10f)continue;
            Vector3 delta=desired-body.bounds.center;
            float rx=body.bounds.extents.x,rz=body.bounds.extents.z;
            if(rx<=0||rz<=0||delta.x*delta.x/(rx*rx)+delta.z*delta.z/(rz*rz)>=1f)continue;
            if(!plate||body.bounds.max.y>support.bounds.max.y){plate=candidate;support=body;}
        }
        if(!plate)return null;
        aimed=true;
        if(source==null||source.Mass<=.001f)return null;
        // A different utensil or other obstruction cannot be bypassed.
        if(!Physics.Raycast(desired,Vector3.down,out RaycastHit hit,1.10f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return null;
        if(hit.collider!=support&&(!hit.collider.TryGetComponent(out FoodState food)||
            !plate.SupportsFood(food)||FoodDropPhysics.Moving(food)))return null;

        float mass=Mathf.Min(source.Mass,nominal);
        if(source.Mass<nominal+10)mass=source.Mass;
        MixResult result=source.Result;
        var preview=source.Preview(mass);
        if(preview==null)return null;
        bool saucy=SaucePlating.CanPlate(preview);
        var style=SaucePlating.DefaultStyle(preview);
        Vector3 size=saucy?SaucePlating.Size(preview,style):MixingSupply.PortionSize(result,mass);
        // Start at the aim, then examine small rings, permitting the player
        // to aim broadly at the meal. Each candidate passes the original
        // five-ray support/overlap checks on the actual plate collider.
        float spacing=Mathf.Min(size.x,size.z)*.30f;
        int rings=Mathf.CeilToInt(Mathf.Max(support.bounds.size.x,support.bounds.size.z)/spacing);
        for(int ring=0;ring<=rings;ring++)
        {
            int count=ring==0?1:Mathf.Min(64,ring*8);
            for(int i=0;i<count;i++)
            {
                float angle=i*Mathf.PI*2f/count;
                Vector3 p=desired+new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle))*ring*spacing;
                Vector3 d=p-support.bounds.center;
                float rx=support.bounds.extents.x-size.x*.5f,rz=support.bounds.extents.z-size.z*.5f;
                if(rx<=0||rz<=0||d.x*d.x/(rx*rx)+d.z*d.z/(rz*rz)>=1f)continue;
                if(!MixingSupply.TrySupportedCenter(p,size,true,out Vector3 center,support))continue;
                var part=source.Take(mass);
                if(part==null)return null;
                var serving=MixingSupply.SpawnPortion(center,size,result,part);
                if(saucy)SaucePlating.Apply(serving,part,style);
                return serving;
            }
        }
        return null;
    }

    public static FoodState Portion(MixBatch source,Vector3 desired,float nominal=40f)
    {
        if(source==null||source.Mass<=.001f)return null;
        float mass=Mathf.Min(source.Mass,nominal);
        if(source.Mass<nominal+10)mass=source.Mass;
        MixResult result=source.Result;
        var preview=source.Preview(mass);
        if(preview==null)return null;
        // P still requires a clear supported surface at the exact aim. Use
        // the sauce footprint only if that surface is physically a plate;
        // a board portion stays the ordinary grabbable cooking shape.
        Collider plate=null;
        Vector3 ray=desired;ray.y=2.5f;
        Physics.SyncTransforms();
        if(SaucePlating.CanPlate(preview)&&Physics.Raycast(ray,Vector3.down,out RaycastHit hit,5f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider.GetComponent<Plate>())
            plate=hit.collider;
        var style=SaucePlating.DefaultStyle(preview);
        Vector3 size=plate?SaucePlating.Size(preview,style):MixingSupply.PortionSize(result,mass);
        if(!MixingSupply.TrySupportedCenter(desired,size,true,out Vector3 center,plate))return null;
        var part=source.Take(mass);
        if(part==null)return null;
        var serving=MixingSupply.SpawnPortion(center,size,result,part);
        if(plate)SaucePlating.Apply(serving,part,style);
        return serving;
    }
}
