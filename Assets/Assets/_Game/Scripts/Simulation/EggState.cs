using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(110)]
[RequireComponent(typeof(FoodState),typeof(Grabbable))]
public sealed class EggState : MonoBehaviour
{
    public EggCookingModel Model { get; private set; }
    public bool CanPickup => Model!=null && Model.CanPickup;
    public bool CanSeason => Model!=null && !Model.HasShell;
    public Pan CookingPan { get; private set; }
    public EggHeatMode HeatMode { get; private set; }
    FoodState food;
    Grabbable item;
    GrabController grab;
    EggVisual visual;
    bool xHeld=true;
    string notice="";
    float noticeUntil;

    void Awake()
    {
        food=GetComponent<FoodState>();
        item=GetComponent<Grabbable>();
        food.customCooking=true;
        food.edible=false;
    }

    public void Configure(EggCookingModel model)
    {
        Model=model;
        food.customCooking=true;
        if (!visual) visual=gameObject.AddComponent<EggVisual>();
        visual.SetModel(model);
        SyncFood();
        Rename();
    }

    void Start() => grab=FindAnyObjectByType<GrabController>();

    void Update()
    {
        if (Model==null) return;
        bool pressed=Keyboard.current!=null && Keyboard.current.xKey.isPressed;
        bool edge=pressed&&!xHeld;
        xHeld=pressed;
        if (!edge || !grab || !grab.InputActive || !grab.HoldsSingle(item)) return;
        if (Model.Form==EggForm.Peeled) TryHalve();
        else if (Model.CanPeel)
        {
            if (Model.Peel())
            {
                transform.localScale=EggSupply.PeeledSize;
                visual.SetModel(Model);SyncFood();Rename();
                Tell("Peeled • X to halve on a board or plate");
            }
        }
        else if (Model.CanCrack) TryCrackHeld();
        else if (Model.HasShell) Tell("White is not set for peeling; finish in water");
    }

    void TryCrackHeld()
    {
        var keyboard=Keyboard.current;
        bool white=keyboard!=null&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed);
        bool yolk=keyboard!=null&&(keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed);
        var receiver=VesselTransfer.Find(transform.position,this);
        if(receiver==null){Tell("Aim above an open vessel");return;}
        if(white&&yolk){Tell("Choose white or yolk, not both");return;}
        if(receiver.Owner is MixBowl general)
        {
            if(!general.TryAcceptEgg(this,grab,white,yolk))Tell("Bowl full, blocked, or no room for retained fraction");
            return;
        }
        if(receiver.Owner is EggBowl small)
        {
            if(!small.TryAcceptEgg(this,grab,white,yolk))Tell("Bowl full, blocked, or no room for retained fraction");
            return;
        }
        // Keep ordinary intact sunny-side/poached egg forms where physical
        // contact permits them. Anywhere else the actual edible mass becomes
        // general vessel contents, not a fictional rejected recipe.
        if(!white&&!yolk&&receiver.Owner is Pan&&
            EggSupply.TryFindCrackPan(transform.position,out Pan pan,out EggForm destination,out Vector3 center,out Vector3 size)&&
            pan==receiver.Owner&&grab.TryDropResizedHeld(item,center,size,Quaternion.identity,
                planned=>Mathf.Abs(planned.y-center.y)<.015f&&EggSupply.ClearPanFootprint(pan,center,size)))
        {
            Model.Crack(destination);
            visual.SetModel(Model);SyncFood();Rename();
            return;
        }
        TryCrackIntoContents(receiver,white,yolk);
    }

    void TryCrackIntoContents(VesselReceiver receiver,bool white,bool yolk)
    {
        float w=yolk?0:Model.WhiteGrams,y=white?0:Model.YolkGrams;
        float desired=w+y,other=Model.EdibleGrams-desired;
        if(desired<=.001f||receiver.Room+.001f<desired){Tell("Vessel lacks room for this fraction");return;}
        Vector3 cup=Vector3.zero;
        if(other>.001f&&!MixingSupply.TryFreeCupNear(receiver.Center,out cup))
        {Tell("Leave a clear spot for the retained fraction");return;}
        var payload=new MixBatch();
        payload.Add(MixIngredient.White,w,Model.Temperature);
        payload.Add(MixIngredient.Yolk,y,Model.YolkTemperature);
        float shell=Model.ShellGrams+Model.DiscardedShellGrams;
        payload.AccountShell(shell*desired/Model.EdibleGrams);
        // Capacity and the actual target opening were verified above; the
        // synchronous common transfer accepts this exact edible fraction.
        float accepted=receiver.Accept(payload,desired,transform.position);
        if(accepted<=.001f){Tell("Vessel is blocked or full");return;}
        if(!grab.TryConsumeHeldSingle(item))return;
        if(other>.001f)
        {
            var retained=MixingSupply.SpawnJar(cup,white?MixIngredient.Yolk:MixIngredient.White,
                other,white?Model.YolkTemperature:Model.Temperature);
            retained.ShellWaste=shell*other/Model.EdibleGrams;
        }
        KitchenSfx.PlayAt(KitchenSound.EggCrack,receiver.Center,.38f);
        gameObject.SetActive(false);Destroy(gameObject);
    }

    void TryHalve()
    {
        Vector3 left=transform.position+Vector3.left*.034f,right=transform.position+Vector3.right*.034f;
        Physics.SyncTransforms();
        if (!EggSupply.TryHalfCenter(left,out var a) || !EggSupply.TryHalfCenter(right,out var b) ||
            Mathf.Abs(a.y-b.y)>.006f)
        {
            Tell("Aim over a clear board or plate to halve");
            return;
        }
        var parentBrowning=(float[])food.browning.Clone();
        var parentSize=transform.lossyScale;
        float parentMass=Model.EdibleGrams;
        var parentTasteCooking=food.TasteCooking;
        var first=Model.Half();var second=Model.Half();
        if (first==null || second==null) return;
        if (!grab.TryDropResizedHeld(item,a,EggSupply.HalfSize,Quaternion.identity,
            planned=>Mathf.Abs(planned.y-a.y)<.015f))
        {
            Tell("No room to halve");
            return;
        }
        // Ingredient data is already loaded. The two halves each receive
        // exactly half the original edible mass and attributed shell waste.
        var originalSeasoning=food.TasteSeasoning;
        Configure(first);
        var other=EggSupply.Create(b,EggSupply.HalfSize,second);
        if(other)
        {
            food.TasteSeasoning=originalSeasoning.Fraction(.5f);
            other.GetComponent<FoodState>().TasteSeasoning=originalSeasoning.Fraction(.5f);
            food.TasteCooking=parentTasteCooking.Fraction(parentBrowning,parentSize,parentMass,food.data.tasteSavoryPotential,.5f);
            other.GetComponent<FoodState>().TasteCooking=parentTasteCooking.Fraction(parentBrowning,parentSize,parentMass,food.data.tasteSavoryPotential,.5f);
        }
    }

    void Tell(string text)
    {
        notice=text;noticeUntil=Time.time+2.4f;
    }

    void LateUpdate()
    {
        if (Model==null) return;
        ResolveHeat(out Pan pan,out EggHeatMode mode,out float heat,out float contact);
        CookingPan=pan;HeatMode=mode;
        bool topDown=food.DownSide()==0;
        bool stir=pan && mode==EggHeatMode.Fry && WantsStir(pan);
        EggForm before=Model.Form;
        if(mode==EggHeatMode.Bake)
        {
            var receipt=Model.AdvanceBake(heat,ovenTrayTemperature,ovenTrayContact,topDown,Time.deltaTime);
            if(ovenHeatSource)ovenHeatSource.AccountFoodHeat(receipt.AirJoules,receipt.TrayJoules);
        }
        else Model.Advance(mode,heat,contact,topDown,stir,Time.deltaTime);
        SyncFood();
        if (before!=Model.Form)
        {
            visual.SetModel(Model);
            Rename();
        }
        visual.Refresh(Model,stir);
    }

    bool WantsStir(Pan target)
    {
        if (!grab || grab.Holding || !grab.InputActive || Keyboard.current==null ||
            !Keyboard.current.mKey.isPressed || !Camera.main) return false;
        Ray ray=Camera.main.ScreenPointToRay(grab.Pointer);
        if (!Physics.Raycast(ray,out RaycastHit hit,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return false;
        return hit.collider.GetComponent<EggState>()==this || hit.collider.GetComponentInParent<Pan>()==target;
    }

    float ovenTrayTemperature;bool ovenTrayContact;KitchenOven ovenHeatSource;
    void ResolveHeat(out Pan selected,out EggHeatMode mode,out float heat,out float contact)
    {
        selected=null;mode=EggHeatMode.Rest;heat=20f;contact=0f;ovenHeatSource=null;
        var collider=GetComponent<Collider>();
        if (!collider || !collider.enabled) return;
        foreach(var pan in Pan.All)
        {
            if (!pan || !pan.Contains(food)) continue;
            Bounds bounds=food.GetComponent<Renderer>().bounds;
            Vector3 local=pan.transform.InverseTransformPoint(transform.position);
            float waterDepth=pan.LocalWaterDepth(local.x,local.z);
            float fatDepth=pan.LocalFatDepth(local.x,local.z);
            // Verify actual local water immersion. A global water amount or
            // another hot pan cannot cook an egg outside the wet footprint.
            float waterLine=pan.BottomY+waterDepth;
            float immersion=Mathf.Clamp01((waterLine-bounds.min.y)/Mathf.Max(.005f,bounds.size.y));
            if (waterDepth>Pan.VisibleFilmDepth && immersion>.23f && fatDepth<.018f && pan.waterLiquid)
            {
                selected=pan;
                mode=Model.HasShell?EggHeatMode.Boil:EggHeatMode.Poach;
                heat=pan.LiquidTemperature(pan.waterLiquid);
                contact=Mathf.Lerp(.48f,1f,immersion);
                return;
            }
            int side=food.DownSide();
            LiquidData liquid=pan.LiquidAtSide(food,side);
            if (!pan.OnBottom(food) && liquid==null) continue;
            selected=pan;
            mode=Model.HasShell?EggHeatMode.DryShell:EggHeatMode.Fry;
            heat=pan.LiquidTemperature(liquid);
            contact=pan.OnBottom(food)?1f:.72f;
            return;
        }
        foreach(var oven in KitchenOven.All)
        {
            if(oven&&oven.TryHeatFor(food,out float air,out float tray,out bool touching))
            {
                mode=EggHeatMode.Bake;heat=air;contact=1f;
                ovenTrayTemperature=tray;ovenTrayContact=touching;ovenHeatSource=oven;return;
            }
        }
    }

    void SyncFood()
    {
        food.amount=Model.TotalGrams;
        // Shared displayed temperatures and future ingredient identity remain
        // authoritative for the scene, but the egg owns heat evolution.
        food.temperature=(Model.TopTemperature+Model.BottomTemperature)*.5f;
        food.core=Model.YolkTemperature;
        food.surfaceTemp[0]=Model.TopTemperature;
        food.surfaceTemp[1]=Model.BottomTemperature;
        food.surface[0]=Model.TopSet;food.surface[1]=Model.BottomSet;
        food.browning[0]=Model.TopBrown;food.browning[1]=Model.BottomBrown;
        for(int i=2;i<6;i++)
        {
            food.surfaceTemp[i]=food.temperature;
            food.surface[i]=Model.WhiteSet;
        }
        food.allowSeasoning=!Model.HasShell;
        food.edible=!Model.HasShell && (Model.Form==EggForm.Omelette || Model.Form==EggForm.Scrambled ||
            Model.Form==EggForm.Beaten ? Model.MixedSet>=.78f : Model.WhiteSet>=.78f);
    }

    void Rename()
    {
        gameObject.name=Model.Form==EggForm.Shell?"Whole egg":
            Model.Form==EggForm.Peeled?"Peeled egg":
            Model.Form==EggForm.BoiledHalf?"Boiled egg half":Model.Form+" egg";
    }

    bool Focused()
    {
        if (!grab || !Camera.main) return false;
        if (grab.HoldsSingle(item)) return true;
        if (grab.Holding) return false;
        return Physics.Raycast(Camera.main.ScreenPointToRay(grab.Pointer),out RaycastHit hit,5f,Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore) && hit.collider.GetComponent<EggState>()==this;
    }

    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        if (Model==null || !Focused()) return;
        string help=Model.HasShell?(Model.CanPeel?"X peel • boiled white set":"X crack into pan or bowl"):
            Model.Form==EggForm.Peeled?"X halve on clear board / plate":
            Model.Form==EggForm.Beaten?"Hold M over egg for scrambled; leave for omelette":
            !CanPickup?"Let the white set before moving":"F flip while holding";
        GUI.Box(new Rect(10,Screen.height-112,420,53),"");
        GUI.Label(new Rect(18,Screen.height-110,410,22),
            $"{Model.Stage} | White {Model.WhiteSet*100:0}% | Yolk {Model.YolkSet*100:0}% | {Model.YolkTemperature:0}°C");
        GUI.Label(new Rect(18,Screen.height-88,410,22),Time.time<noticeUntil?notice:help);
    }
}
