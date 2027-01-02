using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Grabbable),typeof(Collider))]
public sealed class MixJar : MonoBehaviour
{
    public static readonly List<MixJar> All=new();
    public MixBatch Batch{get;private set;}=new MixBatch(60f);
    MixIngredient originalIngredient;
    LiquidBlendProfile blendProfile;
    public MixIngredient Ingredient=>Batch.Mass>.001f?Batch.Dominant:originalIngredient;
    public float Remaining=>Batch.Mass;
    public float Temperature=>Batch.Temperature;
    public float ShellWaste {get=>Batch.ShellWaste;set=>Batch.AccountShell(Mathf.Max(0,value-Batch.ShellWaste));}
    Collider body;GrabController grab;
    Transform fill,cap,pivot;
    MixJarStreamVisual flow;
    VesselReceiver receiver;
    MixIngredient flowIngredient;
    float accepted,nominal;
    MixJarStreamVisual.Appearance acceptedAppearance;
    MixIngredient acceptedIngredient;
    Vector3 acceptedPoint;
    public float LastAccepted=>accepted;
    public bool StreamVisible=>flow&&flow.Visible;
    public Vector3 LastImpact {get;private set;}
    public Mesh StreamMesh=>flow?flow.StreamMesh:null;
    Material fillMaterial,mouthMaterial;
    float original;
    public bool Held=>body&&!body.enabled&&grab&&grab.HoldsSingle(GetComponent<Grabbable>());
    void Awake(){body=GetComponent<Collider>();}
    void OnEnable()=>All.Add(this);
    public bool CanReceiveAt(Vector3 point)
    {
        if(!body||!body.enabled||Vector3.Dot(transform.up,Vector3.up)<.9f)return false;
        Vector3 d=point-transform.position;
        return d.x*d.x+d.z*d.z<.032f*.032f&&d.y>=.04f&&d.y<1.10f;
    }
    void Start()=>grab=FindAnyObjectByType<GrabController>();
    public void Configure(MixIngredient ingredient,float grams,float temperature)
    {
        originalIngredient=ingredient;original=Mathf.Max(60f,grams);
        Batch=new MixBatch(original);Batch.Add(ingredient,grams,temperature);
        ConfigureArt(ingredient,ingredient==MixIngredient.Acid?"Lemon juice":ingredient.ToString(),MixingSupply.IngredientColor(ingredient));
    }
    public bool ConfigureBlend(LiquidBlendProfile profile)
    {
        if(!profile||!profile.TryCreate(out MixBatch batch))return false;
        blendProfile=profile;Batch=batch;original=batch.MaxCapacity;originalIngredient=batch.Dominant;
        ConfigureArt(originalIngredient,profile.displayName,profile.containerColor);return true;
    }
    void ConfigureArt(MixIngredient ingredient,string label,Color color)
    {
        GetComponent<Renderer>().enabled=false;
        pivot=new GameObject("Jar pouring artwork").transform; pivot.SetParent(transform,false);
        bool egg=ingredient==MixIngredient.White||ingredient==MixIngredient.Yolk;
        gameObject.name=label;
        var shell=EggVisual.CreateMaterial(name+" container",egg?new Color(.77f,.83f,.86f):new Color(.79f,.84f,.81f),.42f,egg?.45f:.05f);
        fillMaterial=EggVisual.CreateMaterial(name+" contents",color,.44f);
        MixingSupply.Part(pivot,"Container",PrimitiveType.Cylinder,new Vector3(0,-.08f,0),new Vector3(.94f,.38f,.94f),shell);
        fill=MixingSupply.Part(pivot,"Measured contents",PrimitiveType.Cylinder,new Vector3(0,.01f,0),new Vector3(.83f,.33f,.83f),fillMaterial);
        // Dark recess plus a bright retaining rim give the opened vessel an
        // identifiable mouth rather than a stream from a sealed cylinder.
        mouthMaterial=EggVisual.CreateMaterial(name+" inner recess",new Color(.15f,.14f,.12f),.42f);
        MixingSupply.Part(pivot,"Pour opening",PrimitiveType.Cylinder,new Vector3(0,.307f,0),
            new Vector3(.76f,.006f,.76f),mouthMaterial);
        if(!egg)cap=MixingSupply.Part(pivot,"Lid",PrimitiveType.Cylinder,new Vector3(0,.43f,0),new Vector3(.96f,.065f,.96f),
            EggVisual.CreateMaterial(name+" lid",color,.32f));
    }
    void Update()
    {
        // This latch is set only by the genuine held-input transfer below;
        // public test/transfer methods never create decorative liquid.
        accepted=nominal=0;receiver=null;
        if(Held&&grab.InputActive&&Keyboard.current!=null&&Keyboard.current.spaceKey.isPressed&&Remaining>.001f)
        {
            var target=VesselTransfer.Find(transform.position,this);
            if(target!=null)
            {
                float rate=blendProfile?blendProfile.gramsPerSecond:Ingredient==MixIngredient.Acid?8f:Ingredient==MixIngredient.White||Ingredient==MixIngredient.Yolk?30f:35f;
                nominal=rate*Time.deltaTime;
                acceptedAppearance=MixJarStreamVisual.Appearance.From(Batch);acceptedIngredient=Ingredient;
                accepted=VesselTransfer.Pour(Batch,target,nominal,transform.position);
                if(accepted>0){receiver=target;acceptedPoint=transform.position;}
            }
        }
        if(fill)
        {
            float ratio=original>.001f?Mathf.Clamp01(Remaining/original):0;
            fill.gameObject.SetActive(Remaining>.001f);
            fill.localScale=new Vector3(.83f,.33f*ratio,.83f);
            fill.localPosition=new Vector3(0,-.31f+.33f*ratio,0);
            if(fillMaterial&&Remaining>.001f){var visual=MixJarStreamVisual.Appearance.From(Batch);EggVisual.Paint(fillMaterial,visual.Color,visual.Smooth,visual.Alpha);}
        }
    }
    void LateUpdate()
    {
        // Input order can move the held proxy later in the same frame.
        // Never redraw a validated transfer at a different unvalidated XZ.
        bool pouring=Held&&accepted>0f&&receiver!=null&&receiver.Owner&&
            (transform.position-acceptedPoint).sqrMagnitude<.015f*.015f;
        if(!pouring){ResetArt();return;}
        // Flip only visual art, never the box proxy or position used for
        // authority. The open mouth is aligned with the validated vertical
        // path, so the accepted stream does not fake a sideways trajectory.
        if(pivot)pivot.rotation=Quaternion.LookRotation(Vector3.forward,Vector3.down);
        if(cap)cap.gameObject.SetActive(false);
        Vector3 origin=pivot?pivot.TransformPoint(new Vector3(0,.315f,0)):transform.position;
        // The transferred stream's XZ is always the path already checked by
        // the authority. Use the actual cosmetic contents height, not an
        // artificial hover point above the rim.
        origin.x=transform.position.x;origin.z=transform.position.z;
        Vector3 impact=new Vector3(acceptedPoint.x,0,acceptedPoint.z);
        impact.y=receiver.ContentsY(impact);
        LastImpact=impact;
        if(!flow||flowIngredient!=acceptedIngredient)
        {
            if(flow){flow.Hide();Destroy(flow);}
            flow=gameObject.AddComponent<MixJarStreamVisual>();flowIngredient=acceptedIngredient;flow.Configure(acceptedIngredient);
        }
        flow.Show(origin,impact,accepted,nominal,acceptedAppearance);
    }
    void ResetArt()
    {
        if(pivot)pivot.localRotation=Quaternion.identity;
        if(cap)cap.gameObject.SetActive(true);
        if(flow)flow.Hide();
    }
    void OnDisable(){All.Remove(this);accepted=0;ResetArt();}
    void OnDestroy(){if(mouthMaterial)Destroy(mouthMaterial);}
    public float PourInto(MixBowl target,float requested)
        =>target?VesselTransfer.Pour(Batch,new VesselReceiver(target),requested,transform.position):0;
    public float PourInto(BreadingTray tray,float requested)
        =>tray?VesselTransfer.Pour(Batch,new VesselReceiver(tray),requested,transform.position):0;
    public float PourInto(Pan pan,float requested)
        =>pan?VesselTransfer.Pour(Batch,new VesselReceiver(pan),requested,transform.position):0;
    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        bool focused=grab&&grab.InputActive&&!grab.Holding&&Camera.main&&
            Physics.Raycast(Camera.main.ScreenPointToRay(grab.Pointer),out RaycastHit hit,5f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider==body;
        if(!Held&&!focused)return;
        GUI.Label(new Rect(Screen.width-340,10,330,26),$"{(blendProfile?blendProfile.displayName+" / ":"")}{VesselTransfer.Describe(Batch)}: {Remaining:0.0}g | SPACE over vessel");
        if(!Batch.ExtraFlavor.IsEmpty)GUI.Label(new Rect(Screen.width-340,34,330,24),VesselTransfer.FlavorSummary(Batch));
    }
}
