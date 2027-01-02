using System.Collections.Generic;
using UnityEngine;

// Runtime visual mesh only. Keeps the base vertices/normals/tangents and
// all UVs/submeshes; no collider is assigned and no gameplay mass is changed.
public sealed class SteakCrustRelief
{
    readonly Mesh mesh;
    readonly Vector3[] baseVertices,baseNormals,vertices,normals,baseGeometric,geometric,delta,baseCross;
    readonly Vector4[] baseTangents,tangents;
    readonly int[] triangles,groupOf,nextMember;
    readonly List<int> groupHead=new List<int>();
    readonly List<SteakReliefMath.VertexSample> samples=new List<SteakReliefMath.VertexSample>();
    readonly float[] previousFaces=new float[6];
    Vector3 previousDimensions;
    bool hadUpdate,wasEnabled,hasRelief;
    public float MaxDisplacementMetres { get; private set; }
    public float AppliedFactor { get; private set; }
    public int VertexCount => baseVertices.Length;
    public int UpdateCount { get; private set; }

    public SteakCrustRelief(Mesh target,Vector3 originalMin,Vector3 originalSize)
    {
        mesh=target; baseVertices=mesh.vertices;baseNormals=mesh.normals;baseTangents=mesh.tangents;
        triangles=mesh.triangles;
        int n=baseVertices.Length;
        vertices=new Vector3[n];normals=new Vector3[n];tangents=new Vector4[n];
        baseGeometric=new Vector3[n];geometric=new Vector3[n];delta=new Vector3[n];
        baseCross=new Vector3[triangles.Length/3];groupOf=new int[n];nextMember=new int[n];
        // Mesh submeshes duplicate their edge vertices. Register common
        // positions (including adjacent quantization bins) and deform each
        // group once. Raw mode uses unmodified source positions exactly.
        var buckets=new Dictionary<(int,int,int),List<int>>();
        const float quant=100000f,epsilon2=.0000000004f;
        for(int i=0;i<n;i++)
        {
            Vector3 p=baseVertices[i];
            int x=Mathf.RoundToInt(p.x*quant),y=Mathf.RoundToInt(p.y*quant),z=Mathf.RoundToInt(p.z*quant);
            int found=-1;
            for(int dx=-1;dx<=1&&found<0;dx++)
            for(int dy=-1;dy<=1&&found<0;dy++)
            for(int dz=-1;dz<=1&&found<0;dz++)
                if(buckets.TryGetValue((x+dx,y+dy,z+dz),out var candidates))
                    foreach(int g in candidates)
                        if((samples[g].Local-p).sqrMagnitude<=epsilon2){found=g;break;}
            if(found<0)
            {
                found=samples.Count;
                samples.Add(SteakReliefMath.Sample(p,originalMin,originalSize));
                groupHead.Add(-1);
                if(!buckets.TryGetValue((x,y,z),out var list))buckets[(x,y,z)]=list=new List<int>();
                list.Add(found);
            }
            groupOf[i]=found;nextMember[i]=groupHead[found];groupHead[found]=i;
        }
        for(int t=0;t<triangles.Length;t+=3)
        {
            int a=triangles[t],b=triangles[t+1],c=triangles[t+2];
            baseCross[t/3]=Vector3.Cross(baseVertices[b]-baseVertices[a],baseVertices[c]-baseVertices[a]);
        }
        Accumulate(baseVertices,baseGeometric);
        mesh.MarkDynamic();
    }

    void Accumulate(Vector3[] points,Vector3[] buffer)
    {
        System.Array.Clear(buffer,0,buffer.Length);
        for(int t=0;t<triangles.Length;t+=3)
        {
            int a=triangles[t],b=triangles[t+1],c=triangles[t+2];
            Vector3 n=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
            buffer[a]+=n;buffer[b]+=n;buffer[c]+=n;
        }
        for(int i=0;i<buffer.Length;i++)
            buffer[i]=buffer[i].sqrMagnitude>1e-20f?buffer[i]/Mathf.Sqrt(buffer[i].sqrMagnitude):baseNormals[i];
    }

    bool FacesRemainValid()
    {
        // Rare thin sliver: avoid collapsed or inverted triangles. If needed
        // the deterministic whole relief eases down rather than tearing seams.
        for(int t=0;t<triangles.Length;t+=3)
        {
            Vector3 n0=baseCross[t/3];float original=n0.sqrMagnitude;
            if(original<1e-18f)continue;
            int a=triangles[t],b=triangles[t+1],c=triangles[t+2];
            Vector3 n=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);
            if(n.sqrMagnitude<original*.0001f || Vector3.Dot(n,n0)<=0f)return false;
        }
        return true;
    }

    void Restore()
    {
        if(!hasRelief)return;
        mesh.vertices=baseVertices;mesh.normals=baseNormals;mesh.tangents=baseTangents;mesh.RecalculateBounds();
        hasRelief=false;MaxDisplacementMetres=0f;AppliedFactor=0f;UpdateCount++;
    }

    public void Refresh(float[] faces,Vector3 dimensions,bool enabled)
    {
        bool any=false,changed=!hadUpdate||wasEnabled!=enabled;
        for(int i=0;i<6;i++)
        {
            any|=SteakReliefMath.Growth(faces[i])>0f;
            changed|=Mathf.Abs(faces[i]-previousFaces[i])>=SteakReliefMath.BrowningStep;
        }
        changed|=(dimensions-previousDimensions).sqrMagnitude>=SteakReliefMath.DimensionStep*SteakReliefMath.DimensionStep;
        if(!enabled||!any)
        {
            Restore(); hadUpdate=false;wasEnabled=enabled;return;
        }
        if(!changed)return;
        hadUpdate=true;wasEnabled=enabled;previousDimensions=dimensions;
        for(int i=0;i<6;i++)previousFaces[i]=faces[i];
        float factor=1f;bool valid=false;
        for(int attempt=0;attempt<4;attempt++)
        {
            for(int g=0;g<samples.Count;g++)
            {
                Vector3 p=SteakReliefMath.Displace(samples[g],faces,dimensions,factor);
                for(int i=groupHead[g];i>=0;i=nextMember[i])vertices[i]=p;
            }
            if(FacesRemainValid()){valid=true;break;}
            factor*=.5f;
        }
        if(!valid){Restore();return;}
        Accumulate(vertices,geometric);
        for(int i=0;i<delta.Length;i++)delta[i]=geometric[i]-baseGeometric[i];
        float max=0f;
        for(int i=0;i<vertices.Length;i++)
        {
            // Correct only the normal change relative to original topology.
            // Weld analytic outer contours but preserve intentionally sharp
            // cut edges where base normals point in different directions.
            Vector3 sum=delta[i];int count=1;
            for(int j=groupHead[groupOf[i]];j>=0;j=nextMember[j])
                if(i!=j&&Vector3.Dot(baseNormals[i],baseNormals[j])>.95f){sum+=delta[j];count++;}
            Vector3 n=baseNormals[i]+sum/count;
            normals[i]=n.sqrMagnitude>1e-10f?n.normalized:baseNormals[i];
            Vector4 old=baseTangents[i];Vector3 tangent=new Vector3(old.x,old.y,old.z);
            Vector3 t=tangent-normals[i]*Vector3.Dot(tangent,normals[i]);
            if(t.sqrMagnitude>1e-10f)t=t.normalized;else t=tangent;
            tangents[i]=new Vector4(t.x,t.y,t.z,old.w);
            max=Mathf.Max(max,SteakReliefMath.DisplacementMetres(baseVertices[i],vertices[i],dimensions));
        }
        mesh.vertices=vertices;mesh.normals=normals;mesh.tangents=tangents;mesh.RecalculateBounds();
        MaxDisplacementMetres=max;AppliedFactor=factor;hasRelief=true;UpdateCount++;
    }
}
