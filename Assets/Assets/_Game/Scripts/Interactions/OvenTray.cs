using System.Collections.Generic;
using UnityEngine;

// One real shallow metal tray on the oven rails. Food stays on its own
// FoodState; pourable contents/drippings own a separate finite MixBatch.
public sealed class OvenTray:MonoBehaviour
{
    public static readonly List<OvenTray> All=new();
    public const float Capacity=500f;
    public const float Width=.527f,Depth=.429f,FloorThickness=.014f,RimHeight=.022f;
    public const float InnerHalfX=.245f,InnerHalfZ=.195f;
    public KitchenOven Oven{get;private set;}
    public Collider Floor{get;private set;}
    public MixBatch Batch{get;}=new MixBatch(Capacity);
    public float FloorY=>transform.position.y+FloorThickness*.5f;
    public bool Accessible=>Oven&&Oven.Open&& !Oven.Traveling&&Floor&&Floor.enabled;
    public bool HasContents=>Batch.Mass>.001f;
    public float Temperature=>Oven?Oven.TrayTemperature:OvenThermalState.Ambient;
    readonly List<Collider> bodies=new();
    readonly HashSet<FoodState> supportVisited=new();
    Mesh fillMesh;
    Material fillMaterial;
    Transform fill;
    Vector3 fillSize;
    float lastMass=-1,lastBrown=-1,lastProgress=-1,lastExpansion=-1,lastBakeBrown=-1,lastBurn=-1;
    public int CargoCount
    {
        get{int count=0;foreach(var food in FoodState.All)if(food&&SupportsFood(food))count++;return count;}
    }

    void OnEnable()=>All.Add(this);
    void OnDisable()=>All.Remove(this);

    public static OvenTray Create(KitchenOven oven,Transform parent,Vector3 position,Material metal)
    {
        var root=new GameObject("Oven tray");
        root.transform.SetParent(parent,false);root.transform.position=position;
        var tray=root.AddComponent<OvenTray>();tray.Oven=oven;
        var floor=root.AddComponent<BoxCollider>();floor.size=new Vector3(Width,FloorThickness,Depth);
        floor.contactOffset=.001f;tray.Floor=floor;tray.bodies.Add(floor);
        tray.Part("Brushed tray floor",Vector3.zero,new Vector3(Width,FloorThickness,Depth),metal,false);
        float rimY=FloorThickness*.5f+RimHeight*.5f;
        tray.Part("Tray side left",new Vector3(-Width*.5f+.009f,rimY,0),new Vector3(.018f,RimHeight,Depth),metal,true);
        tray.Part("Tray side right",new Vector3(Width*.5f-.009f,rimY,0),new Vector3(.018f,RimHeight,Depth),metal,true);
        tray.Part("Tray rear lip",new Vector3(0,rimY,Depth*.5f-.009f),new Vector3(Width-.03f,RimHeight,.018f),metal,true);
        tray.Part("Tray front lip",new Vector3(0,rimY,-Depth*.5f+.009f),new Vector3(Width-.03f,RimHeight,.018f),metal,true);
        tray.fillMaterial=EggVisual.CreateMaterial("Oven tray contents",new Color(.83f,.72f,.42f),.65f);
        tray.fillMesh=BuildFillMesh();
        tray.fill=new GameObject("Actual tray contents").transform;tray.fill.SetParent(root.transform,false);
        tray.fill.gameObject.AddComponent<MeshFilter>().sharedMesh=tray.fillMesh;
        tray.fill.gameObject.AddComponent<MeshRenderer>().sharedMaterial=tray.fillMaterial;
        tray.fill.gameObject.SetActive(false);
        return tray;
    }

    GameObject Part(string name,Vector3 local,Vector3 size,Material material,bool physical)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;
        obj.transform.SetParent(transform,false);obj.transform.localPosition=local;obj.transform.localScale=size;
        obj.GetComponent<Renderer>().sharedMaterial=material;
        var col=obj.GetComponent<Collider>();
        if(physical){col.contactOffset=.001f;bodies.Add(col);}
        else{col.enabled=false;Destroy(col);}
        return obj;
    }

    static Mesh BuildFillMesh()
    {
        // Shallow, rounded rectangular sheet with a gently raised edge;
        // one visual mesh, no collider and no second owner of ingredient mass.
        const int n=48;
        var vertices=new List<Vector3>{new Vector3(0,.5f,0),new Vector3(0,-.5f,0)};
        var triangles=new List<int>();
        for(int i=0;i<n;i++)
        {
            float a=i*Mathf.PI*2f/n,c=Mathf.Cos(a),s=Mathf.Sin(a);
            float x=Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),.52f)*.5f;
            float z=Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),.52f)*.5f;
            vertices.Add(new Vector3(x,.23f,z));vertices.Add(new Vector3(x,-.5f,z));
        }
        for(int i=0;i<n;i++)
        {
            int a=2+i*2,b=2+(i+1)%n*2;
            triangles.AddRange(new[]{0,b,a,1,a+1,b+1,a,b,b+1,a,b+1,a+1});
        }
        var mesh=new Mesh{name="Rounded tray mixture sheet"};
        mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        return mesh;
    }

    public void SetPhysical(bool active)
    {
        foreach(var col in bodies)if(col)col.enabled=active;
    }

    public bool WithinFootprint(Bounds bounds)
    {
        Vector3 d=bounds.center-transform.position;
        return Mathf.Abs(d.x)+bounds.extents.x<=InnerHalfX+OvenMotionPolicy.FootprintTolerance&&
               Mathf.Abs(d.z)+bounds.extents.z<=InnerHalfZ+OvenMotionPolicy.FootprintTolerance;
    }

    public bool TouchesFloor(FoodState food)
    {
        if(!food||!Floor||!Floor.enabled)return false;
        var body=food.GetComponent<Collider>();var render=food.GetComponent<Renderer>();
        if(!body||!body.enabled||!render)return false;
        Bounds bounds=render.bounds;
        if(!WithinFootprint(bounds)||Mathf.Abs(bounds.min.y-FloorY)>.018f)return false;
        Vector3 from=new Vector3(bounds.center.x,bounds.min.y+.006f,bounds.center.z);
        Collider nearest=null;float distance=float.PositiveInfinity;
        foreach(var hit in Physics.RaycastAll(from,Vector3.down,.04f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            if(hit.collider==body||hit.collider.transform==food.transform)continue;
            if(hit.distance<distance){nearest=hit.collider;distance=hit.distance;}
        }
        return nearest==Floor;
    }

    public bool SupportsFood(FoodState food)
    {
        if(!food||!Floor||!Floor.enabled)return false;
        var render=food.GetComponent<Renderer>();
        if(!render||!WithinFootprint(render.bounds))return false;
        supportVisited.Clear();return SupportsFood(food,supportVisited);
    }
    bool SupportsFood(FoodState food,HashSet<FoodState> visited)
    {
        if(!food||!visited.Add(food)||!Floor||!Floor.enabled)return false;
        var body=food.GetComponent<Collider>();var render=food.GetComponent<Renderer>();
        if(!body||!body.enabled||!render)return false;
        Bounds upper=render.bounds;
        if(!WithinFootprint(upper))return false;
        if(TouchesFloor(food))return true;
        if(upper.min.y<FloorY-.018f)return false;
        foreach(var lower in FoodState.All)
        {
            if(!lower||lower==food||visited.Contains(lower))continue;
            var col=lower.GetComponent<Collider>();var r=lower.GetComponent<Renderer>();
            if(!col||!col.enabled||!r)continue;
            Bounds ob=r.bounds;
            if(ob.center.y>=upper.center.y||
                Mathf.Abs(upper.min.y-ob.max.y)>.025f||
                upper.max.x<=ob.min.x||upper.min.x>=ob.max.x||
                upper.max.z<=ob.min.z||upper.min.z>=ob.max.z)continue;
            if(SupportsFood(lower,visited))return true;
        }
        return false;
    }

    public bool CanReceiveAt(Vector3 point)
    {
        if(!Accessible)return false;
        Vector3 p=point-transform.position;
        return Mathf.Abs(p.x)<InnerHalfX&&Mathf.Abs(p.z)<InnerHalfZ&&
               point.y>=FloorY+.008f&&point.y<=FloorY+1.10f;
    }

    public bool HasContentsAt(Vector3 point)
    {
        if(!HasContents)return false;
        Vector3 d=point-transform.position;
        return Mathf.Abs(d.x)<=fillSize.x*.5f&&Mathf.Abs(d.z)<=fillSize.z*.5f;
    }

    public float ContentsSurfaceY(Vector3 point)=>HasContentsAt(point)?FloorY+fillSize.y:FloorY;
    // Internal oven drippings use the same finite acceptance but do not
    // require the door to be open. Owner transfers debit only this result.
    public float Accept(MixBatch offered,float requested)
    {
        float accepted=Batch.Receive(offered,requested);
        if(accepted>0)RefreshContents(true);
        return accepted;
    }
    public float ReceiveBatch(MixBatch batch,float request,Vector3 impact)
        =>Accessible?Accept(batch,request):0f;
    public MixBatch Preview(float requested,Vector3 point)
        =>Accessible&&HasContentsAt(point)?Batch.Preview(requested):null;
    public MixBatch Extract(float requested,Vector3 point)
    {
        if(!Accessible||!HasContentsAt(point))return null;
        var part=Batch.Take(requested);if(part!=null)RefreshContents(true);return part;
    }

    public void RefreshContents(bool force=false)
    {
        if(!fill)return;
        float mass=Batch.Mass,brown=Batch.CookBrowning,progress=Batch.CookProgress,expansion=Batch.BakedExpansion;
        float bakedBrown=Batch.BakeBrown,burn=Batch.BakeBurn;
        if(!force&&Mathf.Abs(mass-lastMass)<.02f&&Mathf.Abs(brown-lastBrown)<.005f&&
            Mathf.Abs(progress-lastProgress)<.005f&&Mathf.Abs(expansion-lastExpansion)<.005f&&
            Mathf.Abs(bakedBrown-lastBakeBrown)<.005f&&Mathf.Abs(burn-lastBurn)<.005f)return;
        lastMass=mass;lastBrown=brown;lastProgress=progress;lastExpansion=expansion;lastBakeBrown=bakedBrown;lastBurn=burn;
        if(mass<=.001f){fill.gameObject.SetActive(false);fillSize=Vector3.zero;return;}
        float ratio=Mathf.Sqrt(Mathf.Clamp(mass/350f,.012f,1f));
        float width=.44f*ratio,depth=.34f*ratio;
        float volume=mass*.000001f*Mathf.Max(1f,expansion);
        float height=Mathf.Clamp(volume/Mathf.Max(.00001f,width*depth*.76f),.0014f,.12f);
        fillSize=new Vector3(width,height,depth);
        fill.localPosition=new Vector3(0,FloorThickness*.5f+height*.5f,0);
        fill.localScale=fillSize;
        BowlLiquidSurface.Appearance(Batch,out Color color,out float alpha,out float smooth,out _);
        if(Batch.HasBakingHistory)
        {
            color=Color.Lerp(color,new Color(.72f,.43f,.16f),Mathf.Clamp01(Batch.BakeBrown*.7f));
            color=Color.Lerp(color,new Color(.16f,.09f,.045f),Mathf.Clamp01(Batch.BakeBurn));
            if(OvenFoodRules.CanLiftBakedBatch(Batch)){alpha=1f;smooth=.30f;}
        }
        EggVisual.Paint(fillMaterial,color,smooth,alpha);
        fill.gameObject.SetActive(true);
    }

    public FoodState TryLiftSetPortion(Vector3 point)
    {
        if(!Accessible||!HasContentsAt(point)||!OvenFoodRules.CanLiftBakedBatch(Batch))return null;
        float mass=Mathf.Min(Batch.Mass,70f);
        if(Batch.Mass<80f)mass=Batch.Mass;
        var preview=Batch.Preview(mass);if(preview==null)return null;
        MixResult result=preview.Result;
        Vector3 size=MixingSupply.PortionSize(result,mass);
        // Keep real mixed mass if the selected spot is blocked. The shared
        // physical portion factory retains composition and baking history.
        if(!MixingSupply.TrySupportedCenter(point,size,false,out Vector3 center,Floor))return null;
        var part=Batch.Take(mass);if(part==null)return null;
        var food=MixingSupply.SpawnPortion(center,size,result,part);
        RefreshContents(true);return food;
    }

    void OnDestroy()
    {
        if(fillMesh)Destroy(fillMesh);if(fillMaterial)Destroy(fillMaterial);
    }
}
