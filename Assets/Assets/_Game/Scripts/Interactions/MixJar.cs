using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Grabbable),typeof(Collider))]
public sealed class MixJar : MonoBehaviour
{
    public MixIngredient Ingredient { get; private set; }
    public float Remaining { get; private set; }
    public float Temperature { get; private set; }=20f;
    public float ShellWaste { get; set; }
    Collider body;GrabController grab;
    Transform fill,cap,pivot;
    MixJarStreamVisual flow;
    MixBowl receiverBowl;
    BreadingTray receiverTray;
    float accepted,nominal;
    Vector3 acceptedPoint;
    public float LastAccepted=>accepted;
    public bool StreamVisible=>flow&&flow.Visible;
    public Vector3 LastImpact {get;private set;}
    public Mesh StreamMesh=>flow?flow.StreamMesh:null;
    Material fillMaterial,mouthMaterial;
    float original;
    public bool Held=>body&&!body.enabled&&grab&&grab.HoldsSingle(GetComponent<Grabbable>());
    void Awake(){body=GetComponent<Collider>();}
    void Start()=>grab=FindAnyObjectByType<GrabController>();
    public void Configure(MixIngredient ingredient,float grams,float temperature)
    {
        Ingredient=ingredient;Remaining=original=Mathf.Max(0,grams);Temperature=temperature;
        GetComponent<Renderer>().enabled=false;
        pivot=new GameObject("Jar pouring artwork").transform; pivot.SetParent(transform,false);
        bool egg=ingredient==MixIngredient.White||ingredient==MixIngredient.Yolk;
        gameObject.name=ingredient==MixIngredient.Acid?"Lemon juice":ingredient.ToString();
        Color color=MixingSupply.IngredientColor(ingredient);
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
        accepted=nominal=0;receiverBowl=null;receiverTray=null;
        if(Held&&grab.InputActive&&Keyboard.current!=null&&Keyboard.current.spaceKey.isPressed&&Remaining>.001f)
        {
            var target=MixBowl.FindTarget(transform.position);
            if(target&&target.ClearVerticalPath(transform.position))
            {
                float rate=Ingredient==MixIngredient.Acid?8f:Ingredient==MixIngredient.White||Ingredient==MixIngredient.Yolk?30f:35f;
                nominal=rate*Time.deltaTime;
                accepted=PourInto(target,nominal);
                if(accepted>0){receiverBowl=target;acceptedPoint=transform.position;}
            }
            else if(Ingredient==MixIngredient.Flour)
            {
                var tray=BreadingTray.Nearest(transform.position,BreadingStage.Flour);
                if(tray)
                {
                    Vector3 landing=transform.position;
                    landing.y=tray.GetComponent<Collider>().bounds.max.y;
                    Physics.SyncTransforms();
                    if(!Physics.Linecast(transform.position,landing,out RaycastHit hit,Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)||hit.collider==tray.GetComponent<Collider>())
                    {
                        nominal=35f*Time.deltaTime;
                        accepted=PourInto(tray,nominal);
                        if(accepted>0){receiverTray=tray;acceptedPoint=transform.position;}
                    }
                }
            }
        }
        if(fill)
        {
            float ratio=original>.001f?Mathf.Clamp01(Remaining/original):0;
            fill.gameObject.SetActive(Remaining>.001f);
            fill.localScale=new Vector3(.83f,.33f*ratio,.83f);
            fill.localPosition=new Vector3(0,-.31f+.33f*ratio,0);
        }
    }
    void LateUpdate()
    {
        // Input order can move the held proxy later in the same frame.
        // Never redraw a validated transfer at a different unvalidated XZ.
        bool pouring=Held&&accepted>0f&&(receiverBowl||receiverTray)&&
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
        impact.y=receiverBowl?receiverBowl.ContentsSurfaceY(impact):
            receiverTray.GetComponent<Collider>().bounds.max.y+
            (.025f+.23f*Mathf.Clamp01(receiverTray.Grams/Mathf.Max(.001f,receiverTray.Capacity)))*
            receiverTray.transform.lossyScale.y;
        LastImpact=impact;
        if(!flow){flow=gameObject.AddComponent<MixJarStreamVisual>();flow.Configure(Ingredient);}
        flow.Show(origin,impact,accepted,nominal);
    }
    void ResetArt()
    {
        if(pivot)pivot.localRotation=Quaternion.identity;
        if(cap)cap.gameObject.SetActive(true);
        if(flow)flow.Hide();
    }
    void OnDisable(){accepted=0;ResetArt();}
    void OnDestroy(){if(mouthMaterial)Destroy(mouthMaterial);}
    public float PourInto(MixBowl target,float requested)
    {
        if(!target||Remaining<=.001f)return 0;
        float accepted=target.Add(Ingredient,Mathf.Min(Remaining,requested),Temperature);
        if(accepted<=0)return 0;
        float waste=ShellWaste*accepted/Remaining;
        ShellWaste-=waste;target.Batch.AccountShell(waste);
        Remaining=Mathf.Max(0,Remaining-accepted);return accepted;
    }
    public float PourInto(BreadingTray tray,float requested)
    {
        if(!tray||Ingredient!=MixIngredient.Flour||requested<=0f||Remaining<=.001f)return 0f;
        float accepted=tray.AddFlour(Mathf.Min(Remaining,requested),transform.position);
        Remaining=Mathf.Max(0f,Remaining-accepted);
        return accepted;
    }
    void OnGUI()
    {
        bool focused=grab&&grab.InputActive&&!grab.Holding&&Camera.main&&
            Physics.Raycast(Camera.main.ScreenPointToRay(grab.Pointer),out RaycastHit hit,5f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider==body;
        if(!Held&&!focused)return;
        GUI.Label(new Rect(Screen.width-340,10,330,26),$"{name}: {Remaining:0.0}g | SPACE over {(Ingredient==MixIngredient.Flour?"bowl / flour tray":"mixing bowl")}");
    }
}
