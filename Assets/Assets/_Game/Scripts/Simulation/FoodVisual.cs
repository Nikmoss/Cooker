using System.Collections.Generic;
using UnityEngine;

// The original cube renderer and collider define thermal contact and cutting.
// Only the presentation mesh changes. It owns no colliders and no food mass.
[RequireComponent(typeof(FoodState))]
public class FoodVisual : MonoBehaviour
{
    FoodState food;
    Mesh mesh;
    MeshRenderer art;
    MaterialPropertyBlock block;
    readonly Color[] previous = new Color[6];
    readonly Color[] previousFat = new Color[6];
    readonly float[] previousSmoothness = new float[6];
    readonly float[] previousFatSmoothness = new float[6];
    readonly float[] previousBand = new float[6];
    readonly float[] previousBrowning = new float[6];
    readonly float[] previousOilFilm = new float[6];
    readonly float[] previousCoatingSet = new float[6];
    int previousCoatingRevision=-1;
    float previousFatRemaining = -1f;
    Vector3 previousDimensions;
    float nextPaint;
    bool first = true;

    void Start()
    {
        food = GetComponent<FoodState>();
        if (food.data == null) return;
        mesh = FoodArtMesh.Build(food, .065f, food.data.Appearance);

        var go = new GameObject("Cooker Food Art");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        art = go.AddComponent<MeshRenderer>();
        var mat = KitchenPropsArt.FoodMaterial(food.data);
        art.sharedMaterials = new[] { mat,mat,mat,mat,mat,mat };
        GetComponent<Renderer>().enabled = false;
        block = new MaterialPropertyBlock();
        Paint();
    }

    void Update()
    {
        // Material state changes much more slowly than a rendered frame.
        // Throttle uploads, especially when 16 individual fries are cooking.
        if (art != null && Time.unscaledTime >= nextPaint)
        {
            nextPaint = Time.unscaledTime + .075f;
            Paint();
        }
    }

    static Color MeatInterior(float temp)
    {
        Color raw = new Color(.55f,.115f,.15f);
        Color rare = new Color(.66f,.195f,.215f);
        Color pink = new Color(.68f,.24f,.255f);
        Color medium = new Color(.66f,.40f,.35f);
        Color gray = new Color(.53f,.39f,.32f);
        if (temp<48) return Color.Lerp(raw,rare,Mathf.InverseLerp(30,48,temp));
        if (temp<58) return Color.Lerp(rare,pink,Mathf.InverseLerp(48,58,temp));
        if (temp<65) return Color.Lerp(pink,medium,Mathf.InverseLerp(58,65,temp));
        return Color.Lerp(medium,gray,Mathf.InverseLerp(65,75,temp));
    }

    static Color IngredientDoneness(IngredientData d, float temp)
    {
        if (temp < d.midTemp)
            return Color.Lerp(d.raw, d.mid, Mathf.InverseLerp(30f, d.midTemp, temp));
        return Color.Lerp(d.mid, d.cooked, Mathf.InverseLerp(d.midTemp, d.doneTemp, temp));
    }

    static float ShaderFoodKind(FoodAppearance appearance)
    {
        switch (appearance)
        {
            case FoodAppearance.Steak: return 0f;
            case FoodAppearance.Potato: return 1f;
            case FoodAppearance.ChickenBreast: return 2f;
            case FoodAppearance.Salmon: return 3f;
            case FoodAppearance.Carrot: return 4f;
            case FoodAppearance.Onion: return 5f;
            default: return 1f;
        }
    }

    static bool ColorChanged(Color a,Color b) =>
        (a-b).maxColorComponent > .003f || (b-a).maxColorComponent > .003f;

    void Paint()
    {
        var d = food.data;
        FoodAppearance appearance = d.Appearance;
        bool meat = appearance == FoodAppearance.Steak;
        bool potato = appearance == FoodAppearance.Potato;
        bool organic = !d.canMelt;
        bool additional = organic && !meat && !potato;
        float core = food.DonenessCore;
        bool renderFat = meat && food.HasRenderableFat;
        float remainingFat = renderFat ? Mathf.Clamp01(food.RemainingFatFraction) : 0f;
        Vector3 dimensions=food.transform.lossyScale;
        var coating=food.GetComponent<BreadingCoating>();
        var arbitrary=food.GetComponent<SurfaceMixtureCoating>();
        int coatingRevision=(coating?coating.Revision:0)+(arbitrary?arbitrary.Revision:0);
        Vector4 bandA = new Vector4(food.GrayBandDepth(0),food.GrayBandDepth(1),food.GrayBandDepth(2),food.GrayBandDepth(3));
        Vector4 bandB = new Vector4(food.GrayBandDepth(4),food.GrayBandDepth(5),0,0);
        Vector4 crustA=new Vector4(food.browning[0],food.browning[1],food.browning[2],food.browning[3]);
        Vector4 crustB=new Vector4(food.browning[4],food.browning[5],0,0);
        bool globalChanged = first || (dimensions-previousDimensions).sqrMagnitude > .00000016f ||
                             Mathf.Abs(previousFatRemaining-remainingFat)>.001f ||
                             previousCoatingRevision!=coatingRevision;
        if (organic)
            for(int i=0;i<6;i++)
                globalChanged |= Mathf.Abs(previousBand[i]-food.GrayBandDepth(i))>.00012f ||
                                 Mathf.Abs(previousBrowning[i]-food.browning[i])>.015f;

        Color raw=meat?MeatInterior(20):potato?new Color(.97f,.92f,.78f):d.raw;
        Color cooked=meat?new Color(.56f,.40f,.32f):potato?new Color(.96f,.86f,.57f):d.cooked;
        Color inner=meat?MeatInterior(core):additional?IngredientDoneness(d,core):
            Color.Lerp(raw,cooked,Mathf.InverseLerp(40,95,core));

        for(int i=0;i<6;i++)
        {
            float peak=food.DonenessSurface(i);
            float b=food.browning[i];
            float adjacent=0f;
            for(int j=0;j<6;j++)if(j!=i && j!=(i^1))adjacent=Mathf.Max(adjacent,food.browning[j]);
            // Side faces that have not directly touched the pan still warm
            // from the hot interior and adjacent seared faces. Show denatured
            // lean flesh there, but do not grant any extra gameplay crust.
            float appearancePeak=meat && !food.isCut[i] ?
                Mathf.Max(peak,core+9f*Mathf.Clamp01(adjacent)):peak;
            Color surface=additional?IngredientDoneness(d,appearancePeak):
                Color.Lerp(raw,cooked,Mathf.InverseLerp(meat?40:50,meat?70:95,appearancePeak));
            Color color=food.isCut[i]?inner:surface;
            color=Color.Lerp(color,cooked,Mathf.Clamp01(food.surface[i]));
            float smoothness=Mathf.Lerp(meat?.33f:.20f,meat?.56f:.43f,Mathf.Clamp01(food.moisture[i]));
            if(!organic)
            {
                color=b<.5f?Color.Lerp(color,d.golden,b/.5f):
                    b<1?Color.Lerp(d.golden,d.browned,(b-.5f)/.5f):
                    Color.Lerp(d.browned,new Color(.055f,.036f,.024f),Mathf.InverseLerp(1,1.65f,b));
            }
            float fatHeat=Mathf.Max(Mathf.InverseLerp(30,82,food.isCut[i]?Mathf.Max(core,peak):appearancePeak),
                renderFat?(1f-remainingFat)*.90f:0f);
            Color fatColor=Color.Lerp(new Color(.96f,.90f,.76f),new Color(.75f,.53f,.31f),fatHeat);
            fatColor=Color.Lerp(fatColor,new Color(.57f,.30f,.11f),Mathf.InverseLerp(.25f,.85f,b));
            fatColor=Color.Lerp(fatColor,new Color(.25f,.105f,.035f),Mathf.InverseLerp(.85f,1.65f,b));
            float fatSmoothness=Mathf.Lerp(.38f,.76f,fatHeat)-.23f*Mathf.InverseLerp(.65f,1.65f,b);
            float film=food.VisualOilFilm(i);
            float set=coating?Mathf.InverseLerp(51f,86f,peak):0f;
            bool faceChanged=ColorChanged(color,previous[i]) || Mathf.Abs(previousSmoothness[i]-smoothness)>.005f ||
                Mathf.Abs(previousCoatingSet[i]-set)>.01f ||
                Mathf.Abs(previousOilFilm[i]-film)>.015f ||
                (meat && (ColorChanged(fatColor,previousFat[i]) ||
                Mathf.Abs(previousFatSmoothness[i]-fatSmoothness)>.005f));
            if(!globalChanged && !faceChanged)continue;

            block.Clear();
            block.SetColor("_BaseColor",color);
            block.SetFloat("_Smoothness",smoothness);
            if(organic)
            {
                block.SetFloat("_FoodKind",ShaderFoodKind(appearance));
                block.SetFloat("_FaceCut",food.isCut[i]?1f:0f);
                block.SetFloat("_FaceIndex",i);
                block.SetFloat("_Browning",b);
                block.SetFloat("_OilSheen",film);
                block.SetVector("_Breading",coating?new Vector4(
                    coating.VisualFlour(i),coating.VisualWash(i),
                    coating.Coverage(BreadingStage.Crumbs,i),set):Vector4.zero);
                block.SetFloat("_BatterCoverage",coating?coating.Coverage(BreadingStage.Batter,i):0f);
                block.SetFloat("_MixtureCoat",arbitrary?arbitrary.Coverage(dimensions,i):0f);
                block.SetColor("_MixtureColor",arbitrary?arbitrary.Color(i):Color.white);
                block.SetFloat("_MixtureWetness",arbitrary?arbitrary.Wetness(i):0f);
                block.SetFloat("_DoubleCoat",coating?Mathf.Max(
                    coating.Model.LayerCoverage(BreadingStage.Flour,food.transform.lossyScale,i,2),
                    coating.Model.LayerCoverage(BreadingStage.Wash,food.transform.lossyScale,i,2)):0f);
                block.SetVector("_BandDepthA",bandA);
                block.SetVector("_BandDepthB",bandB);
                block.SetVector("_CrustA",crustA);
                block.SetVector("_CrustB",crustB);
                block.SetVector("_Dimensions",new Vector4(dimensions.x,dimensions.y,dimensions.z,0));
                block.SetColor("_SkinColor",additional ?
                    Color.Lerp(d.skin, Color.Lerp(d.skin,d.browned,.55f), Mathf.InverseLerp(60,150,peak)) :
                    Color.Lerp(new Color(.66f,.49f,.335f),new Color(.51f,.35f,.21f),Mathf.InverseLerp(50,130,peak)));
                block.SetColor("_GoldenColor",d.golden);
                block.SetColor("_BrownedColor",d.browned);
                block.SetColor("_FatColor",fatColor);
                block.SetFloat("_FatSmoothness",fatSmoothness);
                block.SetFloat("_FatRemaining",remainingFat);
                block.SetFloat("_FatEnabled",renderFat?1f:0f);
                block.SetVector("_FatMaskMin",food.FatMaskMin);
                block.SetVector("_FatMaskSize",food.FatMaskSize);
            }
            art.SetPropertyBlock(block,i);
            previous[i]=color;
            previousSmoothness[i]=smoothness;
            previousFat[i]=fatColor;
            previousFatSmoothness[i]=fatSmoothness;
            previousOilFilm[i]=film;
            previousCoatingSet[i]=set;
        }
        if(globalChanged)
        {
            for(int i=0;i<6;i++) { previousBand[i]=food.GrayBandDepth(i);previousBrowning[i]=food.browning[i]; }
            previousDimensions=dimensions;
            previousCoatingRevision=coatingRevision;
            previousFatRemaining=remainingFat;
        }
        first=false;
    }

    void OnDestroy()
    {
        if(mesh != null) Destroy(mesh);
    }
}

// Six submeshes in FoodState.Sides order. The original organic volume is
// intersected with each piece's axis-aligned local bounds, so every cut
// reveals the same potato skin / steak marbling rather than fresh rounded cubes.
static class FoodArtMesh
{
    static readonly Vector3[] U={Vector3.right,Vector3.right,Vector3.forward,Vector3.back,Vector3.right,Vector3.left};
    static readonly Vector3[] V={Vector3.back,Vector3.forward,Vector3.up,Vector3.up,Vector3.up,Vector3.up};
    const int GridSize=17;
    static float Square(float x)=>x*x;
    static float Fourth(float x)=>Square(Square(x));

    // Superelliptic anatomical silhouette with a slightly uneven edge, a
    // flattened broad steak surface or a more ovoid, irregular russet potato.
    static float Metric(Vector3 q,FoodAppearance appearance)
    {
        Vector3 p=q*2f-Vector3.one;
        float x=p.x,y=p.y,z=p.z;
        if(appearance==FoodAppearance.Steak)
        {
            float taper=.10f*Mathf.Clamp01((x+.2f)/1.2f)+.022f*(.5f+.5f*Mathf.Sin(3.7f*x-.8f));
            float width=.945f-taper;
            // Keep the fat-cap side near its original +Z location, while the
            // lean edge tapers toward one end like a cut strip steak.
            float center=.976f-width+.025f*Mathf.Sin(3.2f*x+.45f)+.014f*Mathf.Sin(8.1f*x+1.4f);
            z=(z-center)/width;
            x=(x+.018f*Mathf.Sin(z*4.2f))/.985f;
            float height=.985f-.043f*(.5f+.5f*Mathf.Sin(5f*x+3f*z));
            y=(y-.018f*Mathf.Sin(7f*x-3f*z))/height;
            float outline=Fourth(x)+Fourth(z)+.1f*Square(x*z);
            float y4=Fourth(y);
            return outline*outline+y4*y4*y4;
        }
        if (appearance==FoodAppearance.ChickenBreast)
        {
            // Boneless breast: broader lobe at one end, rounded tail at the other.
            float t=Mathf.Clamp01((x+1f)*.5f);
            float width=Mathf.Lerp(.51f,.97f,Mathf.SmoothStep(0f,1f,t));
            float height=Mathf.Lerp(.62f,.98f,t);
            float lobe=(z-.075f*Mathf.Sin(x*3.1f))/width;
            float yy=(y+.035f*(1f-t))/height;
            return Fourth(x/.99f)+Fourth(lobe)+Fourth(yy);
        }
        if (appearance==FoodAppearance.Salmon)
        {
            // Skinless fillet with a slight trapezoidal taper and soft rolled edges.
            float width=.97f-.21f*Mathf.Clamp01((x+1f)*.5f);
            float zz=(z-.035f*x)/width;
            float yy=y/(.96f-.075f*Mathf.Clamp01((x+1f)*.5f));
            return Fourth(x/.985f)+Fourth(zz)+Fourth(yy);
        }
        if (appearance==FoodAppearance.Carrot)
        {
            // A tapered elongated root, with the original thick and thin ends.
            float t=Mathf.Clamp01((1f-x)*.5f);
            float r=.25f+.70f*t;
            float yy=(y-.035f*Mathf.Sin(x*3.0f))/r;
            float zz=(z-.035f*Mathf.Sin(x*4.4f))/r;
            return Square(yy)+Square(zz)+Mathf.Pow(Mathf.Abs(x)/.99f,10f);
        }
        if (appearance==FoodAppearance.Onion)
        {
            // Slightly flattened bulb with gentle natural longitudinal lobes.
            float yy=y/.96f;
            float r=.96f-.10f*Mathf.Pow(Mathf.Abs(yy),2f);
            float lobe=1f+.027f*Mathf.Cos(Mathf.Atan2(z,x)*6f+yy);
            return (Square(x)+Square(z))/Square(r*lobe)+Mathf.Pow(Mathf.Abs(yy),2.45f);
        }
        x=(x-.042f*Mathf.Sin(3f*z+.5f)) / (.875f+.042f*Mathf.Cos(3f*z));
        z/= .986f;
        y=(y-.028f*Mathf.Sin(4.6f*x+3f*z))/.955f;
        float ellipsoid=Square(x)+Square(y)+Square(z);
        float box=Fourth(x)+Fourth(y)+Fourth(z);
        float lumps=.041f*Mathf.Sin(9f*x+4f*z)*Mathf.Sin(7f*y-3f*z);
        return .34f*ellipsoid+.66f*box+lumps;
    }

    static Vector3 Original(Vector3 p,Vector3 min,Vector3 size)=>
        min+Vector3.Scale(p+Vector3.one*.5f,size);
    static Vector3 ImplicitNormal(Vector3 q,Vector3 range,FoodAppearance appearance)
    {
        const float h=.0012f;
        float x=Metric(q+Vector3.right*h,appearance)-Metric(q-Vector3.right*h,appearance);
        float y=Metric(q+Vector3.up*h,appearance)-Metric(q-Vector3.up*h,appearance);
        float z=Metric(q+Vector3.forward*h,appearance)-Metric(q-Vector3.forward*h,appearance);
        return Vector3.Scale(new Vector3(x,y,z),range).normalized;
    }

    public static Mesh Build(FoodState state,float bevel,FoodAppearance appearance)
    {
        int n=GridSize;
        var verts=new List<Vector3>(6*n*n);
        var normals=new List<Vector3>(6*n*n);
        var uv=new List<Vector2>(6*n*n);
        var info=new List<Vector2>(6*n*n);
        var faces=new List<int>[6];
        Vector3 min=state.FatMaskMin,range=state.FatMaskSize;
        Vector3 scale=state.transform.localScale;
        Vector3 originalScale=new Vector3(scale.x/Mathf.Max(.0001f,range.x),
            scale.y/Mathf.Max(.0001f,range.y),scale.z/Mathf.Max(.0001f,range.z));
        // Choose a point inside the original volume and the current piece.
        // The clipped surface is sampled by rays, not by rescaling the old mesh.
        Vector3 anchor=Vector3.zero;
        if(Metric(Original(anchor,min,range),appearance)>=.96f)
        {
            for(int axis=0;axis<3;axis++)
                anchor[axis]=Mathf.Clamp((.5f-min[axis])/Mathf.Max(.0001f,range[axis])-.5f,-.485f,.485f);
        }
        // The gameplay proxy can create a corner sliver wholly outside the
        // rounded art silhouette. Keep that real gameplay ingredient visible,
        // using a small beveled piece rather than creating an invisible item.
        bool organic=!state.data.canMelt && Metric(Original(anchor,min,range),appearance)<.999f;
        float Radius(int side)=>state.isCut[side]?.018f:bevel;
        float rx1=Radius(3),rx0=Radius(2),ry1=Radius(0),ry0=Radius(1),rz1=Radius(4),rz0=Radius(5);

        for(int face=0;face<6;face++)
        {
            Vector3 normal=FoodState.Sides[face];
            int begin=verts.Count;
            float uvW=Mathf.Max(.15f,Vector3.Scale(U[face],originalScale).magnitude/.11f);
            float uvH=Mathf.Max(.15f,Vector3.Scale(V[face],originalScale).magnitude/.11f);
            for(int iy=0;iy<n;iy++)
            for(int ix=0;ix<n;ix++)
            {
                // Bias samples toward the perimeter, to preserve narrow crust
                // borders and potato edges even on small sliced pieces.
                float gx=-.5f*Mathf.Cos(Mathf.PI*ix/(n-1));
                float gy=-.5f*Mathf.Cos(Mathf.PI*iy/(n-1));
                Vector3 p=normal*.5f+U[face]*gx+V[face]*gy;
                Vector3 v=p,outward=normal;
                float exterior=state.isCut[face]?0f:1f;

                if(organic)
                {
                    if(Metric(Original(p,min,range),appearance)>1f)
                    {
                        float lo=0f,hi=1f;
                        for(int j=0;j<13;j++)
                        {
                            float mid=(lo+hi)*.5f;
                            if(Metric(Original(Vector3.Lerp(anchor,p,mid),min,range),appearance)<=1f)lo=mid;
                            else hi=mid;
                        }
                        v=Vector3.Lerp(anchor,p,lo);
                        outward=ImplicitNormal(Original(v,min,range),range,appearance);
                        exterior=1f;
                    }
                }
                else
                {
                    // Butter keeps its old, easily recognized beveled block.
                    Vector3 core=new Vector3(Mathf.Clamp(p.x,-.5f+rx0,.5f-rx1),
                        Mathf.Clamp(p.y,-.5f+ry0,.5f-ry1),Mathf.Clamp(p.z,-.5f+rz0,.5f-rz1));
                    Vector3 d=p-core;
                    Vector3 r=new Vector3(d.x<0?rx0:rx1,d.y<0?ry0:ry1,d.z<0?rz0:rz1);
                    outward=new Vector3(d.x/r.x,d.y/r.y,d.z/r.z).normalized;
                    v=core+Vector3.Scale(outward,r);
                }
                Vector3 q=Original(v,min,range)-Vector3.one*.5f;
                verts.Add(v);
                normals.Add(outward.sqrMagnitude>.00001f?outward:normal);
                uv.Add(new Vector2((Vector3.Dot(q,U[face])+.5f)*uvW,
                                   (Vector3.Dot(q,V[face])+.5f)*uvH));
                info.Add(new Vector2(exterior,0f));
            }
            var tris=faces[face]=new List<int>((n-1)*(n-1)*6);
            void Triangle(int a,int b,int c)
            {
                if(Vector3.Cross(verts[b]-verts[a],verts[c]-verts[a]).sqrMagnitude<1e-13f)return;
                tris.Add(a);tris.Add(b);tris.Add(c);
            }
            for(int y=0;y<n-1;y++)
            for(int x=0;x<n-1;x++)
            {
                int a=begin+y*n+x,b=a+1,c=a+n,d=c+1;
                Triangle(a,b,c);Triangle(b,d,c);
            }
        }
        var mesh=new Mesh{name="Cooker organic sliced food"};
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);
        mesh.SetUVs(1,info);
        mesh.subMeshCount=6;
        for(int i=0;i<6;i++)mesh.SetTriangles(faces[i],i,false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}
