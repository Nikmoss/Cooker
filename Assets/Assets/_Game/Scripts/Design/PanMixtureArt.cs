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
    readonly List<Color> grainColors=new(PanSeasoningVisualPolicy.MaxGrains*PanSeasoningVisualPolicy.VerticesPerGrain);
    Mesh mesh;
    Material material,grainMaterial;
    MeshRenderer surfaceRenderer;
    float refreshAt;
    public bool ShowingDrySeasoning {get;private set;}
    public int VisibleSeasoningGrains {get;private set;}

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
        if(PanSeasoningVisualPolicy.IsDryOnly(batch))
        {
            RefreshGrains(pan,batch,center,radius);
            return;
        }
        ShowingDrySeasoning=false;VisibleSeasoningGrains=0;
        surfaceRenderer.sharedMaterial=material;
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
        mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0,false);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
    }

    static float Sample(int index,int channel)
    {
        uint h=unchecked((uint)(index+1)*0x9E3779B9u+(uint)channel*0x85EBCA6Bu);
        h^=h>>16;h*=0x7FEB352Du;h^=h>>15;h*=0x846CA68Bu;h^=h>>16;
        return (h&0xFFFFFFu)/16777216f;
    }

    static Color GrainColor(MixIngredient kind,float sample)
    {
        if(kind==MixIngredient.Salt)
            return Color.Lerp(new Color(.76f,.72f,.62f),new Color(.97f,.96f,.91f),sample);
        if(kind==MixIngredient.Pepper)
            return Color.Lerp(new Color(.12f,.075f,.045f),new Color(.49f,.31f,.16f),sample);
        return Color.Lerp(new Color(.50f,.055f,.012f),new Color(.94f,.26f,.045f),sample);
    }

    // A sub-gram dry seasoning region used to render a rounded, glossy disc
    // with an artificial 2 mm minimum fluid thickness. Replace only this art
    // with bounded angular, millimetre-scale grains on its native surface.
    // No collider or extra ingredient is created. Existing aqueous/fat
    // waves, real bubbles and the authoritative region/scoop remain unchanged.
    void RefreshGrains(Pan pan,MixBatch batch,Vector2 center,float radius)
    {
        if(!grainMaterial)
        {
            var template=Resources.Load<Material>("CookerArt/SeasoningGrain");
            var shader=template?template.shader:Shader.Find("Cooker/SeasoningSurface");
            grainMaterial=shader?new Material(shader):
                EggVisual.CreateMaterial("Dry pan seasoning",Color.white,.16f);
            grainMaterial.name="Dry pan seasoning grains";
            grainMaterial.SetColor("_BaseColor",Color.white);
            grainMaterial.SetFloat("_Smoothness",.16f);
        }
        surfaceRenderer.sharedMaterial=grainMaterial;
        vertices.Clear();uv.Clear();indices.Clear();grainColors.Clear();
        ShowingDrySeasoning=true;
        VisibleSeasoningGrains=PanSeasoningVisualPolicy.GrainCount(batch);
        Vector3 scale=pan.transform.lossyScale;
        float sx=Mathf.Max(.001f,Mathf.Abs(scale.x)),sy=Mathf.Max(.001f,Mathf.Abs(scale.y)),
            sz=Mathf.Max(.001f,Mathf.Abs(scale.z));
        for(int i=0;i<VisibleSeasoningGrains;i++)
        {
            MixIngredient kind=PanSeasoningVisualPolicy.GrainKind(batch,i);
            float a=Sample(i,0)*2f*Mathf.PI,radial=Mathf.Sqrt(Sample(i,1))*radius*.88f;
            Vector2 point=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radial;
            // Keep each grain just inside the real rim, not the white wall.
            if(point.magnitude>.465f)point=point.normalized*.465f;
            float depth=Mathf.Min(pan.maxLiquidLevel,pan.LocalWaterDepth(point.x,point.y)+pan.LocalFatDepth(point.x,point.y));
            // The liquid art has a small ambient surface wave. A tiny lift
            // avoids fighting its coplanar faces; a real splash may still
            // briefly cover the grains rather than producing fake foam.
            float floor=1f+(depth+.00042f)/sy;
            float worldRadius=PanSeasoningVisualPolicy.RadiusMeters(Sample(i,2))*
                (kind==MixIngredient.Salt?1f:.82f);
            float height=PanSeasoningVisualPolicy.HeightMeters(Sample(i,3))*
                (kind==MixIngredient.Chili?.7f:1f);
            float turn=Sample(i,4)*2f*Mathf.PI;
            Color color=GrainColor(kind,Sample(i,5));
            Vector3 Corner(int corner)
            {
                float angle=turn+corner*Mathf.PI*.5f;
                float r=worldRadius*Mathf.Lerp(.70f,1f,Sample(i,6+corner));
                return new Vector3(point.x+Mathf.Cos(angle)*r/sx,floor,
                                   point.y+Mathf.Sin(angle)*r/sz);
            }
            Vector3 peak=new Vector3(point.x,floor+height/sy,point.y);
            // Four faceted triangles, duplicates retain angular normals.
            for(int j=0;j<4;j++)
            {
                int first=vertices.Count;
                vertices.Add(Corner(j));vertices.Add(peak);vertices.Add(Corner((j+1)%4));
                grainColors.Add(color);grainColors.Add(color);grainColors.Add(color);
                indices.Add(first);indices.Add(first+1);indices.Add(first+2);
            }
        }
        mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetColors(grainColors);mesh.SetTriangles(indices,0,false);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
    }

    void OnDestroy()
    {
        if(mesh)Destroy(mesh);
        if(material)Destroy(material);
        if(grainMaterial)Destroy(grainMaterial);
    }
}
