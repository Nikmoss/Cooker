using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Each physical composition patch has a bounded collider-free visible surface.
// The actual mass and heat are wholly owned by PanMixture/MixBatch.
[RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
public sealed class PanMixtureArt : MonoBehaviour
{
    const int Segments=48;
    readonly List<Vector3> vertices=new(1+Segments*3);
    readonly List<Vector2> uv=new(1+Segments*3);
    readonly List<int> indices=new(Segments*15);
    Mesh mesh;
    Material material;
    MeshRenderer surfaceRenderer;
    float refreshAt;

    void Awake()
    {
        mesh=new Mesh{name="Localized compositional pan surface"};mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh=mesh;
        material=EggVisual.CreateMaterial("Cooker mixture surface",Color.white,.58f);
        surfaceRenderer=GetComponent<MeshRenderer>();surfaceRenderer.sharedMaterial=material;
        surfaceRenderer.shadowCastingMode=ShadowCastingMode.Off;
        surfaceRenderer.receiveShadows=true;
    }

    static Color IngredientColor(MixIngredient component,bool cooked)
    {
        switch(component)
        {
            case MixIngredient.Flour:return cooked?new Color(.83f,.64f,.35f):new Color(.92f,.86f,.69f);
            case MixIngredient.Sugar:return cooked?new Color(.78f,.39f,.075f):new Color(.98f,.97f,.92f);
            case MixIngredient.Milk:return cooked?new Color(.92f,.84f,.63f):new Color(.96f,.96f,.86f);
            case MixIngredient.Acid:return new Color(.86f,.79f,.39f);
            case MixIngredient.Water:return new Color(.66f,.78f,.82f);
            case MixIngredient.Oil:return new Color(.78f,.57f,.17f);
            case MixIngredient.Butter:return new Color(.94f,.81f,.32f);
            case MixIngredient.White:return cooked?new Color(.96f,.96f,.89f):new Color(.78f,.84f,.75f);
            case MixIngredient.Yolk:return cooked?new Color(.99f,.72f,.22f):new Color(.98f,.55f,.08f);
            case MixIngredient.RenderedFat:return new Color(.84f,.69f,.35f);
            case MixIngredient.Crumbs:return cooked?new Color(.75f,.45f,.17f):new Color(.83f,.69f,.45f);
            case MixIngredient.Salt:return new Color(.97f,.97f,.96f);
            case MixIngredient.Pepper:return new Color(.24f,.21f,.17f);
            case MixIngredient.Chili:return cooked?new Color(.58f,.13f,.043f):new Color(.82f,.15f,.055f);
            default:return Color.white;
        }
    }

    static Color ColorOf(MixBatch batch,bool cooked)
    {
        Color result=Color.white;
        float accumulated=0;
        foreach(MixIngredient component in System.Enum.GetValues(typeof(MixIngredient)))
        {
            float mass=batch[component];
            if(mass<=.00001f)continue;
            Color color=IngredientColor(component,cooked);
            result=accumulated<=0?color:Color.Lerp(result,color,mass/(accumulated+mass));
            accumulated+=mass;
        }
        return result;
    }

    public void Refresh(Pan pan,MixBatch batch,Vector2 center,float radius,float thickness,bool force)
    {
        if(!mesh||!pan||batch==null||batch.Mass<=.001f)return;
        if(!force&&Time.unscaledTime<refreshAt)return;
        refreshAt=Time.unscaledTime+.08f;
        float set=Mathf.Clamp01(batch.CookProgress),brown=Mathf.Clamp01(batch.CookBrowning*.75f);
        Color color=Color.Lerp(ColorOf(batch,false),ColorOf(batch,true),set);
        color=Color.Lerp(color,new Color(.43f,.23f,.075f),brown);
        if(batch.CookBrowning>1f)
            color=Color.Lerp(color,new Color(.135f,.088f,.046f),Mathf.Clamp01((batch.CookBrowning-1f)/.65f));
        float whiteRatio=batch[MixIngredient.White]/Mathf.Max(.001f,batch.Mass);
        float alpha=Mathf.Lerp(1f,Mathf.Lerp(.54f,1f,set),whiteRatio);
        EggVisual.Paint(material,color,Mathf.Lerp(.71f,.27f,set),alpha);
        vertices.Clear();uv.Clear();indices.Clear();
        float sy=Mathf.Max(.001f,Mathf.Abs(pan.transform.lossyScale.y));
        float t=Time.time,setFactor=1f-set;
        float cap=pan.maxLiquidLevel;
        float Surface(float x,float z)
        {
            float native=pan.LocalWaterDepth(x,z)+pan.LocalFatDepth(x,z);
            return 1f+Mathf.Min(cap,native)/sy;
        }
        void Add(float x,float y,float z,float u,float v)
        {
            vertices.Add(new Vector3(x,y,z));uv.Add(new Vector2(u,v));
        }
        float baseY=Surface(center.x,center.y);
        float topY=baseY+Mathf.Clamp(thickness,0f,cap)/sy;
        Add(center.x,Mathf.Min(1f+cap/sy,topY+.0018f*set/sy),center.y,.5f,.5f);
        for(int i=0;i<Segments;i++)
        {
            float a=2f*Mathf.PI*i/Segments;
            // Uneven dough and egg edges; a little rippling before setting.
            float edge=radius*(1f+.028f*Mathf.Sin(3*a+.9f)+.024f*Mathf.Sin(7*a-1.6f)+
                .012f*setFactor*Mathf.Sin(a*5+t*4.5f));
            Vector2 point=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*edge;
            if(point.magnitude>.477f)point=point.normalized*.477f;
            float floor=Surface(point.x,point.y);
            float ripple=.00035f*setFactor*Mathf.Sin(a*8+t*4.2f);
            float peak=Mathf.Min(1f+cap/sy,floor+(thickness+ripple)/sy);
            Add(point.x,peak,point.y,.5f+.48f*Mathf.Cos(a),.5f+.48f*Mathf.Sin(a));
        }
        for(int i=0;i<Segments;i++)
        {
            var p=vertices[1+i];
            Add(p.x,Mathf.Max(1f,Surface(p.x,p.z)-.0006f/sy),p.z,uv[i+1].x,uv[i+1].y);
        }
        for(int i=0;i<Segments;i++)
        {
            int a=1+i,b=1+(i+1)%Segments;
            indices.Add(0);indices.Add(b);indices.Add(a);
            indices.Add(a);indices.Add(b);indices.Add(a+Segments);
            indices.Add(b);indices.Add(b+Segments);indices.Add(a+Segments);
        }
        mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0,false);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
    }

    void OnDestroy()
    {
        if(mesh)Destroy(mesh);
        if(material)Destroy(material);
    }
}
