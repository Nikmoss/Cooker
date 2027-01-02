using UnityEngine;
using System.Collections.Generic;

// A real edible compositional serving still owns its MixBatch/FoodState.
// This component changes only the physical footprint and the rendered shape;
// it never creates sauce, alters score, or simulates a second ingredient.
[DisallowMultipleComponent]
public sealed class SaucePlating : MonoBehaviour
{
    public enum Style { Puddle, Dollop, Swipe }
    public Style Shape {get;private set;}
    static readonly Mesh[] meshes=new Mesh[3];

    public static bool CanPlate(MixBatch batch)
    {
        if(batch==null||batch.Mass<=.001f)return false;
        if(batch.Result==MixResult.Mayonnaise||batch.Result==MixResult.Hollandaise||batch.Result==MixResult.Custard||batch.Result==MixResult.Batter)return true;
        if(batch.Result==MixResult.Dough||batch.Result==MixResult.Meringue||batch.CookProgress>.75f)return false;
        float wet=batch[MixIngredient.Water]+batch[MixIngredient.Acid]+batch[MixIngredient.Milk]+batch[MixIngredient.Oil]+
            batch[MixIngredient.Butter]+batch[MixIngredient.RenderedFat]+batch[MixIngredient.White]+batch[MixIngredient.Yolk];
        return wet>=batch.Mass*.28f;
    }
    public static Style DefaultStyle(MixBatch batch)
    {
        if(batch.Result==MixResult.Mayonnaise||batch.Result==MixResult.Hollandaise||batch.Result==MixResult.Custard||
            batch.Result==MixResult.Batter||batch.Thickening>.25f||batch.CookProgress>.18f||
            batch[MixIngredient.Sugar]+batch[MixIngredient.Flour]>batch.Mass*.22f)return Style.Dollop;
        return Style.Puddle;
    }
    public static Vector3 Size(MixBatch batch,Style style)
    {
        float factor=Mathf.Pow(Mathf.Max(.015f,batch.Mass/40f),1f/3f);
        if(style==Style.Swipe)return new Vector3(.157f,.014f,.048f)*factor;
        if(style==Style.Puddle)return new Vector3(.117f,.009f,.102f)*factor;
        return new Vector3(.082f,.033f,.067f)*factor;
    }
    static Color ColorOf(MixBatch batch)
    {
        Color c=VesselTransfer.ColorOf(batch);
        if(batch.Result==MixResult.Mayonnaise)c=Color.Lerp(c,new Color(.98f,.95f,.77f),.42f);
        return c;
    }
    public static void Apply(FoodState food,MixBatch batch,Style style)
    {
        var art=food.GetComponent<SaucePlating>();
        if(!art)art=food.gameObject.AddComponent<SaucePlating>();
        art.SetShape(style);
        // Existing MixPortionAppearance owns all temperature/edibility and
        // material property updates; retain its color source on the same food.
        food.data.raw=ColorOf(batch);food.data.mid=food.data.raw;
        EggVisual.Paint(food.GetComponent<Renderer>().sharedMaterial,food.data.raw,style==Style.Puddle?.83f:.57f);
    }
    void SetShape(Style shape)
    {
        Shape=shape;
        int index=(int)shape;
        if(!meshes[index])meshes[index]=Build(shape);
        GetComponent<MeshFilter>().sharedMesh=meshes[index];
    }
    static Mesh Build(Style style)
    {
        const int Segments=64,Rings=16;
        bool swipe=style==Style.Swipe;
        var verts=new List<Vector3>(2+Segments*(Rings+1));
        var uv=new List<Vector2>(verts.Capacity);
        var tris=new List<int>();
        void Add(Vector3 p){verts.Add(p);uv.Add(new Vector2(p.x+.5f,p.z+.5f));}
        Add(new Vector3(swipe?-.22f:0f,.5f,0));
        for(int ring=1;ring<=Rings;ring++)
        {
            float r=ring/(float)Rings;
            for(int i=0;i<Segments;i++)
            {
                float a=i*2f*Mathf.PI/Segments;
                float ripple=1f+.022f*Mathf.Sin(3*a+.8f)+.015f*Mathf.Sin(7*a-1.6f);
                float x=(swipe?-.22f*(1-r):0)+Mathf.Cos(a)*.475f*r*ripple;
                float z=Mathf.Sin(a)*.475f*r*ripple*(swipe?Mathf.Lerp(.99f,.42f,Mathf.InverseLerp(-.48f,.48f,x)):1f);
                float h=style==Style.Puddle?Mathf.Pow(1-r*r,.27f):Mathf.Pow(1-r*r,.84f);
                if(style==Style.Dollop)
                    h*=1f+.048f*Mathf.Sin(2*a+4*r)*Mathf.Sin(Mathf.PI*r);
                if(swipe)
                    h*=Mathf.Lerp(1f,.32f,Mathf.InverseLerp(-.20f,.47f,x));
                // A tiny rounded lip makes the puddle reflect soft highlights
                // without the silhouette of a sphere or hard plastic disc.
                Add(new Vector3(x,-.5f+.045f+.955f*Mathf.Clamp01(h),z));
            }
        }
        for(int i=0;i<Segments;i++)
        {
            int a=1+i,b=1+(i+1)%Segments;
            tris.Add(0);tris.Add(b);tris.Add(a);
        }
        for(int r=0;r<Rings-1;r++)for(int i=0;i<Segments;i++)
        {
            int a=1+r*Segments+i,b=1+r*Segments+(i+1)%Segments,c=a+Segments,d=b+Segments;
            tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(b);tris.Add(d);tris.Add(c);
        }
        int edge=1+(Rings-1)*Segments,baseRing=verts.Count;
        for(int i=0;i<Segments;i++) {var p=verts[edge+i];Add(new Vector3(p.x,-.5f,p.z));}
        int bottom=verts.Count;Add(new Vector3(0,-.5f,0));
        for(int i=0;i<Segments;i++)
        {
            int next=(i+1)%Segments,a=edge+i,b=edge+next,c=baseRing+i,d=baseRing+next;
            tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(b);tris.Add(d);tris.Add(c);
            tris.Add(bottom);tris.Add(c);tris.Add(d);
        }
        var mesh=new Mesh{name="Plated sauce "+style};mesh.SetVertices(verts);mesh.SetUVs(0,uv);
        mesh.SetTriangles(tris,0,false);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }

    static bool FindTarget(Vector3 point,out FoodState food,out SaucePlating art,out MixBatch batch,out Plate plate)
    {
        food=null;art=null;batch=null;plate=null;
        Physics.SyncTransforms();
        if(!Physics.Raycast(point,Vector3.down,out RaycastHit hit,1.10f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
            !hit.collider.TryGetComponent(out food)||!food.TryGetComponent(out art)||FoodDropPhysics.Moving(food)||
            !food.TryGetComponent(out MixPortionAppearance mixture)||mixture.Batch==null||mixture.Batch.Mass<=.001f)return false;
        batch=mixture.Batch;
        foreach(var candidate in Object.FindObjectsByType<Plate>(FindObjectsSortMode.None))
        {
            var body=candidate.GetComponent<Collider>();
            // Styling is a plate-contact action, not magic through an
            // intervening food/utensil or over a sauce being held in mid-air.
            if(body&&body.enabled&&candidate.SupportsFood(food)&&
                Mathf.Abs(food.GetComponent<Renderer>().bounds.min.y-body.bounds.max.y)<.008f)
            {plate=candidate;return true;}
        }
        return false;
    }

    public static bool TryStyle(Vector3 point,Vector3 direction,out string notice,bool drag=false)
    {
        if(!FindTarget(point,out var food,out var art,out var batch,out var plate))
        {notice="Aim the spoon over a plated sauce";return false;}
        // Water, plain oil and thin sauces flow back instead of retaining a
        // raised spoon ridge. The spoon can still redistribute them as real
        // measured shallow puddles via G and SPACE.
        if(DefaultStyle(batch)==Style.Puddle)
        {notice="Thin sauce flows back • G collect, SPACE make a small puddle";return false;}
        Style next=art.Shape==Style.Swipe&&!drag?DefaultStyle(batch):Style.Swipe;
        Vector3 size=Size(batch,next);
        direction.y=0f;
        if(direction.sqrMagnitude<.001f)direction=Vector3.right;
        Quaternion rotation=Quaternion.Euler(0,-Mathf.Atan2(direction.z,direction.x)*Mathf.Rad2Deg,0);
        Vector3 x=rotation*new Vector3(size.x,0f,0f),z=rotation*new Vector3(0f,0f,size.z);
        Vector3 envelope=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(z.x),size.y,Mathf.Abs(x.z)+Mathf.Abs(z.z));
        Collider support=plate.GetComponent<Collider>(),body=food.GetComponent<Collider>();
        // Check the whole conservative rotated proxy before altering the
        // shape, and ignore only this sauce's own current collider.
        body.enabled=false;
        bool clear=MixingSupply.TrySupportedCenter(food.transform.position,envelope,true,out Vector3 center,support);
        body.enabled=true;
        if(!clear){notice="No room to style in this direction • rotate spoon";return false;}
        food.transform.SetPositionAndRotation(center,rotation);food.transform.localScale=size;
        Apply(food,batch,next);Physics.SyncTransforms();
        notice=next==Style.Swipe?"Sauce styled into a spoon swipe":"Sauce shaped into a dollop";
        return true;
    }

    public static float Scoop(Vector3 point,MixBatch target,float requested)
    {
        if(target==null||target.Room<=.001f||!FindTarget(point,out var food,out var art,out var batch,out var plate))return 0;
        // Extras on a portion have their own physical ledgers. Do not silently
        // discard or duplicate them through this clean-sauce withdrawal path.
        if(food.TasteSeasoning.TotalMass>.0001f||food.GetComponent<BreadingCoating>()||food.GetComponent<SurfaceMixtureCoating>())return 0;
        float accepted=batch.TransferTo(target,Mathf.Min(requested,target.Room));
        if(accepted<=0)return 0;
        if(batch.Mass<=.001f){food.gameObject.SetActive(false);Destroy(food.gameObject);return accepted;}
        food.amount=batch.Mass;
        Vector3 size=Size(batch,art.Shape),position=food.transform.position;
        position.y=plate.GetComponent<Collider>().bounds.max.y+size.y*.5f;
        food.transform.position=position;food.transform.localScale=size;
        Physics.SyncTransforms();return accepted;
    }
}
