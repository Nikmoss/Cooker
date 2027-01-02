using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// A single batch is shared by the bowl, the stand mixer and all ingredient
// transfers. No station can conjure ingredients or reset work.
[DefaultExecutionOrder(105)]
[RequireComponent(typeof(Grabbable),typeof(Collider))]
public sealed class MixBowl : MonoBehaviour
{
    public static readonly List<MixBowl> All=new();
    public MixBatch Batch { get; }=new MixBatch();
    Collider body;
    GrabController grab;
    MixBowlVisual art;
    AudioSource whisk;
    MixJarStreamVisual stream;
    MixIngredient streamIngredient;
    readonly HashSet<FoodState> batterContacts=new();
    readonly HashSet<FoodState> newBatterContacts=new();
    bool spaceHeld=true,pHeld=true;
    string notice="";
    float noticeUntil,batterNoticeUntil;
    public float SurfaceY => body.bounds.max.y-.001f;
    // Render-only impact surface; authority still uses the real collider rim.
    public float ContentsSurfaceY(Vector3 point)=>art?art.SurfaceY(point):SurfaceY;
    public void ContentsImpact(Vector3 point,float grams){if(art)art.Impact(point,grams,Batch);}
    public bool Upright=>Vector3.Dot(transform.up,Vector3.up)>.9f;
    public bool IsHeld=>body&&!body.enabled;
    void OnEnable()=>All.Add(this);
    void OnDisable(){All.Remove(this);batterContacts.Clear();newBatterContacts.Clear();if(whisk){whisk.Stop();whisk.volume=0f;}if(stream)stream.Hide();}
    void Awake(){body=GetComponent<Collider>();art=gameObject.AddComponent<MixBowlVisual>();}
    void Start(){grab=FindAnyObjectByType<GrabController>();whisk=KitchenSfx.CreateLoop(transform,KitchenSound.Whisk);}
    public bool CanReceiveAt(Vector3 point)
    {
        if(!body||!body.enabled||!Upright)return false;
        Vector3 d=point-transform.position;
        return d.x*d.x+d.z*d.z<.090f*.090f&&d.y>=.02f&&d.y<1.10f;
    }
    public bool ClearVerticalPath(Vector3 point)
    {
        if(!CanReceiveAt(point))return false;
        Vector3 landing=new Vector3(point.x,SurfaceY,point.z);
        Physics.SyncTransforms();
        return !Physics.Linecast(point,landing,out RaycastHit hit,Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore)||hit.collider==body;
    }
    public static MixBowl FindTarget(Vector3 point)
    {
        MixBowl best=null;
        foreach(var b in All)
            if(b&&b.CanReceiveAt(point)&&(!best||b.SurfaceY>best.SurfaceY))best=b;
        return best;
    }
    public float Add(MixIngredient ingredient,float mass,float temperature=20f)=>Batch.Add(ingredient,mass,temperature);
    public bool TryAcceptEgg(EggState egg,GrabController controller,bool onlyWhite,bool onlyYolk)
    {
        if(!egg||!controller||!egg.Model.CanCrack||!ClearVerticalPath(egg.transform.position)||onlyWhite&&onlyYolk)
            return false;
        var model=egg.Model;
        float w=onlyYolk?0:model.WhiteGrams,y=onlyWhite?0:model.YolkGrams;
        float other=onlyWhite?model.YolkGrams:onlyYolk?model.WhiteGrams:0;
        if(w+y>Batch.Room+.0001f)return false;
        Vector3 cup=Vector3.zero;
        if(other>0&&!MixingSupply.TryFreeCupNear(this,out cup))
        {
            Tell("Leave room beside bowl for the retained egg fraction");
            return false;
        }
        // Validate capacity and real support for the second fraction before
        // releasing the single held egg. Separation never silently discards it.
        if(!controller.TryConsumeHeldSingle(egg.GetComponent<Grabbable>()))return false;
        model.Crack(EggForm.Beaten);
        Batch.Add(MixIngredient.White,w,model.Temperature);
        Batch.Add(MixIngredient.Yolk,y,model.YolkTemperature);
        ContentsImpact(egg.transform.position,w+y);
        float waste=model.DiscardedShellGrams;
        Batch.AccountShell(waste*(w+y)/model.EdibleGrams);
        if(other>0)
        {
            var retained=MixingSupply.SpawnJar(cup,onlyWhite?MixIngredient.Yolk:MixIngredient.White,
                other,onlyWhite?model.YolkTemperature:model.Temperature);
            retained.ShellWaste=waste*other/model.EdibleGrams;
        }
        egg.gameObject.SetActive(false);Destroy(egg.gameObject);
        KitchenSfx.PlayAt(KitchenSound.EggCrack,transform.position,.38f);
        Tell(onlyWhite?"White added; yolk kept in cup":onlyYolk?"Yolk added; white kept in cup":"Whole egg added");
        return true;
    }
    bool TryButter(FoodState food)
    {
        if(!food||!food.data||!ClearVerticalPath(food.transform.position))return false;
        var payload=TastePlateSnapshot.ReturnPayload(food);
        if(payload==null)return false;
        if(payload.Mass>Batch.Room+.0001f){Tell("Bowl full; cut a smaller portion");return false;}
        if(!grab.TryConsumeHeldSingle(food.GetComponent<Grabbable>()))return false;
        Batch.Receive(payload,payload.Mass);
        bool butter=food.data.canMelt;
        food.gameObject.SetActive(false);Destroy(food.gameObject);
        Tell(butter?"Butter added":"Mixture returned to bowl");return true;
    }
    void Tell(string info){notice=info;noticeUntil=Time.time+3f;}
    bool Focused()
    {
        if(!grab||!grab.InputActive)return false;
        if(IsHeld&&grab.HoldsSingle(GetComponent<Grabbable>()))return true;
        if(grab.Holding||!Camera.main)return false;
        return Physics.Raycast(Camera.main.ScreenPointToRay(grab.Pointer),out RaycastHit hit,5f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider==body;
    }
    float Heat(out bool heating)
    {
        heating=false;
        if(!Upright)return 20f;
        Vector3 p=transform.position;
        // A bowl over real clean water acts as a bain-marie. Its bottom must
        // remain close to the liquid: simply crossing the pot on the way to
        // the counter does not count as a direct frying shortcut.
        foreach(var pan in Pan.All)
        {
            if(!pan||!pan.waterLiquid||!pan.CanReceivePour(p))continue;
            Vector3 loc=pan.transform.InverseTransformPoint(p);
            float water=pan.LocalWaterDepth(loc.x,loc.z),fat=pan.LocalFatDepth(loc.x,loc.z);
            if(water<.024f||fat>.009f)continue;
            float bottom=p.y-MixingSupply.BowlSize.y*.5f;
            float surface=pan.BottomY+water;
            if(bottom<pan.BottomY-.005f||bottom>surface+.20f)continue;
            heating=true;return pan.LiquidTemperature(pan.waterLiquid);
        }
        return 20f;
    }
    void Update()
    {
        var keyboard=Keyboard.current;
        bool space=keyboard!=null&&keyboard.spaceKey.isPressed;
        bool edge=space&&!spaceHeld;spaceHeld=space;
        bool p=keyboard!=null&&keyboard.pKey.isPressed;
        bool portion=p&&!pHeld;pHeld=p;
        bool active=grab&&grab.InputActive&&Upright;
        bool ownHeld=active&&IsHeld&&grab.HoldsSingle(GetComponent<Grabbable>());
        if(active&&edge&&!IsHeld&&grab.Holding)
        {
            // Search the actual FoodState inventory, never consume a proxy
            // that happens to be near the bowl.
            for(int i=FoodState.All.Count-1;i>=0;i--)
            {
                var food=FoodState.All[i];
                if(food&&grab.HoldsSingle(food.GetComponent<Grabbable>())){TryButter(food);break;}
            }
        }
        float agitation=0;
        if(active&&keyboard!=null&&keyboard.mKey.isPressed&&Focused())agitation=1f;
        foreach(var mixer in StandMixer.All)
            if(mixer&&mixer.Running&&mixer.Docked==this&&active)agitation=Mathf.Max(agitation,1.9f);
        float heat=Heat(out bool heating);
        Batch.Advance(Time.deltaTime,agitation,heat,heating);
        KitchenSfx.DriveLoop(whisk,agitation>.01f&&agitation<1.5f&&Batch.Mass>.01f,.22f,3.8f,1.8f);
        if(ownHeld&&space)PourContents(edge);
        else if(stream)stream.Hide();
        if(ownHeld&&portion)Dispense();
        CheckBatterDips();
        art.Refresh(Batch,agitation);
    }
    // Dropping a raw ingredient onto the placed bowl dips the down-facing
    // side into the finished batter. No ingredient is deleted or converted,
    // and only the accepted proportional flour and water are withdrawn.
    void CheckBatterDips()
    {
        newBatterContacts.Clear();
        if(body&&body.enabled&&Upright)
        {
            foreach(var food in FoodState.All)
            {
                if(!food)continue;
                Vector3 d=food.transform.position-transform.position;
                if(d.x*d.x+d.z*d.z>=.09f*.09f||!BreadingCoating.TouchesSupport(food,body))continue;
                newBatterContacts.Add(food);
                if(!batterContacts.Contains(food)&&Batch.Mass>.001f&&BreadingCoating.CanCoat(food))
                {
                    bool plainBatter=Batch.Result==MixResult.Batter&&
                        Batch.Mass-Batch[MixIngredient.Flour]-Batch[MixIngredient.Water]<.001f;
                    if(plainBatter&&Batch.ExtraFlavor.IsEmpty)DipBatter(food);
                    else
                    {
                        float accepted=SurfaceMixtureCoating.Apply(food,Batch);
                        if(accepted>.001f){Tell($"{accepted:0.0}g actual coating • F flip");batterNoticeUntil=Time.time+3f;
                            KitchenSfx.PlayAt(KitchenSound.WetDip,food.transform.position,.23f);}
                    }
                }
            }
        }
        batterContacts.Clear();foreach(var food in newBatterContacts)batterContacts.Add(food);
    }
    void DipBatter(FoodState food)
    {
        int side=food.DownSide();
        if(!food.TryGetComponent(out BreadingCoating state))state=food.gameObject.AddComponent<BreadingCoating>();
        float cap=state.Model.AvailableCapacity(BreadingStage.Batter,food.transform.lossyScale,side);
        float mass=Mathf.Min(cap,Batch.Mass);
        if(mass<=.000001f)return;
        float fraction=mass/Batch.Mass;
        var offered=new BreadingPortion(0,0,0,0,Batch[MixIngredient.Flour]*fraction,Batch[MixIngredient.Water]*fraction);
        var accepted=state.Add(BreadingStage.Batter,offered,side);
        if(accepted.Grams<=.000001f)return;
        var taken=Batch.Take(accepted.Grams);
        // The source is synchronous and only contains the two accepted
        // constituents; the exact ratio is preserved on both sides.
        if(taken==null)return;
        Batch.AccountShell(taken.ShellWaste);
        Tell($"{accepted.Grams:0.0}g batter • pick up, F flip, drop again");
        batterNoticeUntil=Time.time+3f;
        KitchenSfx.PlayAt(KitchenSound.WetDip,food.transform.position,.26f);
    }

    void PourContents(bool edge)
    {
        var target=VesselTransfer.Find(transform.position,this);
        if(target==null)
        {
            if(stream)stream.Hide();
            if(edge)
            {
                if(VesselTransfer.Find(transform.position,this,false)!=null)Tell("Destination blocked");
                else
                {
                    var served=VesselTransfer.PortionOnPlate(Batch,transform.position,out bool aimed);
                    if(served){Tell($"{served.amount:0}g served on plate");KitchenSfx.PlayAt(KitchenSound.WetDip,served.transform.position,.22f);}
                    else Tell(Batch.Mass<=.001f?"Bowl empty":aimed?"Plate blocked or full • contents kept":"Aim above an open vessel or plate");
                }
            }
            return;
        }
        int solids=grab.PourVesselCargo(target);
        if(solids>0)Tell($"Transferred {solids} piece(s) into {target.Name}");
        if(Batch.Mass<=.001f){if(stream)stream.Hide();return;}
        if(edge&&Batch.Result==MixResult.BeatenEgg&&Batch.ExtraFlavor.IsEmpty)
        {
            if(target.Owner is BreadingTray wash&&wash.Stage==BreadingStage.Wash&&wash.CanUseNativeInventory)
            {
                float filled=wash.FillFromMixBowl(this);
                Tell(filled>0f?$"{filled:0}g beaten egg added to wash tray":"Wash tray full or blocked");
                return;
            }
            if(target.Owner is Pan&&EggSupply.TryFindBeatenPan(transform.position,Batch.Mass,out Pan pan,out Vector3 center,out Vector3 size))
            {
                var model=EggCookingModel.NewBeaten(Batch[MixIngredient.White],Batch[MixIngredient.Yolk],Batch.ShellWaste,Batch.Temperature);
                if(EggSupply.Create(center,size,model))
                {
                    Batch.Take(Batch.Mass);
                    KitchenSfx.PlayAt(KitchenSound.WetDip,center,.24f);
                    Tell("Beaten egg poured into skillet");
                    return;
                }
            }
        }
        MixIngredient flowing=Batch.Dominant;
        var appearance=MixJarStreamVisual.Appearance.From(Batch);
        float nominal=75f*Time.deltaTime;
        float accepted=VesselTransfer.Pour(Batch,target,nominal,transform.position);
        if(accepted<=0)
        {
            if(stream)stream.Hide();
            if(edge)Tell("Destination full or blocked");
            return;
        }
        if(!stream||streamIngredient!=flowing)
        {
            if(stream){Destroy(stream);stream=null;}
            stream=gameObject.AddComponent<MixJarStreamVisual>();streamIngredient=flowing;stream.Configure(flowing);
        }
        Vector3 impact=new Vector3(transform.position.x,target.ContentsY(transform.position),transform.position.z);
        stream.Show(transform.position,impact,accepted,nominal,appearance);
        Tell($"Transferring into {target.Name}");
    }
    void Dispense()
    {
        if(Batch.Mass<=.001f){Tell("Bowl empty");return;}
        MixResult result=Batch.Result;
        var food=TryDispenseAt(transform.position);
        if(!food){Tell("Aim over a clear board or plate");return;}
        Tell($"{food.amount:0}g {result} portioned");
    }
    public FoodState TryDispenseAt(Vector3 desired)
        =>VesselTransfer.Portion(Batch,desired,Batch.Result==MixResult.Dough?70:40);
    bool AimingAtBatter()
    {
        if(Batch.Mass<=.001f||!grab||!grab.Holding||!body.enabled)return false;
        foreach(var food in FoodState.All)
            if(food&&grab.HoldsSingle(food.GetComponent<Grabbable>())&&BreadingCoating.CanCoat(food)&&CanReceiveAt(food.transform.position))
                return true;
        return false;
    }
    string _CargoLabel()=>grab&&grab.HoldsSingle(GetComponent<Grabbable>())&&grab.VesselCargoCount>0?$"+ {grab.VesselCargoCount} pieces":"";
    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        if(!Focused()&&!AimingAtBatter()&&Time.time>=batterNoticeUntil)return;
        string status=Batch.Result==MixResult.Unmixed&&Batch.Candidate!=MixResult.Unmixed?
            $"{Batch.Candidate} {Batch.Progress*100:0}%":VesselTransfer.Describe(Batch);
        bool flavored=!Batch.ExtraFlavor.IsEmpty;
        float y=Screen.height-(CookerGameFlow.Demo!=null?206:150)-(flavored?22:0);
        GUI.Box(new Rect(10,y,520,86+(flavored?22:0)),"");
        GUI.Label(new Rect(18,y+3,508,22),
            $"Mixture • {Batch.Mass:0}/{MixBatch.Capacity:0}g • {Batch.Temperature:0}°C • {status} {_CargoLabel()}");
        string contents="";
        foreach(MixIngredient c in System.Enum.GetValues(typeof(MixIngredient)))
            if(Batch[c]>.01f)contents+=$"{c} {Batch[c]:0}g  ";
        GUI.Label(new Rect(18,y+25,508,25),contents);
        GUI.Label(new Rect(18,y+49,508,26),Time.time<noticeUntil?notice:
            Batch.Result==MixResult.BeatenEgg?"SPACE into any open vessel • P portion":Batch.Result==MixResult.Batter?"Drop food into batter • F flip • SPACE pour":Batch.Finished?"SPACE pour / plate • P portion • M whisk":
            Batch[MixIngredient.Flour]>.01f?"Dough: 60g water / 100g flour • Batter: 120g / 100g • M":
            "SPACE pour / plate • P portion • M whisk • X crack");
        if(flavored)GUI.Label(new Rect(18,y+73,508,22),VesselTransfer.FlavorSummary(Batch));
    }
}
