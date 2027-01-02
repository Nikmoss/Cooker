using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One collider-free, bounded film mesh for genuine deposited fond/residue.
// No new flavor or mass; mesh is rebuilt only on actual ledger revision.
[RequireComponent(typeof(Pan))]
public sealed class PanFondArt : MonoBehaviour
{
    Pan pan;
    GameObject artwork;
    Mesh mesh;
    Material material;
    MeshRenderer renderer;
    readonly List<Vector3> vertices=new(24*10);
    readonly List<int> indices=new(24*27);
    int revision=-1;
    float next;
    void Awake()
    {
        pan=GetComponent<Pan>();
        artwork=new GameObject("Real fond contact patches");artwork.transform.SetParent(transform,false);
        mesh=new Mesh{name="Cooker fond deposits"};mesh.MarkDynamic();
        artwork.AddComponent<MeshFilter>().sharedMesh=mesh;
        renderer=artwork.AddComponent<MeshRenderer>();
        material=EggVisual.CreateMaterial("Cooker browned fond",new Color(.23f,.115f,.047f),.31f);
        renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;renderer.enabled=false;
    }
    void LateUpdate()
    {
        if(!pan||!CookerGameFlow.IsFreeCooking)return;
        var state=pan.FlavorState;
        if(state.Revision==revision||Time.unscaledTime<next)return;
        revision=state.Revision;next=Time.unscaledTime+.08f;
        vertices.Clear();indices.Clear();
        float y=1f+.00018f/Mathf.Max(.001f,pan.transform.lossyScale.y);
        for(int p=0;p<state.FondCount;p++)
        {
            if(!state.TryGetFondPatch(p,out Vector2 center,out float radius,out _))continue;
            int k=vertices.Count;vertices.Add(new Vector3(center.x,y,center.y));
            const int n=9;
            for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2/n;
                float r=radius*(.86f+.12f*Mathf.Sin(3*a+p*1.77f)+.03f*Mathf.Sin(5*a+.6f));
                Vector2 v=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                if(v.sqrMagnitude>.477f*.477f)v=v.normalized*.477f;
                vertices.Add(new Vector3(v.x,y,v.y));
            }
            for(int i=0;i<n;i++){indices.Add(k);indices.Add(k+1+(i+1)%n);indices.Add(k+1+i);}
        }
        mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetTriangles(indices,0,false);mesh.RecalculateNormals();mesh.RecalculateBounds();
        renderer.enabled=vertices.Count>0;
    }
    void OnDestroy(){if(artwork)Destroy(artwork);if(mesh)Destroy(mesh);if(material)Destroy(material);}
}
