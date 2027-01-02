using System.Collections.Generic;
using UnityEngine;

// A smooth shared visual cylinder, matching the original primitive's radius
// and height exactly. Simulation depth/capacity/contact still use Pan values.
public static class PanLiquidArt
{
    static Mesh mesh;
    const int Segments=96;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        if(mesh) Object.Destroy(mesh);
        mesh=null;
    }

    public static void Apply(GameObject visual)
    {
        if(!mesh) mesh=Build();
        visual.GetComponent<MeshFilter>().sharedMesh=mesh;
    }

    static Mesh Build()
    {
        var v=new List<Vector3>(4*(Segments+1)+2);
        var n=new List<Vector3>(v.Capacity);
        var uv=new List<Vector2>(v.Capacity);
        var tris=new List<int>(Segments*12);
        // Keep the side normals separate from the two planar surfaces.
        for(int i=0;i<=Segments;i++)
        {
            float a=i*2f*Mathf.PI/Segments;
            float x=.5f*Mathf.Cos(a),z=.5f*Mathf.Sin(a);
            var radial=new Vector3(x,0,z).normalized;
            v.Add(new Vector3(x,-1,z));n.Add(radial);uv.Add(new Vector2((float)i/Segments,0));
            v.Add(new Vector3(x, 1,z));n.Add(radial);uv.Add(new Vector2((float)i/Segments,1));
            if(i<Segments)
            {
                int k=i*2;
                tris.Add(k);tris.Add(k+1);tris.Add(k+2);
                tris.Add(k+1);tris.Add(k+3);tris.Add(k+2);
            }
        }
        void Disk(float y,bool top)
        {
            int center=v.Count;
            Vector3 normal=top?Vector3.up:Vector3.down;
            v.Add(new Vector3(0,y,0));n.Add(normal);uv.Add(new Vector2(.5f,.5f));
            for(int i=0;i<=Segments;i++)
            {
                float a=i*2f*Mathf.PI/Segments;
                float x=.5f*Mathf.Cos(a),z=.5f*Mathf.Sin(a);
                v.Add(new Vector3(x,y,z));n.Add(normal);uv.Add(new Vector2(x+.5f,z+.5f));
                if(i==Segments)continue;
                tris.Add(center);tris.Add(center+(top?i+2:i+1));tris.Add(center+(top?i+1:i+2));
            }
        }
        Disk(1,true);Disk(-1,false);
        var result=new Mesh{name="Cooker smooth liquid layer"};
        result.SetVertices(v);result.SetNormals(n);result.SetUVs(0,uv);result.SetTriangles(tris,0);
        result.RecalculateBounds();result.RecalculateTangents();
        return result;
    }
}
