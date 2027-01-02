using System.Collections.Generic;
using UnityEngine;

// The original cube renderer and collider still define contact and cutting.
// The art mesh is rebuilt once for a newly cut piece and owns no physics.
[RequireComponent(typeof(FoodState))]
public class FoodVisual : MonoBehaviour
{
    FoodState food;
    Mesh mesh;
    MeshRenderer art;
    MaterialPropertyBlock block;
    readonly Color[] previous = new Color[6];
    readonly float[] previousSmoothness = new float[6];
    readonly Color[] previousFat = new Color[6];
    readonly float[] previousFatSmoothness = new float[6];
    readonly float[] previousFatRemaining = new float[6];
    bool first = true;

    void Start()
    {
        food = GetComponent<FoodState>();
        if (food.data == null) return;
        bool meat = food.data.protein > .1f && food.data.starch < .05f;
        bool wholePotato = !food.data.canMelt && !meat && !System.Array.Exists(food.isCut, side => side);
        float bevel = food.data.canMelt ? .065f : meat ? .16f : wholePotato ? .24f : .085f;
        mesh = FoodArtMesh.Build(food, bevel, meat);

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
        if (art != null) Paint();
    }

    void Paint()
    {
        var d = food.data;
        bool meat = d.protein > .1f && d.starch < .05f;
        // A red-to-rosy interior avoids the old purple mid-tones. Thermal
        // thresholds and the physical six-face state remain precisely unchanged.
        Color raw = meat ? new Color(.64f,.16f,.18f) : d.raw;
        Color mid = meat ? new Color(.79f,.36f,.32f) : d.mid;
        Color cooked = meat ? new Color(.57f,.40f,.32f) : d.cooked;
        Color golden = meat ? new Color(.53f,.27f,.11f) :
            d.canMelt ? d.golden : new Color(.96f,.66f,.21f);
        Color browned = meat ? new Color(.25f,.105f,.045f) : new Color(.43f,.23f,.08f);
        float k = food.DonenessCore;
        bool renderFat = meat && food.HasRenderableFat;
        float remainingFat = renderFat ? Mathf.Clamp01(food.RemainingFatFraction) : 0f;
        Color inner = k < d.midTemp
            ? Color.Lerp(raw, mid, Mathf.InverseLerp(30, d.midTemp, k))
            : Color.Lerp(mid, cooked, Mathf.InverseLerp(d.midTemp, d.doneTemp, k));

        for (int i = 0; i < 6; i++)
        {
            Color faceRaw = !meat && !d.canMelt && !food.isCut[i] ? new Color(.78f,.60f,.36f) : raw;
            Color baseColor = Color.Lerp(faceRaw, cooked, Mathf.InverseLerp(40,80,food.DonenessSurface(i)));
            Color start = food.isCut[i] ? inner : baseColor;
            start = Color.Lerp(start, cooked, food.surface[i]);
            float b = food.browning[i];
            Color color = b < .5f ? Color.Lerp(start,golden,b/.5f) :
                b < 1 ? Color.Lerp(golden,browned,(b-.5f)/.5f) :
                Color.Lerp(browned, new Color(.055f,.036f,.024f), Mathf.InverseLerp(1,1.65f,b));
            float smoothness = Mathf.Lerp(.25f,.49f, Mathf.Clamp01(food.moisture[i]));
            // Fat has its own persistent thermal appearance, independent of lean doneness.
            // Cooked fat looks glossy and lightly translucent, while the actual lost mass
            // narrows the cap through its original-volume mask rather than darkening the meat.
            float fatHeat = Mathf.InverseLerp(30, 82, food.isCut[i] ? k : food.DonenessSurface(i));
            Color fatColor = Color.Lerp(new Color(.96f,.90f,.76f), new Color(.88f,.64f,.29f), fatHeat);
            fatColor = Color.Lerp(fatColor, new Color(.57f,.30f,.11f), Mathf.InverseLerp(.25f,.85f,b));
            fatColor = Color.Lerp(fatColor, new Color(.25f,.105f,.035f), Mathf.InverseLerp(.85f,1.65f,b));
            float fatSmoothness = Mathf.Lerp(.38f,.76f,fatHeat) - .23f*Mathf.InverseLerp(.65f,1.65f,b);
            bool fatChanged = meat && (Mathf.Abs(previousFatRemaining[i]-remainingFat) > .001f ||
                (fatColor-previousFat[i]).maxColorComponent > .003f ||
                (previousFat[i]-fatColor).maxColorComponent > .003f ||
                Mathf.Abs(previousFatSmoothness[i]-fatSmoothness) > .005f);
            if (first || fatChanged || (color-previous[i]).maxColorComponent > .003f ||
                (previous[i]-color).maxColorComponent > .003f ||
                Mathf.Abs(previousSmoothness[i]-smoothness) > .005f)
            {
                block.Clear();
                block.SetColor("_BaseColor",color);
                block.SetFloat("_Smoothness",smoothness);
                if (meat)
                {
                    block.SetColor("_FatColor", fatColor);
                    block.SetFloat("_FatSmoothness", fatSmoothness);
                    block.SetFloat("_FatRemaining", remainingFat);
                    block.SetFloat("_FatEnabled", renderFat ? 1f : 0f);
                    block.SetVector("_FatMaskMin", food.FatMaskMin);
                    block.SetVector("_FatMaskSize", food.FatMaskSize);
                    previousFat[i] = fatColor;
                    previousFatRemaining[i] = remainingFat;
                    previousFatSmoothness[i] = fatSmoothness;
                }
                art.SetPropertyBlock(block,i);
                previous[i]=color;
                previousSmoothness[i]=smoothness;
            }
        }
        first=false;
    }

    void OnDestroy()
    {
        if(mesh != null) Destroy(mesh);
    }
}

// Six submeshes in FoodState.Sides order. Each face has UVs and tangent-space
// detail; flat newly exposed sides use a tighter bevel than intact food.
static class FoodArtMesh
{
    static readonly Vector3[] U = { Vector3.right,Vector3.right,Vector3.forward,Vector3.back,Vector3.right,Vector3.left };
    static readonly Vector3[] V = { Vector3.back,Vector3.forward,Vector3.up,Vector3.up,Vector3.up,Vector3.up };
    static readonly float[] Grid = { -.5f,-.48f,-.43f,-.34f,-.17f,0,.17f,.34f,.43f,.48f,.5f };

    public static Mesh Build(FoodState state, float bevel, bool meat)
    {
        int n=Grid.Length;
        var verts=new List<Vector3>(6*n*n);
        var normals=new List<Vector3>(6*n*n);
        var uv=new List<Vector2>(6*n*n);
        var faces=new List<int>[6];
        // Six directional bevel widths: +X,-X,+Y,-Y,+Z,-Z.
        float Radius(int side) => state.isCut[side] ? .025f : bevel;
        float rx1=Radius(3),rx0=Radius(2),ry1=Radius(0),ry0=Radius(1),rz1=Radius(4),rz0=Radius(5);
        Vector3 size=state.transform.localScale;
        for(int face=0; face<6; face++)
        {
            Vector3 normal=FoodState.Sides[face];
            int begin=verts.Count;
            float uvW=Mathf.Max(.20f, Vector3.Scale(U[face],size).magnitude/.15f);
            float uvH=Mathf.Max(.20f, Vector3.Scale(V[face],size).magnitude/.15f);
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                Vector3 p=normal*.5f+U[face]*Grid[x]+V[face]*Grid[y];
                Vector3 core=new Vector3(
                    Mathf.Clamp(p.x,-.5f+rx0,.5f-rx1),
                    Mathf.Clamp(p.y,-.5f+ry0,.5f-ry1),
                    Mathf.Clamp(p.z,-.5f+rz0,.5f-rz1));
                Vector3 d=p-core;
                Vector3 r=new Vector3(d.x<0?rx0:rx1,d.y<0?ry0:ry1,d.z<0?rz0:rz1);
                Vector3 outward=new Vector3(d.x/r.x,d.y/r.y,d.z/r.z).normalized;
                Vector3 rounded=core+Vector3.Scale(outward,r);
                // Subtle organic taper on intact steak sides; a knife-cut
                // face remains flat. No change to dimensions used by gameplay.
                if (meat)
                {
                    if(!state.isCut[2]&&!state.isCut[3]) rounded.x*=.93f+.07f*Mathf.Cos(rounded.z*Mathf.PI);
                    if(!state.isCut[4]&&!state.isCut[5]) rounded.z*=.93f+.07f*Mathf.Cos(rounded.x*Mathf.PI);
                }
                verts.Add(rounded);
                normals.Add(outward.sqrMagnitude>.00001f?outward:normal);
                uv.Add(new Vector2((Grid[x]+.5f)*uvW,(Grid[y]+.5f)*uvH));
            }
            var tris=faces[face]=new List<int>((n-1)*(n-1)*6);
            for(int y=0;y<n-1;y++)
            for(int x=0;x<n-1;x++)
            {
                int a=begin+y*n+x,b=a+1,c=a+n,d=c+1;
                tris.Add(a);tris.Add(b);tris.Add(c);
                tris.Add(b);tris.Add(d);tris.Add(c);
            }
        }
        var mesh=new Mesh{name="Cooker rounded food"};
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);
        mesh.subMeshCount=6;
        for(int i=0;i<6;i++)mesh.SetTriangles(faces[i],i,false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}


