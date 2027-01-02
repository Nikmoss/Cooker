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
    bool spaceHeld=true,pHeld=true;
    string notice="";
    float noticeUntil;
    public float SurfaceY => body.bounds.max.y-.001f;
    // Render-only impact surface; authority still uses the real collider rim.
    public float ContentsSurfaceY(Vector3 point)=>art?art.SurfaceY(point):SurfaceY;
    public bool Upright=>Vector3.Dot(transform.up,Vector3.up)>.9f;
    public bool IsHeld=>body&&!body.enabled;
    void OnEnable()=>All.Add(this);
    void OnDisable(){All.Remove(this);if(whisk){whisk.Stop();whisk.volume=0f;}}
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
        if(!food||!food.data||!food.data.canMelt||!food.data.meltedLiquid||
          food.data.meltedLiquid.liquidName!="Butter"||!ClearVerticalPath(food.transform.position))return false;
        if(food.amount<=.001f||food.amount>Batch.Room+.0001f){Tell("Cut a smaller butter piece first");return false;}
        if(!grab.TryConsumeHeldSingle(food.GetComponent<Grabbable>()))return false;
        Batch.Add(MixIngredient.Butter,food.amount,food.temperature);
        food.gameObject.SetActive(false);Destroy(food.gameObject);Tell("Butter added");return true;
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
        if(ownHeld&&edge&&Batch.Result==MixResult.BeatenEgg)PourEgg();
        if(ownHeld&&portion)Dispense();
        art.Refresh(Batch,agitation);
    }
    void PourEgg()
    {
        var wash=BreadingTray.Nearest(transform.position,BreadingStage.Wash);
        if(wash)
        {
            float filled=wash.FillFromMixBowl(this);
            Tell(filled>0f?$"{filled:0}g beaten egg added to wash tray":"Wash tray full or blocked");
            return;
        }
        if(!EggSupply.TryFindBeatenPan(transform.position,Batch.Mass,out Pan pan,out Vector3 center,out Vector3 size))
        {Tell("Aim over an open shallow skillet");return;}
        var model=EggCookingModel.NewBeaten(Batch[MixIngredient.White],Batch[MixIngredient.Yolk],Batch.ShellWaste,Batch.Temperature);
        if(!EggSupply.Create(center,size,model))return;
        Batch.Take(Batch.Mass);
        KitchenSfx.PlayAt(KitchenSound.WetDip,center,.24f);
        Tell("Beaten egg poured into skillet");
    }
    void Dispense()
    {
        if(Batch.Result==MixResult.BeatenEgg){Tell("SPACE over clear skillet to pour beaten egg");return;}
        if(!Batch.Finished){Tell("Finish the mixture before portioning");return;}
        MixResult result=Batch.Result;
        var food=TryDispenseAt(transform.position);
        if(!food){Tell("Aim over a clear board or plate");return;}
        Tell($"{food.amount:0}g {result} portioned");
    }
    public FoodState TryDispenseAt(Vector3 desired)
    {
        if(!Batch.Finished||Batch.Result==MixResult.BeatenEgg)return null;
        MixResult result=Batch.Result;
        float nominal=result==MixResult.Dough?70:40;
        float mass=Batch.Mass<nominal+10?Batch.Mass:nominal;
        Vector3 size=MixingSupply.PortionSize(result,mass);
        if(!MixingSupply.TrySupportedCenter(desired,size,true,out Vector3 center))return null;
        var part=Batch.Take(mass);
        return part==null?null:MixingSupply.SpawnPortion(center,size,result,part);
    }
    void OnGUI()
    {
        if(!Focused())return;
        string status=Batch.Result==MixResult.Unmixed&&Batch.Candidate!=MixResult.Unmixed?
            $"{Batch.Candidate} {Batch.Progress*100:0}%":Batch.Result.ToString();
        GUI.Box(new Rect(10,Screen.height-150,520,86),"");
        GUI.Label(new Rect(18,Screen.height-147,508,22),
            $"Mixture • {Batch.Mass:0}/{MixBatch.Capacity:0}g • {Batch.Temperature:0}°C • {status}");
        string contents="";
        foreach(MixIngredient c in System.Enum.GetValues(typeof(MixIngredient)))
            if(Batch[c]>.01f)contents+=$"{c} {Batch[c]:0}g  ";
        GUI.Label(new Rect(18,Screen.height-125,508,25),contents);
        GUI.Label(new Rect(18,Screen.height-101,508,26),Time.time<noticeUntil?notice:
            Batch.Result==MixResult.BeatenEgg?"SPACE over skillet / egg wash tray":Batch.Finished?"Hold bowl over clear support • P portion; M whisk":
            "SPACE add ingredients • X crack / SHIFT white / CTRL yolk • M whisk");
    }
}
