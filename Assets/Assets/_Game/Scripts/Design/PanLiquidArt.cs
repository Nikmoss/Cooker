using System.Collections.Generic;
using UnityEngine;

// Visual adapters: each vessel owns two dynamic, collider-free clipped
// height meshes; droplets and ripples are visual only and never debit liquid.
public static class PanLiquidArt
{
    public static void Setup(Pan pan)
    {
        if(!pan.GetComponent<PanSplashArt>())pan.gameObject.AddComponent<PanSplashArt>();
        if(CookerGameFlow.IsFreeCooking&&!pan.GetComponent<PanFondArt>())pan.gameObject.AddComponent<PanFondArt>();
    }
    public static void Apply(GameObject visual)
    {
        if(!visual.GetComponent<PanLiquidLayer>())visual.AddComponent<PanLiquidLayer>();
    }
    public static void UpdateLayer(GameObject visual,Pan pan,bool fat)
    {
        Apply(visual);
        visual.GetComponent<PanLiquidLayer>().Refresh(pan,fat);
    }
}

[RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
public sealed class PanLiquidLayer : MonoBehaviour
{
    const int Rings=15,Segments=80;
    Mesh mesh;
    readonly List<Vector3> vertices=new(14000),normals=new(14000);
    readonly List<Vector2> uv=new(14000);
    readonly List<int> indices=new(14000);
    readonly List<Vector3> clipped=new(4);
    float nextUpdate,phaseTime,panScaleY,impactX,impactZ,impactAge,impactStrength,ambient,cap;
    float lastMean=-1f,lastLower=-1f;
    bool lastMoving;
    int lastImpact=-1;
    Pan pan;
    bool fat;
    readonly Sample[] samples=new Sample[1+Rings*Segments];
    struct Sample { public float x,z,depth; }

    void Awake()
    {
        mesh=new Mesh{name="Cooker liquid height field"};
        mesh.MarkDynamic();GetComponent<MeshFilter>().sharedMesh=mesh;
    }

    public void Refresh(Pan source,bool isFat)
    {
        pan=source;fat=isFat;
        transform.localScale=Vector3.one;transform.localPosition=Vector3.zero;
        bool moving=source.on || source.LiquidImpactIntensity>.004f || source.LocalLayerSpreading(isFat) || (isFat && source.LocalLayerSpreading(false));
        float mean=isFat?source.FatDepth:source.WaterDepth,lower=isFat?source.WaterDepth:0f;
        if(!moving && !lastMoving && lastImpact==source.LiquidImpactSequence &&
            Mathf.Abs(lastMean-mean)<.000001f && Mathf.Abs(lastLower-lower)<.000001f && mesh.vertexCount>0)return;
        if(Time.unscaledTime<nextUpdate && mesh.vertexCount>0)return;
        nextUpdate=Time.unscaledTime+.065f;phaseTime=Time.time;lastMean=mean;lastLower=lower;lastMoving=moving;
        lastImpact=source.LiquidImpactSequence;
        panScaleY=Mathf.Max(.001f,source.transform.lossyScale.y);
        Vector3 p=source.transform.InverseTransformPoint(source.LiquidImpactPosition);
        impactX=p.x;impactZ=p.z;impactAge=source.LiquidImpactAge;impactStrength=source.LiquidImpactIntensity;
        ambient=source.on?1f:0f;cap=source.maxLiquidLevel+.001f;
        Rebuild();
    }

    Sample Point(float x,float z)=>new Sample{x=x,z=z,depth=fat?pan.LocalFatDepth(x,z):pan.LocalWaterDepth(x,z)};
    Sample Polar(int ring,int segment)
    {
        float a=segment*Mathf.PI*2f/Segments,r=.4795f*ring/Rings;
        return Point(r*Mathf.Cos(a),r*Mathf.Sin(a));
    }

    float Surface(float x,float z)
    {
        float depth=fat?pan.LocalFatDepth(x,z):pan.LocalWaterDepth(x,z);
        float lower=fat?pan.LocalWaterDepth(x,z):0;
        // Two small waves: slow ambient motion and a damped travelling ring
        // spreading from the most recent impact. In very thin films the
        // amplitude cannot exceed a fraction of the existing local depth.
        float dx=x-impactX,dz=z-impactZ;
        float distance=Mathf.Sqrt(dx*dx+dz*dz);
        float ring=distance-impactAge*.85f;
        float envelope=Mathf.Exp(-ring*ring*42f)*impactStrength;
        float ripple=Mathf.Sin(distance*43f-impactAge*29f)*envelope*.0032f;
        float shimmer=Mathf.Sin(x*22f+z*13f+phaseTime*2.7f)*.00035f*ambient;
        float wave=Mathf.Clamp(ripple+shimmer,-depth*.30f,depth*.30f);
        return Mathf.Clamp(lower+depth+wave,0,cap);
    }

    int Index(int ring,int segment)=>ring==0?0:1+(ring-1)*Segments+segment%Segments;
    void Rebuild()
    {
        vertices.Clear();normals.Clear();uv.Clear();indices.Clear();
        samples[0]=Point(0,0);
        bool full=samples[0].depth>=Pan.VisibleFilmDepth;
        for(int r=1;r<=Rings;r++)for(int i=0;i<Segments;i++)
        {
            Sample p=Polar(r,i);samples[Index(r,i)]=p;full&=p.depth>=Pan.VisibleFilmDepth;
        }
        // Deep uniform vessels use shared indexed vertices, not duplicated
        // clipped triangle vertices. Narrow puddles use the same grid and a
        // clipped boundary; both share the exact same depth field.
        if(full)
        {
            foreach(var p in samples)Vertex(new Vector3(p.x,0,p.z));
            for(int i=0;i<Segments;i++)
            {
                Triangle(0,Index(1,i+1),Index(1,i));
                for(int r=1;r<Rings;r++)
                {
                    int a=Index(r,i),b=Index(r,i+1),c=Index(r+1,i),d=Index(r+1,i+1);
                    Triangle(a,b,c);Triangle(b,d,c);
                }
            }
        }
        else
        {
            for(int i=0;i<Segments;i++)
            {
                Clip(samples[0],samples[Index(1,i+1)],samples[Index(1,i)]);
                for(int r=1;r<Rings;r++)
                {
                    Sample a=samples[Index(r,i)],b=samples[Index(r,i+1)],c=samples[Index(r+1,i)],d=samples[Index(r+1,i+1)];
                    Clip(a,b,c);Clip(b,d,c);
                }
            }
        }
        mesh.Clear(false);
        mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0,false);
        mesh.RecalculateBounds();
    }
    void Triangle(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}

    void AddClipped(Sample a,Sample b)
    {
        bool ia=a.depth>=Pan.VisibleFilmDepth,ib=b.depth>=Pan.VisibleFilmDepth;
        if(ia)clipped.Add(new Vector3(a.x,0,a.z));
        if(ia!=ib)
        {
            float t=(Pan.VisibleFilmDepth-a.depth)/(b.depth-a.depth);
            clipped.Add(new Vector3(Mathf.Lerp(a.x,b.x,t),0,Mathf.Lerp(a.z,b.z,t)));
        }
    }

    void Clip(Sample a,Sample b,Sample c)
    {
        clipped.Clear();
        AddClipped(a,b);AddClipped(b,c);AddClipped(c,a);
        for(int i=1;i+1<clipped.Count;i++)
        {
            int first=vertices.Count;Vertex(clipped[0]);Vertex(clipped[i]);Vertex(clipped[i+1]);Triangle(first,first+1,first+2);
        }
    }

    void Vertex(Vector3 p)
    {
        float scaleY=panScaleY;
        float h=Surface(p.x,p.z);
        const float epsilon=.008f;
        float dx=(Surface(p.x+epsilon,p.z)-Surface(p.x-epsilon,p.z))/(2f*epsilon*scaleY);
        float dz=(Surface(p.x,p.z+epsilon)-Surface(p.x,p.z-epsilon))/(2f*epsilon*scaleY);
        // Keep the normals sane along the circular vessel wall.
        if(p.x*p.x+p.z*p.z>.222f){dx=0;dz=0;}
        vertices.Add(new Vector3(p.x,1f+h/scaleY,p.z));
        normals.Add(new Vector3(-dx,1,-dz).normalized);
        uv.Add(new Vector2(p.x+.5f,p.z+.5f));
    }

    void OnDestroy(){if(mesh)Destroy(mesh);}
}

// One small world-space droplet system per vessel. The existing bubbling and
// audio continue to own hot boiling/oil reactions; this also works when cold.
[RequireComponent(typeof(Pan))]
public sealed class PanSplashArt : MonoBehaviour
{
    Pan pan;
    ParticleSystem particles;
    Material material;
    Texture2D texture;
    int seen;
    uint rng=0x9E3779B9;

    void Start()
    {
        pan=GetComponent<Pan>();
        Shader shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if(!shader || !shader.isSupported)return;
        var go=new GameObject("Liquid impact droplets");
        go.transform.SetParent(transform,false);
        particles=go.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=particles.main;main.playOnAwake=false;main.loop=true;
        main.simulationSpace=ParticleSystemSimulationSpace.World;main.scalingMode=ParticleSystemScalingMode.Shape;
        main.maxParticles=110;main.gravityModifier=1f;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        var emission=particles.emission;emission.enabled=false;
        var shape=particles.shape;shape.enabled=false;
        texture=new Texture2D(16,16,TextureFormat.RGBA32,false);
        for(int z=0;z<16;z++)for(int x=0;x<16;x++)
        {
            float u=(x+.5f)/8f-1f,v=(z+.5f)/8f-1f;
            float a=Mathf.Clamp01((1f-u*u-v*v)*4f);
            texture.SetPixel(x,z,new Color(1,1,1,a));
        }
        texture.Apply(false,true);
        material=new Material(shader){name="Cooker liquid droplet"};
        material.SetTexture("_BaseMap",texture);material.SetColor("_BaseColor",Color.white);
        material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue=3000;
        var renderer=go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.sharedMaterial=material;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        particles.Play();
    }

    float Next(){rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;return (rng&0xFFFFFF)/16777216f;}
    void Update()
    {
        if(!particles||!pan||seen==pan.LiquidImpactSequence)return;
        seen=pan.LiquidImpactSequence;
        float strength=pan.LiquidImpactIntensity;
        if(strength<.04f)return;
        Vector3 point=pan.LiquidImpactPosition;
        point.y=pan.LocalLiquidSurfaceY(point)+.003f;
        Color color=pan.HasWater?new Color(.78f,.90f,.94f,.78f):new Color(.95f,.71f,.28f,.8f);
        int count=Mathf.Clamp(Mathf.RoundToInt(2+strength*22),1,24);
        for(int i=0;i<count && particles.particleCount<100;i++)
        {
            float angle=Next()*Mathf.PI*2f;
            float up=Mathf.Lerp(.30f,.95f,Next())*(.6f+strength*.8f);
            float lateral=Mathf.Lerp(.05f,.46f,Next())*(.5f+strength);
            var e=new ParticleSystem.EmitParams {
                position=point,
                velocity=new Vector3(Mathf.Cos(angle)*lateral,up,Mathf.Sin(angle)*lateral),
                startLifetime=Mathf.Max(.06f,2f*up/9.81f),
                startSize=Mathf.Lerp(.004f,.012f,Next())*(.65f+.35f*strength),
                startColor=color
            };
            particles.Emit(e,1);
        }
    }

    void OnDestroy(){if(material)Destroy(material);if(texture)Destroy(texture);}
}
