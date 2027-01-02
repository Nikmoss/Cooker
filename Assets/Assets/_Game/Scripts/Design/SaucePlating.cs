using UnityEngine;
using System.Collections.Generic;

// A real edible compositional serving still owns its MixBatch/FoodState.
// This component changes only the physical footprint and the rendered shape;
// it never creates sauce, alters score, or simulates a second ingredient.
[DisallowMultipleComponent]
public sealed class SaucePlating : MonoBehaviour
{
    public enum Style { Puddle, Dollop, Swipe, ThinSpread }
    public Style Shape {get;private set;}
    static readonly Mesh[] meshes=new Mesh[4];
    public float StrokeStrength {get;private set;}=1f;

    public static bool CanPlate(MixBatch batch)
    {
        if(batch==null||batch.Mass<=.001f)return false;
        if(batch.Result==MixResult.Mayonnaise||batch.Result==MixResult.Hollandaise||batch.Result==MixResult.Custard||batch.Result==MixResult.Batter)return true;
        if(batch.Result==MixResult.Dough||batch.Result==MixResult.Meringue||batch.CookProgress>.75f)return false;
        float wet=batch[MixIngredient.Water]+batch[MixIngredient.Acid]+batch[MixIngredient.Milk]+batch[MixIngredient.Oil]+
            batch[MixIngredient.Butter]+batch[MixIngredient.RenderedFat]+batch[MixIngredient.White]+batch[MixIngredient.Yolk];
        return wet>=batch.Mass*(batch.HasSolubleSolids?.12f:.28f);
    }
    public static Style DefaultStyle(MixBatch batch)
    {
        if(batch.Result==MixResult.Mayonnaise||batch.Result==MixResult.Hollandaise||batch.Result==MixResult.Custard||
            batch.Result==MixResult.Batter||batch.Thickening>.25f||batch.CookProgress>.18f||
            batch.SauceViscosity>.45f||batch[MixIngredient.Sugar]+batch[MixIngredient.Flour]>batch.Mass*.22f)return Style.Dollop;
        return Style.Puddle;
    }
    // The closed normalized meshes integrate to these dimensionless
    // volumes (triangle signed-volume sums). Convert ~40g to a plausible
    // 40–43ml and adapt height to stroke width/depth: a swipe broadens and
    // lowers rather than creating or losing visible volume.
    const float PuddleVolume=.54986f,DollopVolume=.39804f,SwipeVolume=.24694f;
    static Vector3 Dimensions(MixBatch batch,Style style,float width,float depth)
    {
        float ratio=Mathf.Max(.015f,batch.Mass/40f),factor=Mathf.Pow(ratio,1f/3f);
        bool thin=style==Style.Puddle||style==Style.ThinSpread;
        float normalized=thin?PuddleVolume:style==Style.Swipe?SwipeVolume:DollopVolume;
        float volume=(thin?.000040f:.000043f)*ratio;
        float x=width*factor,z=depth*factor;
        return new Vector3(x,volume/(normalized*x*z),z);
    }
    public static Vector3 Size(MixBatch batch,Style style)
    {
        if(style==Style.Swipe)return Dimensions(batch,style,.166f,.065f);
        if(style==Style.ThinSpread)return Dimensions(batch,style,.155f,.088f);
        if(style==Style.Puddle)return Dimensions(batch,style,.117f,.102f);
        return Dimensions(batch,style,.073f,.058f);
    }
    static Vector3 StrokeSize(MixBatch batch,Style style,float strength)
    {
        if(style==Style.Swipe)return Dimensions(batch,style,Mathf.Lerp(.105f,.166f,strength),Mathf.Lerp(.073f,.065f,strength));
        if(style==Style.ThinSpread)return Dimensions(batch,style,Mathf.Lerp(.124f,.155f,strength),Mathf.Lerp(.101f,.088f,strength));
        return Size(batch,style);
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
        bool thin=style==Style.Puddle||style==Style.ThinSpread;
        Color color=ColorOf(batch);
        if(thin)
        {
            float mass=Mathf.Max(.001f,batch.Mass);
            float water=batch[MixIngredient.Water]/mass,lemon=batch[MixIngredient.Acid]/mass;
            float oil=(batch[MixIngredient.Oil]+batch[MixIngredient.RenderedFat])/mass;
            float clear=water+lemon+oil+(batch[MixIngredient.Sugar]+batch[MixIngredient.Salt]) /mass
                +.55f*batch[MixIngredient.Butter]/mass;
            color.a=Mathf.Lerp(1f,.45f,Mathf.InverseLerp(.30f,1f,clear));
            // Water is nearly colorless; lemon and oil retain their real hue
            // but are shallow translucent films rather than opaque blobs.
            float fond=batch.ExtraFlavor.FondTint(mass);
            if(water>.75f&&!batch.HasSolubleSolids)
            {
                if(fond>0)color.a=Mathf.Max(color.a,.30f+.24f*fond);
                else {color=Color.Lerp(color,new Color(.89f,.96f,.98f,color.a),water*.75f);color.a=Mathf.Lerp(color.a,.23f,water);}
            }
            else if(lemon>.75f)color.a=Mathf.Lerp(color.a,.43f,lemon);
            else if(oil>.75f)color.a=Mathf.Lerp(color.a,.48f,oil);
            if(batch.HasSolubleSolids)color.a=Mathf.Max(color.a,.38f+.58f*batch.SauceViscosity);
        }
        food.data.raw=color;food.data.mid=color;
        Color cooked=food.data.cooked;cooked.a=color.a;food.data.cooked=cooked;
        Color browned=batch.HasSolubleSolids?Color.Lerp(color,new Color(.075f,.038f,.018f),.7f):food.data.browned;
        browned.a=color.a;food.data.browned=browned;
        float smooth=thin?.83f:.57f;
        if(batch.HasSolubleSolids)smooth=Mathf.Lerp(Mathf.Lerp(.65f,.43f,batch.SauceViscosity),.20f,Mathf.Clamp01((batch.CookBrowning-1f)/.38f));
        else if(batch.ExtraFlavor.FondTint(batch.Mass)>0)smooth=Mathf.Min(smooth,.65f);
        EggVisual.Paint(food.GetComponent<Renderer>().sharedMaterial,color,smooth,color.a);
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
        bool thin=style==Style.Puddle||style==Style.ThinSpread;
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
                float h=thin?Mathf.Pow(1-r*r,.27f):Mathf.Pow(1-r*r,.84f);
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

    static bool DirectPlate(FoodState food,out Plate plate)
    {
        plate=null;
        if(!food||FoodDropPhysics.Moving(food)||!food.TryGetComponent(out Collider foodBody)||!foodBody.enabled)return false;
        foreach(var candidate in Object.FindObjectsByType<Plate>(FindObjectsSortMode.None))
        {
            var body=candidate.GetComponent<Collider>();
            // Use the physical contact tolerance used by the actual plate,
            // but reject an elevated sauce sitting on a stack of fries.
            if(body&&body.enabled&&candidate.SupportsFood(food)&&
                Mathf.Abs(food.GetComponent<Renderer>().bounds.min.y-body.bounds.max.y)<.018f)
            {plate=candidate;return true;}
        }
        return false;
    }
    // The spoon need not hit the exact sauce pixel. When it passes over
    // exposed plate, its actual head can reach a nearby visible sauce edge.
    // A hit on another food or utensil is NOT skipped to snag through it.
    public static SaucePlating FindStyleTarget(Vector3 point)
    {
        Physics.SyncTransforms();
        if(!Physics.Raycast(point,Vector3.down,out RaycastHit hit,1.10f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return null;
        if(hit.collider.TryGetComponent(out FoodState exact)&&exact.TryGetComponent(out SaucePlating exactArt)&&DirectPlate(exact,out _))
            return exactArt;
        var plate=hit.collider.GetComponent<Plate>();
        if(!plate)return null;
        SaucePlating best=null;float nearest=.048f;
        foreach(var food in FoodState.All)
        {
            if(!food||!food.TryGetComponent(out SaucePlating art)||!DirectPlate(food,out Plate support)||support!=plate)continue;
            var col=food.GetComponent<Collider>();
            Vector3 plane=new Vector3(point.x,col.bounds.center.y,point.z),edge=col.ClosestPoint(plane);
            float distance=Vector2.Distance(new Vector2(plane.x,plane.z),new Vector2(edge.x,edge.z));
            if(distance>nearest)continue;
            Vector3 target=col.bounds.center;target.y=col.bounds.max.y-.001f;
            if(Physics.Linecast(point,target,out RaycastHit between,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&between.collider!=col)continue;
            nearest=distance;best=art;
        }
        return best;
    }
    // Sample the intervening spoon-head path as well as today's endpoint;
    // fast mouse movement can traverse a small dollop between frames.
    public static SaucePlating SweptTarget(Vector3 from,Vector3 to,out Vector3 contact)
    {
        float distance=Vector2.Distance(new Vector2(from.x,from.z),new Vector2(to.x,to.z));
        int steps=Mathf.Clamp(Mathf.CeilToInt(distance/.022f),1,12);
        for(int i=1;i<=steps;i++)
        {
            contact=Vector3.Lerp(from,to,i/(float)steps);
            var art=FindStyleTarget(contact);
            if(art)return art;
        }
        contact=to;return null;
    }
    // Validate the real oriented proxy, not a much larger diagonal AABB.
    // All corners have to rest on this plate and the candidate must not
    // intersect any other real collider, including fries at its sides.
    static bool TrySupportedStroke(Vector3 desired,Vector3 size,Quaternion rotation,Collider support,out Vector3 center)
    {
        center=desired;float height=0f;
        for(int i=0;i<5;i++)
        {
            Vector3 offset=i==0?Vector3.zero:rotation*new Vector3((i%2==0?1:-1)*size.x*.49f,0f,(i<=2?1:-1)*size.z*.49f);
            Vector3 ray=desired+offset;ray.y=2.5f;
            if(!Physics.Raycast(ray,Vector3.down,out RaycastHit hit,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.collider!=support)return false;
            if(i==0)height=hit.point.y;else if(Mathf.Abs(height-hit.point.y)>.008f)return false;
        }
        if(height<.015f)return false;
        center.y=height+size.y*.5f;
        foreach(var col in Physics.OverlapBox(center,new Vector3(size.x*.495f,size.y*.47f,size.z*.495f),rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(col&&col!=support)return false;
        return true;
    }
    static bool SupportsOtherFood(FoodState sauce)
    {
        var support=sauce.GetComponent<Collider>();
        if(!support||!support.enabled)return false;
        Physics.SyncTransforms();
        Bounds lower=support.bounds;
        foreach(var food in FoodState.All)
        {
            if(!food||food==sauce||!food.TryGetComponent(out Collider upper)||!upper.enabled)continue;
            Bounds bounds=upper.bounds;
            if(Mathf.Abs(bounds.min.y-lower.max.y)>.012f)continue;
            // A real central support ray is sufficient; a rotated baton
            // can also rest on the edge of sauce, so sample its actual
            // collider underside before checking the closest support.
            if(BreadingCoating.TouchesSupport(food,support))return true;
            for(int i=1;i<=8;i++)
            {
                float angle=i*Mathf.PI*.25f;
                Vector3 p=bounds.center+new Vector3(Mathf.Cos(angle)*bounds.extents.x*.8f,0f,
                    Mathf.Sin(angle)*bounds.extents.z*.8f);
                p.y=bounds.min.y-.025f;
                if(!upper.Raycast(new Ray(p,Vector3.up),out RaycastHit underside,bounds.size.y+.05f))continue;
                if(Mathf.Abs(underside.point.y-lower.max.y)>.008f)continue;
                Vector3 ray=underside.point+Vector3.up*.005f;
                Collider first=null;float nearest=float.PositiveInfinity;
                foreach(var hit in Physics.RaycastAll(ray,Vector3.down,.025f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    if(hit.collider==upper||hit.collider.transform==food.transform)continue;
                    if(hit.distance<nearest){nearest=hit.distance;first=hit.collider;}
                }
                if(first==support)return true;
            }
        }
        return false;
    }
    public bool TryStroke(Vector3 anchor,Vector3 direction,float strength,bool dragging,out string notice)
    {
        var food=GetComponent<FoodState>();
        if(!food||!food.TryGetComponent(out MixPortionAppearance mix)||mix.Batch==null||mix.Batch.Mass<=.001f||!DirectPlate(food,out Plate plate))
        {notice="Aim the spoon over a settled sauce on the plate";return false;}
        if(SupportsOtherFood(food)){notice="Move food off sauce first";return false;}
        var batch=mix.Batch;
        Style natural=DefaultStyle(batch);
        Style shaped=natural==Style.Puddle?Style.ThinSpread:Style.Swipe;
        Style next=Shape==shaped&&!dragging?natural:shaped;
        direction.y=0f;
        if(direction.sqrMagnitude<.000001f)direction=Vector3.right;
        direction.Normalize();
        Quaternion rotation=Quaternion.Euler(0,-Mathf.Atan2(direction.z,direction.x)*Mathf.Rad2Deg,0);
        Collider support=plate.GetComponent<Collider>(),body=food.GetComponent<Collider>();
        body.enabled=false;
        Physics.SyncTransforms();
        float chosen=0f;Vector3 size=Vector3.zero,center=Vector3.zero;bool clear=false;
        try
        {
            // Prefer the requested live stroke length. If the plate is
            // crowded, shorten it and try a small, bounded shift along the
            // gesture, never moving it off-plate or across another piece.
            for(int shorten=0;shorten<4&&!clear;shorten++)
            {
                chosen=Mathf.Clamp01(strength)*Mathf.Pow(.62f,shorten);
                size=StrokeSize(batch,next,chosen);
                for(int offset=0;offset<3&&!clear;offset++)
                {
                    float shift=offset==0?0f:offset==1?.012f:-.012f;
                    Vector3 candidate=anchor+direction*shift;
                    clear=TrySupportedStroke(candidate,size,rotation,support,out center);
                }
             }
        }
        finally {body.enabled=true;Physics.SyncTransforms();}
        if(!clear){notice="No room in this direction • swipe toward clear plate";return false;}
        food.transform.SetPositionAndRotation(center,rotation);food.transform.localScale=size;
        Apply(food,batch,next);StrokeStrength=chosen;Physics.SyncTransforms();
        notice=next==Style.ThinSpread?"Thin sauce spread into a shallow layer":
            next==Style.Swipe?(chosen+.09f<strength?"Short swipe • nearby food limits space":"Sauce styled into a spoon swipe"):
            next==Style.Puddle?"Sauce gathered into a shallow puddle":"Sauce shaped into a dollop";
        return true;
    }
    public static bool TryStyle(Vector3 point,Vector3 direction,out string notice,bool drag=false)
    {
        var art=FindStyleTarget(point);
        if(!art){notice="Aim the spoon over a plated sauce";return false;}
        return art.TryStroke(art.transform.position,direction,1f,drag,out notice);
    }

    public static float Scoop(Vector3 point,MixBatch target,float requested)
        =>Scoop(point,target,requested,out _);
    public static float Scoop(Vector3 point,MixBatch target,float requested,out string notice)
    {
        notice="";
        if(target==null||target.Room<=.001f||!FindTarget(point,out var food,out var art,out var batch,out var plate))return 0;
        if(SupportsOtherFood(food)){notice="Move food off sauce first";return 0;}
        // Extras on a portion have their own physical ledgers. Do not silently
        // discard or duplicate them through this clean-sauce withdrawal path.
        if(food.TasteSeasoning.TotalMass>.0001f||food.GetComponent<BreadingCoating>()||food.GetComponent<SurfaceMixtureCoating>())return 0;
        float previous=batch.Mass;
        float accepted=batch.TransferTo(target,Mathf.Min(requested,target.Room));
        if(accepted<=0)return 0;
        // If a real portion acquired extra infused face flavor while held
        // in a pan, reclaim that same fraction as part of the spoonful.
        if(food.TryGetComponent(out FoodInfusion infusion))
            infusion.TakeFractionTo(target.ExtraFlavor,batch.Mass<=.001f?1f:Mathf.Clamp01(accepted/previous));
        if(batch.Mass<=.001f){food.gameObject.SetActive(false);Destroy(food.gameObject);return accepted;}
        food.amount=batch.Mass;
        Vector3 size=StrokeSize(batch,art.Shape,art.StrokeStrength),position=food.transform.position;
        position.y=plate.GetComponent<Collider>().bounds.max.y+size.y*.5f;
        food.transform.position=position;food.transform.localScale=size;
        Physics.SyncTransforms();return accepted;
    }
}
