using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Small bowl shares the same compositional contents as all other vessels.
// Historical whole-egg beating and omelette actions remain valid shortcuts.
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Grabbable),typeof(Collider))]
public sealed class EggBowl : MonoBehaviour
{
    public static readonly List<EggBowl> All = new();
    public const float Capacity=EggMixModel.Capacity;
    public MixBatch Batch{get;}=new MixBatch(Capacity);
    public float WhiteGrams=>Batch[MixIngredient.White];
    public float YolkGrams=>Batch[MixIngredient.Yolk];
    public float DiscardedShellGrams=>Batch.ShellWaste;
    public float TotalGrams=>Batch.Mass;
    public float Mixing=>Batch.OnlyEgg?Batch.EggMixing:Batch.Progress;
    public float Temperature=>Batch.Temperature;
    public bool Beaten=>Batch.OnlyEgg&&Mixing>=.999f;
    Collider body;
    GrabController grab;
    EggBowlVisual visual;
    MixJarStreamVisual stream;
    MixIngredient streamIngredient;
    bool spaceHeld=true,pHeld=true;
    float noticeUntil;string notice="";

    void OnEnable()=>All.Add(this);
    void OnDisable(){All.Remove(this);if(stream)stream.Hide();}
    void Awake()
    {
        body=GetComponent<Collider>();
        visual=gameObject.AddComponent<EggBowlVisual>();
    }
    void Start()=>grab=FindAnyObjectByType<GrabController>();

    public float ContentsSurfaceY(Vector3 point)=>visual?visual.SurfaceY(point):body.bounds.max.y;
    public void ContentsImpact(Vector3 point,float grams){if(visual)visual.Impact(point,grams,Batch);}
    public bool CanReceiveAt(Vector3 point)
    {
        if (!body || !body.enabled||Vector3.Dot(transform.up,Vector3.up)<.9f) return false;
        Vector3 d=point-transform.position;
        return new Vector2(d.x,d.z).magnitude<.075f &&
               d.y>=.02f && d.y<1.10f;
    }

    public bool TryAcceptEgg(EggState egg,GrabController controller,bool onlyWhite=false,bool onlyYolk=false)
    {
        if (!egg || !controller || !egg.Model.CanCrack || onlyWhite&&onlyYolk||
            !CanReceiveAt(egg.transform.position))return false;
        var target=new VesselReceiver(this);
        if(!target.ClearPath(egg.transform.position))return false;
        var model=egg.Model;
        float w=onlyYolk?0:model.WhiteGrams,y=onlyWhite?0:model.YolkGrams;
        if(w+y>Batch.Room+.0001f)return false;
        float other=onlyWhite?model.YolkGrams:onlyYolk?model.WhiteGrams:0;
        Vector3 cup=Vector3.zero;
        if(other>0&&!MixingSupply.TryFreeCupNear(transform.position,out cup))return false;
        if (!controller.TryConsumeHeldSingle(egg.GetComponent<Grabbable>())) return false;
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
        egg.gameObject.SetActive(false);
        Destroy(egg.gameObject);
        return true;
    }

    public EggCookingModel TakeForCoating(float requestedGrams)
    {
        if(!Beaten||!Batch.ExtraFlavor.IsEmpty||requestedGrams<=.001f)return null;
        var part=Batch.Take(requestedGrams);
        if(part==null)return null;
        Batch.AccountShell(part.ShellWaste); // shell is discarded, never an edible coating
        return EggCookingModel.NewBeaten(part[MixIngredient.White],part[MixIngredient.Yolk],0f,part.Temperature);
    }

    public bool TryPourIntoSkillet()
    {
        // Original omelette/scramble remains a real EggState. Other
        // compositions and other vessels use the common pan batch.
        if (!Beaten || !Batch.ExtraFlavor.IsEmpty || WhiteGrams<=.001f||YolkGrams<=.001f||
            !EggSupply.TryFindBeatenPan(transform.position,TotalGrams,out Pan pan,
                                                  out Vector3 center,out Vector3 size)) return false;
        var model=EggCookingModel.NewBeaten(WhiteGrams,YolkGrams,DiscardedShellGrams,Temperature);
        var created=EggSupply.Create(center,size,model);
        if (!created) return false;
        Batch.Take(Batch.Mass);
        return true;
    }

    void Update()
    {
        var keyboard=Keyboard.current;
        bool space=keyboard!=null && keyboard.spaceKey.isPressed;
        bool edge=space&&!spaceHeld;spaceHeld=space;
        bool p=keyboard!=null&&keyboard.pKey.isPressed;
        bool portion=p&&!pHeld;pHeld=p;
        bool held=body && !body.enabled && grab && grab.HoldsSingle(GetComponent<Grabbable>());
        bool active=grab&&grab.InputActive;
        bool mixing=held&&active&&keyboard!=null&&keyboard.mKey.isPressed&&TotalGrams>.001f;
        if(mixing&&Batch.OnlyEgg)Batch.BeatLegacy(Time.deltaTime);
        else Batch.Advance(Time.deltaTime,mixing?1f:0f);
        float accepted=0f;
        VesselReceiver target=null;
        MixIngredient flowing=Batch.Dominant;
        var appearance=MixJarStreamVisual.Appearance.From(Batch);
        if(held&&active&&space)
        {
            target=VesselTransfer.Find(transform.position,this);
            if(target!=null)
            {
                int solids=grab.PourVesselCargo(target);
                if(solids>0)Tell($"Transferred {solids} piece(s) into {target.Name}");
            }
            if(target!=null&&Batch.Mass>.001f)
            {
                if(edge&&target.Owner is BreadingTray tray&&tray.Stage==BreadingStage.Wash&&Beaten&&Batch.ExtraFlavor.IsEmpty&&tray.CanUseNativeInventory)
                    accepted=tray.FillFromBowl(this);
                else if(target.Owner is Pan&&Beaten&&WhiteGrams>.001f&&YolkGrams>.001f&&edge&&TryPourIntoSkillet())
                    Tell("Beaten egg in skillet");
                else
                    accepted=VesselTransfer.Pour(Batch,target,Mathf.Min(Batch.Mass,70f*Time.deltaTime),transform.position);
                if(accepted>0)Tell($"{VesselTransfer.Describe(Batch)} • transfer to {target.Name}");
                else if(edge&&Batch.Mass>.001f)Tell("Destination full or blocked");
            }
            else if(edge)Tell("Aim above an open vessel");
        }
        if(held&&active&&portion)
        {
            if(VesselTransfer.Portion(Batch,transform.position))Tell("Portion placed");
            else Tell("Aim over clear board / plate");
        }
        if(accepted>0&&target!=null)
        {
            if(!stream||streamIngredient!=flowing)
            {
                if(stream){Destroy(stream);stream=null;}
                stream=gameObject.AddComponent<MixJarStreamVisual>();streamIngredient=flowing;stream.Configure(flowing);
            }
            Vector3 impact=new Vector3(transform.position.x,target.ContentsY(transform.position),transform.position.z);
            stream.Show(transform.position,impact,accepted,Mathf.Max(.001f,70f*Time.deltaTime),appearance);
        }
        else if(stream)stream.Hide();
        visual.Refresh(this,mixing);
    }
    void Tell(string value){notice=value;noticeUntil=Time.time+2.3f;}

    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        if (!body || body.enabled) return;
        GUI.Box(new Rect(10,Screen.height-112,480,53),"");
        GUI.Label(new Rect(18,Screen.height-110,468,22),
            $"Small bowl: {TotalGrams:0}/{Capacity:0}g | {(Beaten?"Beaten":VesselTransfer.Describe(Batch))} | {Temperature:0}°C");
        GUI.Label(new Rect(18,Screen.height-88,468,22),Time.time<noticeUntil?notice:
            "X crack / Shift/Ctrl separate • M mix • SPACE pour • P portion");
    }
}
