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
    BowlLiquidSurface fill;
    Material steel;
    Mesh bowlMesh;
    MixJarStreamVisual flow;
    MixIngredient flowIngredient;
    bool pHeld=true,spaceHeld=true,mHeld=true,styling;
    Vector3 styleStart,stylePrevious,styleAnchor,lastStyleDirection;
    SaucePlating styleTarget;
    float nextStyleAt,lastStyleStrength;
    bool styleMoved,styleChanged;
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
        fill=new BowlLiquidSurface(transform,IsPlatingSpoon?"Spoon contents":"Scoop fill");
    }
    void Start()=>grab=FindAnyObjectByType<GrabController>();
    public bool CanReceiveAt(Vector3 point)
    {
        if(!body||!body.enabled||Vector3.Dot(transform.up,Vector3.up)<.9f)return false;
        Vector3 d=point-transform.position;
        float radius=IsPlatingSpoon?.022f:.035f;
        return d.x*d.x+d.z*d.z<radius*radius&&d.y>=.025f&&d.y<1.10f;
    }
    public float ContentsSurfaceY(Vector3 worldPoint)=>fill==null?transform.position.y:fill.SurfaceY(worldPoint);
    public void ContentsImpact(Vector3 point,float grams){if(fill!=null&&grams>0){fill.SyncLevel(Batch);fill.Impact(point,grams);}}
    void Update()
    {
        var keys=Keyboard.current;
        bool p=keys!=null&&keys.pKey.isPressed;
        bool portion=p&&!pHeld;pHeld=p;
        bool space=keys!=null&&keys.spaceKey.isPressed;
        bool spaceEdge=space&&!spaceHeld;spaceHeld=space;
        bool poured=false;
        if(Held&&grab.InputActive&&keys!=null)
        {
            VesselReceiver target=VesselTransfer.Find(transform.position,this);
            if(keys.gKey.isPressed&&!keys.spaceKey.isPressed&&target!=null)
            {
                float mass=VesselTransfer.Scoop(target,Batch,80f*Time.deltaTime,transform.position);
                if(mass>0){ContentsImpact(transform.position,mass);Tell($"Scooping from {target.Name}");}
                else Tell(Batch.Room<=.001f?(IsPlatingSpoon?"Spoon full":"Scoop full"):"No reachable contents");
            }
            else if(IsPlatingSpoon&&keys.gKey.isPressed&&!space)
            {
                string scoopNotice="";
                float mass=VesselTransfer.Find(transform.position,this,false)==null?
                    SaucePlating.Scoop(transform.position,Batch,80f*Time.deltaTime,out scoopNotice):0f;
                if(mass>0){ContentsImpact(transform.position,mass);Tell("Collecting plated sauce");}
                else Tell(!string.IsNullOrEmpty(scoopNotice)?scoopNotice:Batch.Room<=.001f?"Spoon full":"Aim over reachable sauce");
            }
            else if(space&&target!=null)
            {
                int solids=grab.PourVesselCargo(target);
                if(solids>0)Tell($"Transferred {solids} piece(s) into {target.Name}");
                MixIngredient flowing=Batch.Dominant;
                var appearance=MixJarStreamVisual.Appearance.From(Batch);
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
                    flow.Show(transform.position,impact,mass,nominal,appearance);poured=true;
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
            if(portion)
            {
                if(VesselTransfer.Portion(Batch,transform.position,40f))Tell("Portion placed");
                else Tell("Aim over clear board / plate");
            }
        }
        if(!poured&&flow)flow.Hide();
        Batch.Advance(Time.deltaTime,0);
        fill?.Refresh(Batch,0);
    }
    void LateUpdate()
    {
        if(!IsPlatingSpoon)return;
        // GrabController has already applied this frame's actual pointer
        // movement. Sample the spoon's current physical path, not a stale
        // pose from the previous Update ordering.
        var keys=Keyboard.current;
        bool m=keys!=null&&keys.mKey.isPressed;
        bool mReleased=!m&&mHeld;mHeld=m;
        if(!Held||!grab.InputActive||keys==null||keys.spaceKey.isPressed||keys.gKey.isPressed||keys.pKey.isPressed)
        {CancelStyle();return;}
        if(m)UpdateStyle();
        else if(mReleased&&styling)
        {
            // Include the final movement on the key-release frame.
            if((transform.position-stylePrevious).sqrMagnitude>.000025f)UpdateStyle();
            EndStyle();
        }
    }
    void CancelStyle()
    {
        styling=false;styleTarget=null;styleMoved=false;styleChanged=false;
    }
    void UpdateStyle()
    {
        Vector3 point=transform.position;
        if(!styling)
        {
            styling=true;stylePrevious=point;styleMoved=false;styleChanged=false;
            styleTarget=null;lastStyleDirection=Vector3.zero;lastStyleStrength=-1f;nextStyleAt=0f;
            Tell("Hold M and sweep the spoon over sauce");
        }
        if(!styleTarget)
        {
            styleTarget=SaucePlating.SweptTarget(stylePrevious,point,out Vector3 contact);
            if(styleTarget)
            {
                styleStart=contact;styleAnchor=styleTarget.transform.position;
                Tell("Sauce reached • drag toward the clear plate");
            }
        }
        if(styleTarget)
        {
            Vector3 direction=point-styleStart;direction.y=0f;
            float distance=direction.magnitude;
            if(distance>.006f)
            {
                styleMoved=true;direction/=distance;
                float strength=Mathf.Clamp01((distance-.006f)/.075f);
                if(Time.unscaledTime>=nextStyleAt&&
                    (lastStyleStrength<0f||Mathf.Abs(strength-lastStyleStrength)>.025f||Vector3.Dot(direction,lastStyleDirection)<.997f))
                {
                    nextStyleAt=Time.unscaledTime+.045f;
                    lastStyleStrength=strength;lastStyleDirection=direction;
                    if(styleTarget.TryStroke(styleAnchor,direction,strength,true,out string message))
                    {
                        if(!styleChanged)KitchenSfx.PlayAt(KitchenSound.WetDip,styleTarget.transform.position,.16f);
                        styleChanged=true;
                    }
                    Tell(message);
                }
            }
        }
        stylePrevious=point;
    }
    void EndStyle()
    {
        // A stationary tap still shapes along the current spoon orientation;
        // a real drag has already changed the sauce visibly as it moved.
        if(styleTarget&&!styleMoved)
        {
            if(styleTarget.TryStroke(styleAnchor,transform.right,1f,false,out string message))
                KitchenSfx.PlayAt(KitchenSound.WetDip,styleTarget.transform.position,.16f);
            Tell(message);
        }
        else if(!styleTarget)Tell("Hold M and move the spoon over the sauce itself");
        CancelStyle();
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
        bool flavored=!Batch.ExtraFlavor.IsEmpty;
        float y=Screen.height-(CookerGameFlow.Demo!=null?174:112)-(flavored?22:0);
        GUI.Box(new Rect(10,y,480,53+(flavored?22:0)),"");
        GUI.Label(new Rect(18,y+2,468,22),$"{(IsPlatingSpoon?"Spoon":"Scoop")} • {Batch.Mass:0}/{Batch.MaxCapacity:0}g • {VesselTransfer.Describe(Batch)} • {Batch.Temperature:0}°C");
        GUI.Label(new Rect(18,y+24,468,22),Time.time<noticeUntil?notice:
            IsPlatingSpoon?"G collect • SPACE plate • Hold M, sweep over sauce":"Hold G collect • Tap SPACE over plate • P portion");
        if(flavored)GUI.Label(new Rect(18,y+46,468,22),VesselTransfer.FlavorSummary(Batch));
    }
    void OnDestroy(){fill?.Dispose();if(steel)Destroy(steel);if(bowlMesh)Destroy(bowlMesh);}
}
