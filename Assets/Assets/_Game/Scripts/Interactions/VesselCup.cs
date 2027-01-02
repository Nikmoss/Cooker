using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// A small physical measuring scoop lets fixed pans and trays participate in
// the same transfer system without detaching cookware from its burner.
[RequireComponent(typeof(Grabbable),typeof(Collider))]
public sealed class VesselCup:MonoBehaviour
{
    public static readonly List<VesselCup> All=new();
    public const float Capacity=100f;
    public const float SpoonCapacity=20f;
    public MixBatch Batch{get;private set;}=new MixBatch(Capacity);
    public bool IsPlatingSpoon{get;private set;}
    Collider body;
    GrabController grab;
    Transform fill;
    Material material,steel;
    Mesh bowlMesh;
    MixJarStreamVisual flow;
    MixIngredient flowIngredient;
    bool pHeld=true,spaceHeld=true,mHeld=true,styling;
    Vector3 styleStart;
    string notice="";
    float noticeUntil;
    public bool Held=>body&&!body.enabled&&grab&&grab.HoldsSingle(GetComponent<Grabbable>());

    public static VesselCup Spawn(Vector3 center)
    {
        var root=GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name="Transfer scoop";
        root.transform.SetPositionAndRotation(center,Quaternion.identity);
        root.transform.localScale=new Vector3(.085f,.055f,.085f);
        root.AddComponent<Grabbable>();
        return root.AddComponent<VesselCup>();
    }
    public static VesselCup SpawnPlatingSpoon(Vector3 center)
    {
        var root=GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.SetActive(false);root.name="Plating spoon";
        root.transform.SetPositionAndRotation(center,Quaternion.identity);
        root.transform.localScale=new Vector3(.057f,.022f,.043f);
        root.AddComponent<Grabbable>();
        var spoon=root.AddComponent<VesselCup>();
        spoon.IsPlatingSpoon=true;spoon.Batch=new MixBatch(SpoonCapacity);
        root.SetActive(true);return spoon;
    }
    void OnEnable()=>All.Add(this);
    void OnDisable(){All.Remove(this);if(flow)flow.Hide();}
    void Awake()
    {
        body=GetComponent<Collider>();
        GetComponent<Renderer>().enabled=false;
        bowlMesh=EggMeshFactory.Bowl();
        steel=EggVisual.CreateMaterial("Transfer scoop steel",new Color(.65f,.73f,.78f),.47f,.82f);
        material=EggVisual.CreateMaterial("Scoop contents",new Color(.87f,.82f,.62f),.52f);
        var bowl=new GameObject("Scoop cup");bowl.transform.SetParent(transform,false);
        bowl.AddComponent<MeshFilter>().sharedMesh=bowlMesh;
        bowl.AddComponent<MeshRenderer>().sharedMaterials=new[]{steel,steel};
        // The small spoon uses a genuine shallow oval bowl and longer,
        // softly rounded steel handle; both remain visual-only extensions
        // of the proven held receiver head.
        if(IsPlatingSpoon)
        {
            MixingSupply.Part(transform,"Spoon stem",PrimitiveType.Sphere,new Vector3(1.13f,.04f,0),new Vector3(1.66f,.18f,.18f),steel);
            MixingSupply.Part(transform,"Rounded spoon grip",PrimitiveType.Sphere,new Vector3(2.07f,.04f,0),new Vector3(1.14f,.20f,.30f),steel);
        }
        else MixingSupply.Part(transform,"Scoop grip",PrimitiveType.Cube,new Vector3(.79f,.10f,0),new Vector3(.75f,.14f,.22f),steel);
        fill=MixingSupply.Part(transform,"Scoop fill",PrimitiveType.Sphere,new Vector3(0,-.12f,0),new Vector3(.80f,.12f,.80f),material);
        fill.gameObject.SetActive(false);
    }
    void Start()=>grab=FindAnyObjectByType<GrabController>();
    public bool CanReceiveAt(Vector3 point)
    {
        if(!body||!body.enabled||Vector3.Dot(transform.up,Vector3.up)<.9f)return false;
        Vector3 d=point-transform.position;
        float radius=IsPlatingSpoon?.022f:.035f;
        return d.x*d.x+d.z*d.z<radius*radius&&d.y>=.025f&&d.y<1.10f;
    }
    void Update()
    {
        var keys=Keyboard.current;
        bool p=keys!=null&&keys.pKey.isPressed;
        bool portion=p&&!pHeld;pHeld=p;
        bool space=keys!=null&&keys.spaceKey.isPressed;
        bool spaceEdge=space&&!spaceHeld;spaceHeld=space;
        bool m=keys!=null&&keys.mKey.isPressed;
        bool mEdge=m&&!mHeld,mReleased=!m&&mHeld;mHeld=m;
        bool poured=false;
        if(Held&&grab.InputActive&&keys!=null)
        {
            VesselReceiver target=VesselTransfer.Find(transform.position,this);
            if(keys.gKey.isPressed&&!keys.spaceKey.isPressed&&target!=null)
            {
                float mass=VesselTransfer.Scoop(target,Batch,80f*Time.deltaTime,transform.position);
                if(mass>0)Tell($"Scooping from {target.Name}");
                else Tell(Batch.Room<=.001f?(IsPlatingSpoon?"Spoon full":"Scoop full"):"No reachable contents");
            }
            else if(IsPlatingSpoon&&keys.gKey.isPressed&&!space)
            {
                float mass=VesselTransfer.Find(transform.position,this,false)==null?
                    SaucePlating.Scoop(transform.position,Batch,80f*Time.deltaTime):0f;
                if(mass>0)Tell("Collecting plated sauce");
                else Tell(Batch.Room<=.001f?"Spoon full":"Aim over reachable sauce");
            }
            else if(space&&target!=null)
            {
                int solids=grab.PourVesselCargo(target);
                if(solids>0)Tell($"Transferred {solids} piece(s) into {target.Name}");
                MixIngredient flowing=Batch.Dominant;
                float nominal=75f*Time.deltaTime;
                float mass=VesselTransfer.Pour(Batch,target,nominal,transform.position);
                if(mass>0)
                {
                    if(!flow||flowIngredient!=flowing)
                    {
                        if(flow){flow.Hide();Destroy(flow);}
                        flow=gameObject.AddComponent<MixJarStreamVisual>();flowIngredient=flowing;flow.Configure(flowing);
                    }
                    Vector3 impact=new Vector3(transform.position.x,target.ContentsY(transform.position),transform.position.z);
                    flow.Show(transform.position,impact,mass,nominal);poured=true;
                    Tell($"Pouring into {target.Name}");
                }
                else if(solids==0)Tell("Destination full or blocked");
            }
            else if(spaceEdge)
            {
                // A blocked vessel stays blocked; never send its contents
                // through that vessel into a lower plate.
                if(VesselTransfer.Find(transform.position,this,false)!=null)Tell("Destination blocked");
                else
                {
                    var served=VesselTransfer.PortionOnPlate(Batch,transform.position,out bool aimed,IsPlatingSpoon?SpoonCapacity:40f);
                    if(served){Tell($"{served.amount:0}g served on plate");KitchenSfx.PlayAt(KitchenSound.WetDip,served.transform.position,.22f);}
                    else Tell(Batch.Mass<=.001f?(IsPlatingSpoon?"Spoon empty":"Scoop empty"):aimed?"Plate blocked or full • contents kept":"Aim over a vessel or plate");
                }
            }
            if(IsPlatingSpoon)
            {
                if(mEdge&&!space&&!keys.gKey.isPressed){styleStart=transform.position;styling=true;Tell("Drag the spoon, then release M");}
                if(styling&&mReleased)
                {
                    styling=false;
                    Vector3 direction=transform.position-styleStart;direction.y=0f;
                    bool dragged=direction.sqrMagnitude>.018f*.018f;
                    if(!dragged)direction=transform.right;
                    if(SaucePlating.TryStyle(styleStart,direction,out string message,dragged))
                        KitchenSfx.PlayAt(KitchenSound.WetDip,styleStart,.16f);
                    Tell(message);
                }
            }
            if(portion)
            {
                if(VesselTransfer.Portion(Batch,transform.position,40f))Tell("Portion placed");
                else Tell("Aim over clear board / plate");
            }
        }
        else styling=false;
        if(!poured&&flow)flow.Hide();
        Batch.Advance(Time.deltaTime,0);
        if(fill)
        {
            float ratio=Mathf.Clamp01(Batch.Mass/Batch.MaxCapacity);
            fill.gameObject.SetActive(Batch.Mass>.001f);
            fill.localScale=new Vector3(.80f,.12f+ratio*.40f,.80f);
            fill.localPosition=new Vector3(0,Mathf.Lerp(-.16f,.12f,ratio),0);
            if(Batch.Mass>.001f)EggVisual.Paint(material,VesselTransfer.ColorOf(Batch),.55f);
        }
    }
    void Tell(string value){notice=value;noticeUntil=Time.time+1.8f;}
    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        if(!Held)
        {
            if(!grab||!grab.InputActive||!Camera.main)return;
            Vector3 p=Camera.main.WorldToScreenPoint(transform.position+Vector3.up*.03f);
            if(p.z>0&&p.x>64&&p.x<Screen.width-64)
                GUI.Box(new Rect(p.x-64,Screen.height-p.y,128,22),$"{(IsPlatingSpoon?"SPOON":"SCOOP")} {Batch.Mass:0}g");
            return;
        }
        float y=Screen.height-(CookerGameFlow.Demo!=null?174:112);
        GUI.Box(new Rect(10,y,480,53),"");
        GUI.Label(new Rect(18,y+2,468,22),$"{(IsPlatingSpoon?"Spoon":"Scoop")} • {Batch.Mass:0}/{Batch.MaxCapacity:0}g • {VesselTransfer.Describe(Batch)} • {Batch.Temperature:0}°C");
        GUI.Label(new Rect(18,y+24,468,22),Time.time<noticeUntil?notice:
            IsPlatingSpoon?"G collect • SPACE plate • Hold M and drag to style":"Hold G collect • Tap SPACE over plate • P portion");
    }
    void OnDestroy(){if(material)Destroy(material);if(steel)Destroy(steel);if(bowlMesh)Destroy(bowlMesh);}
}
