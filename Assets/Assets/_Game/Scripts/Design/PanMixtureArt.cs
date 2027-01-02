using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Each physical composition patch has a bounded collider-free visible surface.
// The actual mass and heat are wholly owned by PanMixture/MixBatch.
[RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
public sealed class PanMixtureArt : MonoBehaviour
{
    const int Segments=48,FilmRings=6;
    readonly List<Vector3> vertices=new(1+Segments*FilmRings);
    readonly List<Vector2> uv=new(1+Segments*FilmRings);
    readonly List<int> indices=new(Segments*FilmRings*6);
    readonly List<Color> grainColors=new(PanSeasoningVisualPolicy.MaxGrains*PanSeasoningVisualPolicy.VerticesPerGrain);
    Mesh mesh;
    Material material,grainMaterial;
    static Texture2D filmEdgeMask;
    MeshRenderer surfaceRenderer;
    float refreshAt,lastFilmTime,filmRadius,filmPhase,filmMobility;
    Vector2 filmCenter;
    public bool ShowingLiquidFilm {get;private set;}
    public float VisibleFilmRadius=>ShowingLiquidFilm?filmRadius:0;
    public float VisibleFilmDepthMeters {get;private set;}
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
            case MixIngredient.SolubleSolids:return new Color(.43f,.235f,.095f);
            default:return Color.white;
        }
    }

    static Color ColorOf(MixBatch batch,bool cooked)
    {
        Color result=Color.white;
        float accumulated=0;
        for(int i=0;i<MixBatch.IngredientCount;i++)
        {
            MixIngredient component=(MixIngredient)i;
            float mass=batch[component];
            if(mass<=.00001f)continue;
            Color color=IngredientColor(component,cooked);
            result=accumulated<=0?color:Color.Lerp(result,color,mass/(accumulated+mass));
            accumulated+=mass;
        }
        if(batch.HasSolubleSolids)result=Color.Lerp(result,new Color(.43f,.235f,.095f),Mathf.Clamp01(batch.SolubleConcentration*8f));
        return result;
    }

    public void Refresh(Pan pan,MixBatch batch,Vector2 center,float radius,float thickness,bool force)
    {
        if(!mesh||!pan||batch==null||batch.Mass<=.001f)return;
        if(!force&&Time.unscaledTime<refreshAt)return;
        refreshAt=Time.unscaledTime+.08f;
        if(PanSeasoningVisualPolicy.IsDryOnly(batch))
        {
            ShowingLiquidFilm=false;filmRadius=0;VisibleFilmDepthMeters=0;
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
        if(PanLiquidFilmPolicy.IsFilm(batch))
        {
            RefreshFilm(pan,batch,center,radius);
            return;
        }
        ShowingLiquidFilm=false;filmRadius=0;VisibleFilmDepthMeters=0;
        ClearFilmMask();
        // Viscous reductions need a soft, broad dielectric highlight and
        // rounded, nearly flat top rather than the legacy raised-center fan.
        if(batch.HasSolubleSolids)
        {
            color=VesselTransfer.ColorOf(batch);
            float smooth=Mathf.Lerp(Mathf.Lerp(.64f,.40f,batch.SauceViscosity),.18f,
                Mathf.Clamp01((batch.CookBrowning-1f)/.38f));
            EggVisual.Paint(material,color,smooth,alpha);
            RefreshThickSauce(pan,center,radius,thickness);
            return;
        }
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

    void RefreshThickSauce(Pan pan,Vector2 center,float radius,float thickness)
    {
        const int rings=12;
        vertices.Clear();uv.Clear();indices.Clear();
        float sy=Mathf.Max(.001f,Mathf.Abs(pan.transform.lossyScale.y));
        // Sauce mechanically levels rather than following every sharp local
        // wave of the thin native phase. Retain the real region's height.
        float baseDepth=pan.LocalWaterDepth(center.x,center.y)+pan.LocalFatDepth(center.x,center.y);
        float cap=pan.maxLiquidLevel;
        float top=Mathf.Min(cap,baseDepth+thickness);
        float edgeDepth=Mathf.Min(thickness*.44f,.003f);
        void Add(Vector2 p,float f)
        {
            float edge=Mathf.Max(0f,(f-.76f)/.24f);
            float h=Mathf.Max(0,top-edgeDepth*edge*edge);
            vertices.Add(new Vector3(p.x,1f+h/sy,p.y));
            uv.Add(new Vector2(p.x+.5f,p.y+.5f));
        }
        Add(center,0f);
        for(int ring=1;ring<=rings;ring++)
        {
            float f=ring/(float)rings;
            for(int j=0;j<Segments;j++)
            {
                float a=j*Mathf.PI*2f/Segments;
                float r=radius*f*(.97f+.020f*Mathf.Sin(3*a+.9f)+.010f*Mathf.Sin(7*a-1.6f));
                Vector2 p=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                if(p.magnitude>.477f)p=p.normalized*.477f;
                Add(p,f);
            }
        }
        for(int j=0;j<Segments;j++){indices.Add(0);indices.Add(1+(j+1)%Segments);indices.Add(1+j);}
        for(int ring=1;ring<rings;ring++)for(int j=0;j<Segments;j++)
        {
            int a=1+(ring-1)*Segments+j,b=1+(ring-1)*Segments+(j+1)%Segments,c=a+Segments,d=b+Segments;
            indices.Add(a);indices.Add(b);indices.Add(c);indices.Add(b);indices.Add(d);indices.Add(c);
        }
        // Separate tapered collar so side normals cannot pull the top
        // normals into an artificial radial highlight.
        int rim=1+(rings-1)*Segments,side=vertices.Count;
        for(int j=0;j<Segments;j++)
        {
            var p=vertices[rim+j];vertices.Add(p);uv.Add(uv[rim+j]);
        }
        for(int j=0;j<Segments;j++)
        {
            var p=vertices[rim+j];
            float floor=pan.LocalWaterDepth(p.x,p.z)+pan.LocalFatDepth(p.x,p.z);
            p.y=Mathf.Min(p.y,1f+Mathf.Min(cap,floor)/sy);
            vertices.Add(p);uv.Add(uv[rim+j]);
        }
        for(int j=0;j<Segments;j++)
        {
            int a=side+j,b=side+(j+1)%Segments,c=a+Segments,d=b+Segments;
            indices.Add(a);indices.Add(b);indices.Add(c);indices.Add(b);indices.Add(d);indices.Add(c);
        }
        mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0,false);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
    }

    void RefreshFilm(Pan pan,MixBatch batch,Vector2 center,float authorityRadius)
    {
        float now=Time.unscaledTime;
        float dt=ShowingLiquidFilm?Mathf.Clamp(now-lastFilmTime,0f,.15f):0f;
        lastFilmTime=now;ShowingLiquidFilm=true;
        float mobility=PanLiquidFilmPolicy.Mobility(batch);
        filmRadius=PanLiquidFilmPolicy.AdvanceRadius(filmRadius,authorityRadius,mobility,dt);
        // The tint in a thin coating is much weaker than a bowl full of
        // juice. Pale neutral straw, clear gray water, warm oil; the dark
        // skillet remains readable through the liquid.
        Color color=Color.black;
        for(int i=0;i<MixBatch.IngredientCount;i++)
        {
            MixIngredient ingredient=(MixIngredient)i;
            Color tint=ingredient switch {
                MixIngredient.Acid=>new Color(.84f,.82f,.66f),
                MixIngredient.Water=>new Color(.79f,.84f,.86f),
                MixIngredient.Oil=>new Color(.82f,.73f,.45f),
                MixIngredient.Sugar=>new Color(.92f,.91f,.86f),
                _=>BowlLiquidSurface.StreamColor(ingredient)};
            color+=tint*(batch[ingredient]/batch.Mass);
        }
        BowlLiquidSurface.Appearance(batch,out _,out _,out float smooth,out _);
        if(batch.HasSolubleSolids)color=Color.Lerp(color,new Color(.43f,.235f,.095f),Mathf.Clamp01(batch.SolubleConcentration*8f));
        if(batch.CookBrowning>.01f)color=Color.Lerp(color,new Color(.43f,.23f,.075f),Mathf.Clamp01(batch.CookBrowning*.75f));
        float fond=batch.ExtraFlavor.FondTint(batch.Mass);
        bool savory=batch.HasSolubleSolids||fond>0;
        if(savory)color=VesselTransfer.ColorOf(batch);
        float opacity=PanLiquidFilmPolicy.Opacity(batch);
        if(fond>0)opacity=Mathf.Max(opacity,.20f+.26f*fond);
        EggVisual.Paint(material,color,savory?smooth:Mathf.Lerp(smooth,.98f,mobility),opacity);
        if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",FilmMask());
        else if(material.HasProperty("_MainTex"))material.SetTexture("_MainTex",FilmMask());
        vertices.Clear();uv.Clear();indices.Clear();
        float sy=Mathf.Max(.001f,Mathf.Abs(pan.transform.lossyScale.y));
        float sxz=Mathf.Abs(pan.transform.lossyScale.x*pan.transform.lossyScale.z);
        float cap=pan.maxLiquidLevel;
        float time=Time.time;filmCenter=center;filmPhase=time;filmMobility=savory?mobility*.14f:mobility;
        void Add(Vector2 p,float fraction)
        {
            vertices.Add(new Vector3(p.x,0f,p.y));
            // Store radial fraction in V temporarily; renderer uses no
            // texture for this layer. Geometry depth profile is integrated.
            uv.Add(new Vector2(0,fraction));
        }
        Add(center,0f);
        for(int ring=1;ring<=FilmRings;ring++)
        {
            float f=ring/(float)FilmRings;
            for(int j=0;j<Segments;j++)
            {
                float a=j*Mathf.PI*2f/Segments;
                // Organic, low-amplitude contact line; never outside the
                // real region radius or the pan. All rings share a boundary.
                float shape=FilmShape(a,time);
                Vector2 p=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(filmRadius*f*shape);
                if(p.magnitude>.477f)p=p.normalized*.477f;
                Add(p,f);
            }
        }
        for(int j=0;j<Segments;j++){indices.Add(0);indices.Add(1+(j+1)%Segments);indices.Add(1+j);}
        for(int ring=1;ring<FilmRings;ring++)for(int j=0;j<Segments;j++)
        {
            int a=1+(ring-1)*Segments+j,b=1+(ring-1)*Segments+(j+1)%Segments,c=a+Segments,d=b+Segments;
            indices.Add(a);indices.Add(b);indices.Add(c);indices.Add(b);indices.Add(d);indices.Add(c);
        }
        // Integrate projected area with linear contact-line depth weights;
        // depth is actual composition volume / area rather than a fixed
        // 2mm min-height disc. All triangles stay within the physical region.
        float weightedArea=0;
        for(int i=0;i<indices.Count;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            Vector3 ab=vertices[b]-vertices[a],ac=vertices[c]-vertices[a];
            float area=Mathf.Abs(ab.x*ac.z-ab.z*ac.x)*.5f*sxz;
            weightedArea+=area*(PanLiquidFilmPolicy.Profile(uv[a].y)+PanLiquidFilmPolicy.Profile(uv[b].y)+PanLiquidFilmPolicy.Profile(uv[c].y))/3f;
        }
        float depth=PanLiquidFilmPolicy.DepthMeters(PanLiquidFilmPolicy.LitersEquivalent(batch),weightedArea,cap);
        VisibleFilmDepthMeters=depth;
        for(int i=0;i<vertices.Count;i++)
        {
            Vector3 p=vertices[i];float f=uv[i].y,profile=PanLiquidFilmPolicy.Profile(f);
            float native=pan.LocalWaterDepth(p.x,p.z)+pan.LocalFatDepth(p.x,p.z);
            // Tiny normal-producing ripples, not inflated spheres; the
            // profile fades into the actual local native layer at the edge.
            float ripple=Mathf.Min(.00018f,depth*.10f)*mobility*profile*Mathf.Sin(f*21f-time*6f);
            if(savory)ripple*=.14f;
            float h=Mathf.Max(.00004f,depth*profile+ripple);
            p.y=1f+Mathf.Min(cap,native+h)/sy;vertices[i]=p;
        }
        mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0,false);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
    }

    static float FilmShape(float angle,float time)=>.94f+.021f*Mathf.Sin(angle+.7f)+
        .023f*Mathf.Sin(3*angle+.9f)+.010f*Mathf.Sin(7*angle-1.6f)+.006f*Mathf.Sin(5*angle+time*2.7f);

    static Texture2D FilmMask()
    {
        if(filmEdgeMask)return filmEdgeMask;
        const int n=64;
        filmEdgeMask=new Texture2D(1,n,TextureFormat.RGBA32,false,true){
            name="Cooker film contact-line alpha",wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};
        var pixels=new Color32[n];
        for(int i=0;i<n;i++)pixels[i]=new Color32(255,255,255,(byte)Mathf.RoundToInt(255*PanLiquidFilmPolicy.EdgeOpacity(i/(float)(n-1))));
        filmEdgeMask.SetPixels32(pixels);filmEdgeMask.Apply(false,true);
        return filmEdgeMask;
    }
    void ClearFilmMask()
    {
        if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",null);
        else if(material.HasProperty("_MainTex"))material.SetTexture("_MainTex",null);
    }

    // Purely cosmetic landing height; acceptance/path tests retain their
    // original region surface. Sample the same shape/depth profile.
    public float FilmSurfaceY(Pan pan,Vector2 point)
    {
        float native=pan.LocalWaterDepth(point.x,point.y)+pan.LocalFatDepth(point.x,point.y);
        Vector2 delta=point-filmCenter;
        float a=Mathf.Atan2(delta.y,delta.x);
        float radius=filmRadius*FilmShape(a,filmPhase);
        float f=delta.magnitude/Mathf.Max(.000001f,radius);
        if(f>=1f)return pan.BottomY+Mathf.Min(pan.maxLiquidLevel,native);
        float profile=PanLiquidFilmPolicy.Profile(f);
        float ripple=Mathf.Min(.00018f,VisibleFilmDepthMeters*.10f)*filmMobility*profile*Mathf.Sin(f*21f-filmPhase*6f);
        return pan.BottomY+Mathf.Min(pan.maxLiquidLevel,native+Mathf.Max(.00004f,VisibleFilmDepthMeters*profile+ripple));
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
