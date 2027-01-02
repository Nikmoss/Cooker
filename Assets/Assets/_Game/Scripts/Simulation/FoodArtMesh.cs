using System.Collections.Generic;
using UnityEngine;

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
    static Vector3 ImplicitNormal(Vector3 q,Vector3 range,FoodAppearance appearance,IngredientAppearanceProfile profile)
    {
        const float h=.0012f;
        float Sample(Vector3 p)=>profile?profile.Metric(p):Metric(p,appearance);
        float x=Sample(q+Vector3.right*h)-Sample(q-Vector3.right*h);
        float y=Sample(q+Vector3.up*h)-Sample(q-Vector3.up*h);
        float z=Sample(q+Vector3.forward*h)-Sample(q-Vector3.forward*h);
        return Vector3.Scale(new Vector3(x,y,z),range).normalized;
    }

    public static Mesh Build(FoodState state,float bevel,FoodAppearance appearance,IngredientAppearanceProfile profile=null)
    {
        float Sample(Vector3 p)=>profile?profile.Metric(p):Metric(p,appearance);
        int n=profile?profile.GridSize:appearance==FoodAppearance.Steak&&!state.data.canMelt?
            SteakReliefMath.GridSize(state.transform.lossyScale):GridSize;
        var verts=new List<Vector3>(6*n*n);
        var normals=new List<Vector3>(6*n*n);
        var uv=new List<Vector2>(6*n*n);
        var info=new List<Vector2>(6*n*n);
        var tint=profile?new List<Color>(6*n*n):null;
        var faces=new List<int>[6];
        Vector3 min=state.FatMaskMin,range=state.FatMaskSize;
        Vector3 scale=state.transform.localScale;
        Vector3 originalScale=new Vector3(scale.x/Mathf.Max(.0001f,range.x),
            scale.y/Mathf.Max(.0001f,range.y),scale.z/Mathf.Max(.0001f,range.z));
        // Choose a point inside the original volume and the current piece.
        // The clipped surface is sampled by rays, not by rescaling the old mesh.
        Vector3 anchor=Vector3.zero;
        if(profile)
            for(int axis=0;axis<3;axis++)anchor[axis]=Mathf.Clamp((profile.anchor[axis]-min[axis])/Mathf.Max(.0001f,range[axis])-.5f,-.485f,.485f);
        if(Sample(Original(anchor,min,range))>=.96f)
        {
            for(int axis=0;axis<3;axis++)
                anchor[axis]=Mathf.Clamp((.5f-min[axis])/Mathf.Max(.0001f,range[axis])-.5f,-.485f,.485f);
        }
        if(profile&&Sample(Original(anchor,min,range))>=.96f)
        {
            // A cap/stem or asymmetric authored lobe can intersect a cut
            // even when the primitive's original anchor lies outside it.
            float best=Sample(Original(anchor,min,range));
            for(int x=0;x<5;x++)for(int y=0;y<5;y++)for(int z=0;z<5;z++)
            {
                Vector3 p=new Vector3(-.48f+x*.24f,-.48f+y*.24f,-.48f+z*.24f);
                float m=Sample(Original(p,min,range));if(m<best){best=m;anchor=p;}
            }
        }
        // The gameplay proxy can create a corner sliver wholly outside the
        // rounded art silhouette. Keep that real gameplay ingredient visible,
        // using a small beveled piece rather than creating an invisible item.
        bool organic=!state.data.canMelt && Sample(Original(anchor,min,range))<.999f;
        float Radius(int side)=>state.isCut[side]?.018f:bevel;
        float rx1=Radius(3),rx0=Radius(2),ry1=Radius(0),ry0=Radius(1),rz1=Radius(4),rz0=Radius(5);

        for(int face=0;face<6;face++)
        {
            Vector3 normal=FoodState.Sides[face];
            int begin=verts.Count;
            float uvW=Mathf.Max(.15f,Vector3.Scale(U[face],originalScale).magnitude/.11f)*(profile?profile.textureScale:1f);
            float uvH=Mathf.Max(.15f,Vector3.Scale(V[face],originalScale).magnitude/.11f)*(profile?profile.textureScale:1f);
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
                    if(Sample(Original(p,min,range))>1f)
                    {
                        float lo=0f,hi=1f;
                        for(int j=0;j<13;j++)
                        {
                            float mid=(lo+hi)*.5f;
                            if(Sample(Original(Vector3.Lerp(anchor,p,mid),min,range))<=1f)lo=mid;
                            else hi=mid;
                        }
                        v=Vector3.Lerp(anchor,p,lo);
                        outward=ImplicitNormal(Original(v,min,range),range,appearance,profile);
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
                if(profile)tint.Add(profile.Tint(q+Vector3.one*.5f,exterior>.5f));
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
        if(tint!=null)mesh.SetColors(tint);
        mesh.subMeshCount=6;
        for(int i=0;i<6;i++)mesh.SetTriangles(faces[i],i,false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}
