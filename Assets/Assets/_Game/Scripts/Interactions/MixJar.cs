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
    Transform fill,cap;
    Material fillMaterial;
    float original;
    public bool Held=>body&&!body.enabled&&grab&&grab.HoldsSingle(GetComponent<Grabbable>());
    void Awake(){body=GetComponent<Collider>();}
    void Start()=>grab=FindAnyObjectByType<GrabController>();
    public void Configure(MixIngredient ingredient,float grams,float temperature)
    {
        Ingredient=ingredient;Remaining=original=Mathf.Max(0,grams);Temperature=temperature;
        GetComponent<Renderer>().enabled=false;
        bool egg=ingredient==MixIngredient.White||ingredient==MixIngredient.Yolk;
        gameObject.name=ingredient==MixIngredient.Acid?"Lemon juice":ingredient.ToString();
        Color color=MixingSupply.IngredientColor(ingredient);
        var shell=EggVisual.CreateMaterial(name+" container",egg?new Color(.77f,.83f,.86f):new Color(.79f,.84f,.81f),.42f,egg?.45f:.05f);
        fillMaterial=EggVisual.CreateMaterial(name+" contents",color,.44f);
        MixingSupply.Part(transform,"Container",PrimitiveType.Cylinder,new Vector3(0,-.08f,0),new Vector3(.94f,.38f,.94f),shell);
        fill=MixingSupply.Part(transform,"Measured contents",PrimitiveType.Cylinder,new Vector3(0,.01f,0),new Vector3(.83f,.33f,.83f),fillMaterial);
        if(!egg)cap=MixingSupply.Part(transform,"Lid",PrimitiveType.Cylinder,new Vector3(0,.43f,0),new Vector3(.96f,.065f,.96f),
            EggVisual.CreateMaterial(name+" lid",color,.32f));
    }
    void Update()
    {
        if(Held&&grab.InputActive&&Keyboard.current!=null&&Keyboard.current.spaceKey.isPressed&&Remaining>.001f)
        {
            var target=MixBowl.FindTarget(transform.position);
            if(target&&target.ClearVerticalPath(transform.position))
            {
                float rate=Ingredient==MixIngredient.Acid?8f:Ingredient==MixIngredient.White||Ingredient==MixIngredient.Yolk?30f:35f;
                PourInto(target,rate*Time.deltaTime);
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
                        PourInto(tray,35f*Time.deltaTime);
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
