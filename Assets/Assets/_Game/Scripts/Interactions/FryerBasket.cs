using System.Collections.Generic;
using UnityEngine;

// A removable wire basket. The wire art and thin physical floor occupy
// real space; no food is merged/converted into a mass proxy when lifted.
[DisallowMultipleComponent]
public sealed class FryerBasket:MonoBehaviour
{
    public static readonly List<FryerBasket> All=new();
    public Pan Fryer {get;private set;}
    public float Radius {get;private set;}
    public float RimHeight {get;private set;}
    public Collider Floor {get;private set;}
    public Vector3 DockPosition=>new Vector3(Fryer.transform.position.x,Fryer.BottomY+.002f,Fryer.transform.position.z);
    public bool Docked=>Fryer&&Vector3.Distance(transform.position,DockPosition)<.008f;
    readonly List<Collider> bodies=new();
    Mesh floorMesh,wireMesh;
    Material steel,gripMaterial;
    const int Sides=24;

    void OnEnable()=>All.Add(this);
    void OnDisable()=>All.Remove(this);
    public static FryerBasket Install(Pan fryer)
    {
        if(!fryer||fryer.key!=UnityEngine.InputSystem.Key.K)return null;
        foreach(var old in All)if(old&&old.Fryer==fryer)return old;
        var root=new GameObject("Fryer basket");
        var basket=root.AddComponent<FryerBasket>();
        basket.Fryer=fryer;
        basket.Radius=Mathf.Min(fryer.transform.lossyScale.x,fryer.transform.lossyScale.z)*.425f;
        basket.RimHeight=fryer.maxLiquidLevel+.008f;
        root.transform.SetPositionAndRotation(basket.DockPosition,Quaternion.identity);
        root.AddComponent<Grabbable>();
        basket.Build();
        return basket;
    }

    void Build()
    {
        // Thin convex disk is the support plane and grab proxy. The visible
        // bottom is wire lattice; gaps are smaller than normal food pieces.
        var verts=new List<Vector3>();var triangles=new List<int>();
        verts.Add(Vector3.zero);verts.Add(Vector3.up*.003f);
        for(int i=0;i<Sides;i++)
        {
            float a=i*Mathf.PI*2f/Sides;
            Vector3 p=new Vector3(Mathf.Cos(a)*Radius,0,Mathf.Sin(a)*Radius);
            verts.Add(p);verts.Add(p+Vector3.up*.003f);
        }
        for(int i=0;i<Sides;i++)
        {
            int a=2+i*2,b=2+(i+1)%Sides*2;
            triangles.AddRange(new[]{0,a,b,1,b+1,a+1,a,a+1,b,b,a+1,b+1});
        }
        floorMesh=new Mesh{name="Basket thin floor"};
        floorMesh.SetVertices(verts);floorMesh.SetTriangles(triangles,0);floorMesh.RecalculateNormals();floorMesh.RecalculateBounds();
        gameObject.AddComponent<MeshFilter>().sharedMesh=floorMesh;
        gameObject.AddComponent<MeshRenderer>().enabled=false;
        var floor=gameObject.AddComponent<MeshCollider>();floor.sharedMesh=floorMesh;floor.convex=true;
        Floor=floor;bodies.Add(floor);
        floor.contactOffset=.001f;

        // A single batched tube mesh for all metal rods; not hundreds of
        // separately rendered primitives or invisible food-blocking rods.
        verts.Clear();triangles.Clear();
        void Rod(Vector3 from,Vector3 to,float radius)
        {
            Vector3 axis=(to-from).normalized;
            Vector3 tangent=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
            Vector3 bitangent=Vector3.Cross(axis,tangent);
            int start=verts.Count;
            const int n=6;
            for(int j=0;j<n;j++)
            {
                float a=j*Mathf.PI*2f/n;
                Vector3 off=(tangent*Mathf.Cos(a)+bitangent*Mathf.Sin(a))*radius;
                verts.Add(from+off);verts.Add(to+off);
            }
            for(int j=0;j<n;j++)
            {
                int a=start+2*j,b=start+2*((j+1)%n);
                triangles.AddRange(new[]{a,b,a+1,b,b+1,a+1});
            }
        }
        Vector3 Edge(int i,float y)
        {
            float a=i*Mathf.PI*2f/Sides;
            return new Vector3(Mathf.Cos(a)*Radius,y,Mathf.Sin(a)*Radius);
        }
        for(int i=0;i<Sides;i++)
        {
            for(int j=0;j<7;j++)
            {
                float y=RimHeight*j/6f;
                Rod(Edge(i,y),Edge(i+1,y),j==0||j==6?.0025f:.00085f);
            }
            Rod(Edge(i,0),Edge(i,RimHeight),.0011f);
            // Real rim boundaries, thin enough not to block the open mouth.
            if(i%2==0)
            {
                var wall=new GameObject("Basket rim support");wall.transform.SetParent(transform,false);
                Vector3 a=Edge(i,0),b=Edge(i+2,0),mid=(a+b)*.5f;
                wall.transform.localPosition=mid+Vector3.up*RimHeight*.5f;
                wall.transform.localRotation=Quaternion.LookRotation((b-a).normalized,Vector3.up);
                var col=wall.AddComponent<BoxCollider>();col.size=new Vector3(.003f,RimHeight,Vector3.Distance(a,b)+.002f);
                col.contactOffset=.001f;bodies.Add(col);
            }
        }
        // Ground lattice and curved-looking double rail to a cool grip.
        for(int i=-10;i<=10;i++)
        {
            float o=Radius*i/11f;
            float length=Mathf.Sqrt(Mathf.Max(0,Radius*Radius-o*o));
            Rod(new Vector3(-length,.004f,o),new Vector3(length,.004f,o),.0011f);
            Rod(new Vector3(o,.005f,-length),new Vector3(o,.005f,length),.0011f);
        }
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 a=new Vector3(side*.035f,RimHeight,-Radius+.004f);
            Vector3 b=new Vector3(side*.026f,RimHeight+.032f,-Radius-.044f);
            Vector3 c=new Vector3(side*.026f,RimHeight+.032f,-Radius-.15f);
            Rod(a,b,.0045f);Rod(b,c,.0045f);
        }
        Rod(new Vector3(-.026f,RimHeight+.032f,-Radius-.15f),new Vector3(.026f,RimHeight+.032f,-Radius-.15f),.0045f);
        wireMesh=new Mesh{name="Fryer basket wire"};
        wireMesh.SetVertices(verts);wireMesh.SetTriangles(triangles,0);wireMesh.RecalculateNormals();wireMesh.RecalculateBounds();
        var art=new GameObject("Wire mesh");art.transform.SetParent(transform,false);
        art.AddComponent<MeshFilter>().sharedMesh=wireMesh;
        steel=EggVisual.CreateMaterial("Basket brushed stainless",new Color(.5f,.54f,.56f),.35f,.83f);
        art.AddComponent<MeshRenderer>().sharedMaterial=steel;
        var grip=GameObject.CreatePrimitive(PrimitiveType.Cube);
        grip.name="Basket handle";grip.transform.SetParent(transform,false);
        grip.transform.localPosition=new Vector3(0,RimHeight+.032f,-Radius-.10f);
        grip.transform.localScale=new Vector3(.06f,.022f,.105f);
        gripMaterial=EggVisual.CreateMaterial("Basket insulated dark handle",new Color(.14f,.15f,.15f),.22f);
        grip.GetComponent<Renderer>().sharedMaterial=gripMaterial;
        bodies.Add(grip.GetComponent<Collider>());
    }

    public void SetHeld(bool held)
    {
        foreach(var body in bodies)if(body)body.enabled=!held;
    }

    public bool Contains(FoodState food)
    {
        if(!food||!Floor||!Floor.enabled)return false;
        var collider=food.GetComponent<Collider>();
        if(!collider||!collider.enabled)return false;
        var bounds=food.GetComponent<Renderer>().bounds;
        Vector3 d=transform.InverseTransformPoint(bounds.center);
        return new Vector2(d.x,d.z).magnitude<Radius-.005f&&
            bounds.min.y>=transform.position.y-.012f&&
            bounds.min.y<transform.position.y+RimHeight+.015f;
    }

    // A dock-only basket cannot be parked while the player removes loose
    // food. Reject a lift that would strand such an obstruction, including
    // a piece resting near the rim above the oil.
    public bool LooseFoodBlocksLift(FoodState food)
    {
        if(!Docked||!food||Contains(food))return false;
        var body=food.GetComponent<Collider>();
        var render=food.GetComponent<Renderer>();
        if(!body||!body.enabled||!render)return false;
        if(Fryer.Contains(food))return true;
        Bounds bounds=render.bounds;
        Vector3 offset=bounds.center-DockPosition;offset.y=0;
        return offset.magnitude<Fryer.transform.lossyScale.x*.5f&&
            bounds.min.y>=Fryer.BottomY-.015f&&
            bounds.min.y<=DockPosition.y+RimHeight+.018f;
    }

    public bool Receives(Vector3 approved)
    {
        if(!Floor||!Floor.enabled)return false;
        Vector3 local=transform.InverseTransformPoint(approved);
        return new Vector2(local.x,local.z).magnitude<Radius-.008f&&local.y>=0&&local.y<RimHeight+.04f;
    }

    public bool WithinDock(Vector3 target)
    {
        if(!Fryer||!Fryer.isActiveAndEnabled)return false;
        Vector3 delta=target-DockPosition;delta.y=0;
        return FoodDropPolicy.BasketDockAllowed(Radius,delta.magnitude,false);
    }

    public bool TryDock(Vector3 target,out Vector3 position)
    {
        position=transform.position;
        if(!WithinDock(target))return false;
        position=DockPosition;
        // Don't automatically drive the basket through existing loose food
        // cooked directly in an empty fryer. The player can remove it first.
        bool occupied=false;
        foreach(var food in FoodState.All)
            if(food&&Fryer.Contains(food)){occupied=true;break;}
        Vector3 delta=target-position;delta.y=0;
        return FoodDropPolicy.BasketDockAllowed(Radius,delta.magnitude,occupied);
    }

    void OnDestroy()
    {
        if(floorMesh)Destroy(floorMesh);if(wireMesh)Destroy(wireMesh);if(steel)Destroy(steel);if(gripMaterial)Destroy(gripMaterial);
    }
}
