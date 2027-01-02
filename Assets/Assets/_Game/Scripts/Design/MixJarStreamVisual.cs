using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Presentation only. The caller supplies the accepted mass from the same
// frame and the actual receiver surface. No particle collision can add food.
public sealed class MixJarStreamVisual : MonoBehaviour
{
    readonly List<Vector3> vertices=new(256),normals=new(256);
    readonly List<int> indices=new(768);
    GameObject stream;
    Mesh mesh;
    MeshRenderer streamRenderer;
    Material material;
    MixIngredient ingredient;
    bool powder;
    public bool Visible=>streamRenderer&&streamRenderer.enabled;
    public Mesh StreamMesh=>mesh;
    public void Configure(MixIngredient type)
    {
        ingredient=type;
        powder=type==MixIngredient.Flour||type==MixIngredient.Sugar;
        stream=new GameObject(type+" accepted transfer");
        // World-space geometry avoids distortion by the scaled held jar.
        mesh=new Mesh{name=type+" transfer mesh"};mesh.MarkDynamic();
        stream.AddComponent<MeshFilter>().sharedMesh=mesh;
        streamRenderer=stream.AddComponent<MeshRenderer>();
        Color color=MixingSupply.IngredientColor(type);
        if(type==MixIngredient.Flour)color=new Color(.94f,.90f,.83f);
        if(type==MixIngredient.Sugar)color=new Color(.99f,.98f,.95f);
        material=EggVisual.CreateMaterial(type+" transfer",color,powder?.26f:.71f);
        streamRenderer.sharedMaterial=material;
        streamRenderer.shadowCastingMode=ShadowCastingMode.Off;
        streamRenderer.receiveShadows=true;streamRenderer.enabled=false;
    }
    public void Hide(){if(streamRenderer)streamRenderer.enabled=false;}
    public void Show(Vector3 origin,Vector3 landing,float accepted,float nominal)
    {
        if(!streamRenderer||accepted<=0||nominal<=0||origin.y<=landing.y+.005f){Hide();return;}
        float strength=Mathf.Sqrt(Mathf.Clamp01(accepted/nominal));
        vertices.Clear();normals.Clear();indices.Clear();
        if(powder)Powder(origin,landing,strength);
        else Liquid(origin,landing,strength);
        mesh.Clear();mesh.SetVertices(vertices);mesh.SetNormals(normals);
        mesh.SetTriangles(indices,0,false);mesh.RecalculateBounds();
        streamRenderer.enabled=vertices.Count>0;
    }
    void Powder(Vector3 origin,Vector3 landing,float strength)
    {
        int count=Mathf.Max(1,Mathf.CeilToInt(38*strength));
        float life=Mathf.Sqrt(2*Mathf.Max(.006f,origin.y-landing.y)/9.81f);
        for(int i=0;i<count;i++)
        {
            // Fixed irrational offsets, no global RNG state. Particles
            // accelerate downward and gently spread into a powder cone.
            float f=Mathf.Repeat(i*.61803399f+Time.time/life,1f);
            float a=i*2.399963f+Time.time*.7f;
            float offset=(.0028f+.009f*f)*Mathf.Sqrt(Mathf.Repeat(i*.41731f,.99f))*strength;
            Vector3 p=Vector3.Lerp(origin,landing,f*f)+new Vector3(Mathf.Cos(a)*offset,0,Mathf.Sin(a)*offset);
            float r=(ingredient==MixIngredient.Sugar?.00165f:.00135f)*
                Mathf.Lerp(.65f,1.55f,Mathf.Repeat(i*.283f,.99f))*Mathf.Lerp(.6f,1f,strength);
            Octahedron(p,r,powder?1.18f:1.55f);
        }
    }
    void Liquid(Vector3 origin,Vector3 landing,float strength)
    {
        const int rings=11,sides=8;
        Vector3 tangent=(landing-origin).normalized;
        Vector3 side=Vector3.Cross(tangent,Vector3.forward).normalized;
        if(side.sqrMagnitude<.01f)side=Vector3.Cross(tangent,Vector3.right).normalized;
        Vector3 other=Vector3.Cross(tangent,side).normalized;
        float radius=ingredient==MixIngredient.Acid?.0032f:ingredient==MixIngredient.Yolk?.0055f:.0046f;
        for(int i=0;i<rings;i++)
        {
            float f=i/(float)(rings-1);
            Vector3 p=Vector3.Lerp(origin,landing,f);
            float r=radius*strength*Mathf.Lerp(1.05f,.58f,f)*
                (1f+.07f*Mathf.Sin(f*17f-Time.time*14f));
            for(int j=0;j<sides;j++)
            {
                float a=j*Mathf.PI*2f/sides;
                Vector3 n=side*Mathf.Cos(a)+other*Mathf.Sin(a);
                vertices.Add(p+n*r);normals.Add(n);
            }
        }
        for(int i=0;i<rings-1;i++)
        for(int j=0;j<sides;j++)
        {
            int a=i*sides+j,b=i*sides+(j+1)%sides,c=a+sides,d=b+sides;
            indices.Add(a);indices.Add(b);indices.Add(c);indices.Add(b);indices.Add(d);indices.Add(c);
        }
        // A handful of small trailing beads, still only during a frame
        // in which the source physically transferred accepted mass.
        for(int i=0;i<5;i++)
        {
            float f=Mathf.Repeat(i*.41f+Time.time*4f,1f);
            float a=i*2.39996f+Time.time;
            Vector3 p=Vector3.Lerp(origin,landing,f)+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*
                (.004f*f*strength);
            Octahedron(p,.0013f*strength,1.45f);
        }
    }
    void Octahedron(Vector3 center,float radius,float height)
    {
        int k=vertices.Count;
        vertices.Add(center+Vector3.up*radius*height);normals.Add(Vector3.up);
        vertices.Add(center+Vector3.down*radius*height);normals.Add(Vector3.down);
        vertices.Add(center+Vector3.right*radius);normals.Add(Vector3.right);
        vertices.Add(center+Vector3.forward*radius);normals.Add(Vector3.forward);
        vertices.Add(center+Vector3.left*radius);normals.Add(Vector3.left);
        vertices.Add(center+Vector3.back*radius);normals.Add(Vector3.back);
        for(int j=0;j<4;j++)
        {
            int a=k+2+j,b=k+2+(j+1)%4;
            indices.Add(k);indices.Add(b);indices.Add(a);
            indices.Add(k+1);indices.Add(a);indices.Add(b);
        }
    }
    void OnDisable()=>Hide();
    void OnDestroy()
    {
        if(stream)Destroy(stream);
        if(mesh)Destroy(mesh);
        if(material)Destroy(material);
    }
}
