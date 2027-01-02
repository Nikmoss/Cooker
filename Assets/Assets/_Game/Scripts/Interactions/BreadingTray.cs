using System.Collections.Generic;
using UnityEngine;


// A fixed physical prep tray, not a held ingredient. All rim/fill art has
// no collider; its original root box owns real placement support. Dipping
// uses the actual supported face and tray-center footprint on fresh physical contact.
[DefaultExecutionOrder(105)]
[RequireComponent(typeof(Collider),typeof(MeshRenderer),typeof(MeshFilter))]
public sealed class BreadingTray : MonoBehaviour
{
    public static readonly List<BreadingTray> All=new();
    public BreadingStage Stage { get; private set; }
    BreadingInventory inventory;
    public float Grams=>inventory==null?0f:inventory.Grams;
    public float Capacity=>inventory==null?0f:inventory.Capacity;
    public float FreeCapacity=>inventory==null?0f:inventory.FreeCapacity;
    public BreadingPortion Contents=>inventory==null?default:inventory.Contents;

    GrabController grab;
    Transform fill;
    Material metal,coating;
    Texture2D grain;
    FoodState targeted;
    readonly HashSet<FoodState> contacts=new();
    readonly HashSet<FoodState> currentContacts=new();
    float lastDipSound=-10f;

    void OnEnable()=>All.Add(this);
    void OnDisable(){All.Remove(this);targeted=null;contacts.Clear();currentContacts.Clear();}
    void Start()=>grab=FindAnyObjectByType<GrabController>();

    public void Configure(BreadingStage stage,float stock)
    {
        Stage=stage;inventory=new BreadingInventory(stage,stock);
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader)shader=Shader.Find("Standard");
        metal=new Material(shader){name="Breading tray brushed steel"};
        metal.SetColor("_BaseColor",new Color(.47f,.49f,.50f));
        metal.SetFloat("_Metallic",.64f);metal.SetFloat("_Smoothness",.46f);
        GetComponent<MeshRenderer>().sharedMaterial=metal;
        Mesh cube=GetComponent<MeshFilter>().sharedMesh;
        // Stationary rounded-looking shallow liner: actual support is the
        // root collider. The four raised rim pieces have no collider.
        AddArt(cube,metal,"Tray rim",new Vector3(-.478f,.62f,0),new Vector3(.044f,.30f,1f));
        AddArt(cube,metal,"Tray rim",new Vector3(.478f,.62f,0),new Vector3(.044f,.30f,1f));
        AddArt(cube,metal,"Tray rim",new Vector3(0,.62f,-.474f),new Vector3(.912f,.30f,.052f));
        AddArt(cube,metal,"Tray rim",new Vector3(0,.62f,.474f),new Vector3(.912f,.30f,.052f));
        coating=new Material(shader){name=stage+" tray contents"};
        Color color=stage==BreadingStage.Flour?new Color(.96f,.925f,.84f):
            stage==BreadingStage.Wash?new Color(.91f,.72f,.28f):new Color(.80f,.58f,.30f);
        coating.SetColor("_BaseColor",color);coating.SetFloat("_Metallic",0);
        coating.SetFloat("_Smoothness",stage==BreadingStage.Wash?.68f:.18f);
        if(stage!=BreadingStage.Wash)
        {
            grain=MakeGrain(stage);coating.SetTexture("_BaseMap",grain);
        }
        fill=AddArt(cube,coating,"Finite actual contents",new Vector3(0,.54f,0),new Vector3(.91f,.08f,.90f));
        RefreshFill();
    }

    Transform AddArt(Mesh cube,Material m,string label,Vector3 localPos,Vector3 size)
    {
        var go=new GameObject(label);
        go.transform.SetParent(transform,false);
        go.transform.localPosition=localPos;
        go.transform.localScale=size;
        go.AddComponent<MeshFilter>().sharedMesh=cube;
        go.AddComponent<MeshRenderer>().sharedMaterial=m;
        return go.transform;
    }

    static Texture2D MakeGrain(BreadingStage stage)
    {
        const int n=64;
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            // Fixed original grain, no random state or downloaded textures.
            uint a=unchecked((uint)(x*73856093 ^ y*19349663 ^ (x/3+y/3)*83492791));
            a^=a>>13;a=unchecked(a*1274126177u);a^=a>>16;
            int value=stage==BreadingStage.Flour?229-(int)(a%26u):195-(int)(a%75u);
            pixels[y*n+x]=new Color32((byte)value,(byte)value,(byte)value,255);
        }
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,false)
        {name=stage+" original grain",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
        tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
    }

    void RefreshFill()
    {
        if(!fill)return;
        float fraction=Grams/Mathf.Max(.001f,Capacity);
        fill.gameObject.SetActive(Grams>.001f);
        float height=.025f+.23f*Mathf.Clamp01(fraction);
        fill.localScale=new Vector3(.91f,height,.90f);
        fill.localPosition=new Vector3(0,.50f+height*.5f,0);
    }

    public bool CanReceiveAt(Vector3 point)
    {
        if(inventory==null)return false;
        Vector3 p=transform.InverseTransformPoint(point);
        // Actual held center is inside the liner and above its physical
        // support. Horizontal offsets use real scaled tray dimensions.
        float y=point.y-transform.position.y;
        return Mathf.Abs(p.x)<.45f&&Mathf.Abs(p.z)<.44f&&y>=.015f&&y<=1.05f;
    }

    public static BreadingTray Nearest(Vector3 point,BreadingStage? stage=null)
    {
        BreadingTray best=null;float score=float.PositiveInfinity;
        foreach(var tray in All)
        {
            if(!tray||(stage.HasValue&&tray.Stage!=stage.Value)||!tray.CanReceiveAt(point))continue;
            Vector3 d=point-tray.transform.position;
            float cost=d.x*d.x+d.z*d.z;
            if(cost<score){score=cost;best=tray;}
        }
        return best;
    }

    // Destination capacity and actual contact checked before modifying bowl.
    // The returned edible aliquot cannot contain shell, and no new egg is made.
    public float FillFromBowl(EggBowl bowl)
    {
        if(Stage!=BreadingStage.Wash||inventory==null||!bowl||!bowl.Beaten||
           !CanReceiveAt(bowl.transform.position)||FreeCapacity<=.001f)return 0f;
        float requested=Mathf.Min(FreeCapacity,bowl.TotalGrams);
        // A beaten bowl's public API returns exactly these proportional
        // constituents with no shell attribution; no asynchronous mutation.
        var portion=bowl.TakeForCoating(requested);
        if(portion==null||!inventory.AddWash(portion))return 0f;
        RefreshFill();KitchenSfx.PlayAt(KitchenSound.WetDip,transform.position,.24f);return portion.EdibleGrams;
    }

    public float AddFlour(float requested,Vector3 pourPoint)
    {
        if(Stage!=BreadingStage.Flour||inventory==null||!CanReceiveAt(pourPoint))return 0f;
        float accepted=inventory.AddFlour(requested);
        if(accepted>0)RefreshFill();
        return accepted;
    }

    // The general mixer can also supply real beaten egg wash. The same
    // proportional components and capacity contract are used by both bowls.
    public float FillFromMixBowl(MixBowl bowl)
    {
        if(Stage!=BreadingStage.Wash||inventory==null||!bowl||
            bowl.Batch.Result!=MixResult.BeatenEgg||!CanReceiveAt(bowl.transform.position)||FreeCapacity<=.001f)
            return 0f;
        var batch=bowl.Batch;
        float requested=Mathf.Min(FreeCapacity,batch.Mass);
        if(requested<=.001f)return 0f;
        float fraction=requested/batch.Mass;
        var preview=EggCookingModel.NewBeaten(batch[MixIngredient.White]*fraction,
            batch[MixIngredient.Yolk]*fraction,0f,batch.Temperature);
        if(!inventory.CanAcceptWash(preview))return 0f;
        var taken=batch.Take(requested);
        if(taken==null)return 0f;
        // The discarded shell is not part of an edible wash; keep its
        // bookkeeping on the original bowl even after pouring its contents.
        batch.AccountShell(taken.ShellWaste);
        var edible=EggCookingModel.NewBeaten(taken[MixIngredient.White],taken[MixIngredient.Yolk],0f,taken.Temperature);
        if(!inventory.AddWash(edible))return 0f;
        RefreshFill();KitchenSfx.PlayAt(KitchenSound.WetDip,transform.position,.24f);return edible.EdibleGrams;
    }

    // Actual supported food transfers one face only on fresh contact.
    float DipContact(FoodState food)
    {
        if(inventory==null||!food||Grams<=.001f||
           !BreadingCoating.CanCoat(food)||Nearest(food.transform.position)!=this||
           !BreadingCoating.TouchesSupport(food,GetComponent<Collider>()))return 0f;
        int side=food.DownSide();
        if(!food.TryGetComponent(out BreadingCoating state))
        {
            if(Stage==BreadingStage.Crumbs)return 0f;
            state=food.gameObject.AddComponent<BreadingCoating>();
        }
        float capacity=state.Model.AvailableCapacity(Stage,food.transform.lossyScale,side);
        if(capacity<=.000001f)return 0f;
        BreadingPortion offered=inventory.Preview(capacity);
        BreadingPortion accepted=state.Add(Stage,offered,side);
        if(accepted.Grams<=.000001f)return 0f;
        if(!inventory.Commit(accepted))
        {
            Debug.LogError("Breading tray transfer exceeded the finite preview",this);
            return 0f;
        }
        RefreshFill();
        if(Time.unscaledTime-lastDipSound>.18f)
        {
            KitchenSfx.PlayAt(Stage==BreadingStage.Wash?KitchenSound.WetDip:KitchenSound.Crumbs,
                food.transform.position,Stage==BreadingStage.Wash?.26f:.24f);
            lastDipSound=Time.unscaledTime;
        }
        return accepted.Grams;
    }

    void Update()
    {
        targeted=null;currentContacts.Clear();
        var support=GetComponent<Collider>();
        foreach(var food in FoodState.All)
        {
            if(!food||Nearest(food.transform.position)!=this)continue;
            if(grab&&grab.Holding&&grab.HoldsSingle(food.GetComponent<Grabbable>()))targeted=food;
            if(!BreadingCoating.TouchesSupport(food,support))continue;
            currentContacts.Add(food);
            if(!contacts.Contains(food))DipContact(food);
            if(!targeted)targeted=food;
        }
        // A held or lifted piece leaves the contact set. Idle food cannot
        // consume more powder/wash every frame, even when a tray is refilled.
        contacts.Clear();foreach(var f in currentContacts)contacts.Add(f);
    }

    string Instruction()
    {
        if(!targeted)return "";
        if(!BreadingCoating.CanCoat(targeted))return "Coat raw ordinary ingredients";
        if(Grams<=.001f)return Stage==BreadingStage.Wash?"Empty: pour beaten eggs from the bowl":"Tray is empty";
        var state=targeted.GetComponent<BreadingCoating>();
        int side=targeted.DownSide();
        if(Stage==BreadingStage.Crumbs&&(!state||state.Model.AvailableCapacity(Stage,targeted.transform.lossyScale,side)<=.001f))
            return "Crumbs need a wet facing side first";
        if(contacts.Contains(targeted))return "Contact coated this face • pick up, F flip, drop again";
        if(state&&state.Model.AvailableCapacity(Stage,targeted.transform.lossyScale,side)<=.001f)
            return "This face is complete • flip or use next tray";
        return "Left click to drop this face into tray • F flip";
    }

    void OnGUI()
    {
        if(inventory==null||!Camera.main)return;
        Vector3 point=Camera.main.WorldToScreenPoint(transform.position+new Vector3(0,.04f,-.1f));
        if(point.z>0f&&point.x>=65f&&point.x<=Screen.width-65f&&point.y>=0&&point.y<=Screen.height)
        {
            string label=Stage==BreadingStage.Flour?"FLOUR":Stage==BreadingStage.Wash?"EGG WASH":"CRUMBS";
            GUI.Box(new Rect(point.x-66f,Screen.height-point.y,132f,24f),$"{label}  {Grams:0}g");
        }
        if(!targeted)return;
        var state=targeted.GetComponent<BreadingCoating>();
        float f=state?state.Coverage(BreadingStage.Flour):0f;
        float w=state?state.Coverage(BreadingStage.Wash):0f;
        float c=state?state.Coverage(BreadingStage.Crumbs):0f;
        float grams=state?state.Contents.Grams:0f;
        int side=targeted.DownSide();
        float f2=state?state.Model.LayerCoverage(BreadingStage.Flour,targeted.transform.lossyScale,side,2):0f;
        float w2=state?state.Model.LayerCoverage(BreadingStage.Wash,targeted.transform.lossyScale,side,2):0f;
        float x=Mathf.Max(10f,Screen.width-440f);
        GUI.Box(new Rect(x,Screen.height-116f,430f,62f),"");
        GUI.Label(new Rect(x+8f,Screen.height-115f,414f,20f),
            $"{targeted.name} | F {f:P0} W {w:P0} C {c:P0} | face F2 {f2:P0} W2 {w2:P0} ({grams:0.0}g)");
        GUI.Label(new Rect(x+8f,Screen.height-94f,414f,20f),Instruction());
    }

    void OnDestroy()
    {
        if(grain)Destroy(grain);
        if(coating)Destroy(coating);
        if(metal)Destroy(metal);
    }
}
