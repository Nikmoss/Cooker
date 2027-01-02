using System;
using UnityEngine;

// Deterministic render-only geometry policy. No scene, physics or food state.
public static class SteakReliefMath
{
    public const float MaximumMetres = .0024f;
    public const float ThicknessFraction = .075f;
    public const float BrowningStep = .025f;
    public const float DimensionStep = .00035f;
    const float EdgeBlend = .085f;

    public readonly struct VertexSample
    {
        public readonly Vector3 Local, Direction, FaceWeights;
        public readonly float Pattern;
        public VertexSample(Vector3 local, Vector3 direction, Vector3 weights, float pattern)
        { Local=local; Direction=direction; FaceWeights=weights; Pattern=pattern; }
    }

    static float Clamp(float x,float low,float high) => Math.Max(low,Math.Min(high,x));
    static float Saturate(float x) => Clamp(x,0f,1f);
    static float Smooth(float x) { x=Saturate(x); return x*x*(3f-2f*x); }
    static float Lerp(float a,float b,float t) => a+(b-a)*t;
    static float Length(Vector3 v) => (float)Math.Sqrt(v.x*v.x+v.y*v.y+v.z*v.z);
    static Vector3 Normalize(Vector3 v)
    {
        float m=Length(v);
        return m>1e-8f?new Vector3(v.x/m,v.y/m,v.z/m):new Vector3(0,1,0);
    }

    public static int GridSize(Vector3 metres)
    {
        // Steak only: roughly 8 mm samples along the broad dimension. Cap at
        // 33x33 per face to keep several cut pieces inexpensive; retain the
        // original 17x17 floor for thin slices and fallback geometry.
        float largest=Math.Max(Math.Abs(metres.x),Math.Max(Math.Abs(metres.y),Math.Abs(metres.z)));
        int n=(int)Math.Ceiling(largest/.008f);
        if((n&1)==0)n++;
        return Math.Max(17,Math.Min(33,n));
    }

    static float Hash(int x,int y,int z)
    {
        unchecked
        {
            uint h=(uint)x*0x8da6b343u ^ (uint)y*0xd8163841u ^ (uint)z*0xcb1ab31fu ^ 0x7f4a7c15u;
            h^=h>>16; h*=0x7feb352du; h^=h>>15; h*=0x846ca68bu; h^=h>>16;
            return (h&0x00ffffffu)/16777215f;
        }
    }

    public static float Noise(float x,float y,float z)
    {
        int ix=(int)Math.Floor(x),iy=(int)Math.Floor(y),iz=(int)Math.Floor(z);
        float fx=Smooth(x-ix),fy=Smooth(y-iy),fz=Smooth(z-iz);
        float a=Lerp(Hash(ix,iy,iz),Hash(ix+1,iy,iz),fx);
        float b=Lerp(Hash(ix,iy+1,iz),Hash(ix+1,iy+1,iz),fx);
        float c=Lerp(Hash(ix,iy,iz+1),Hash(ix+1,iy,iz+1),fx);
        float d=Lerp(Hash(ix,iy+1,iz+1),Hash(ix+1,iy+1,iz+1),fx);
        return Lerp(Lerp(a,b,fy),Lerp(c,d,fy),fz);
    }

    public static float Pattern(Vector3 original)
    {
        // Stable in the original steak, so moving/turning it cannot swim.
        // Larger irregular raised islands plus smaller recessed pits. Smooth
        // periodic-free 3D noise is sampled at vertices, not per frame.
        float coarse=Noise(original.x*9f+1.7f,original.y*7f+3.1f,original.z*11f+5.9f);
        float fine=Noise(original.x*17f+9.3f,original.y*15f+3.7f,original.z*19f+2.6f);
        float pores=Noise(original.x*23f+12.1f,original.y*21f+7.6f,original.z*24f+6.4f);
        float ridges=Smooth((coarse-.34f)/.34f);
        float pits=Smooth((pores-.58f)/.34f);
        return Clamp((ridges-.5f)*1.12f+(fine-.5f)*.74f-.34f*pits,-1f,1f);
    }

    public static VertexSample Sample(Vector3 local, Vector3 originalMin,Vector3 originalSize)
    {
        Vector3 q=new Vector3(originalMin.x+(local.x+.5f)*originalSize.x,
                              originalMin.y+(local.y+.5f)*originalSize.y,
                              originalMin.z+(local.z+.5f)*originalSize.z);
        float ax=Math.Abs(local.x),ay=Math.Abs(local.y),az=Math.Abs(local.z);
        float max=Math.Max(ax,Math.Max(ay,az));
        // Per-piece proxy-nearest face weights, independent of submesh index.
        // Smooth at shared edges so both copies deform to the same position.
        float wx=Smooth((ax-max+EdgeBlend)/EdgeBlend),wy=Smooth((ay-max+EdgeBlend)/EdgeBlend),wz=Smooth((az-max+EdgeBlend)/EdgeBlend);
        float total=Math.Max(1e-6f,wx+wy+wz);
        Vector3 weights=new Vector3(wx/total,wy/total,wz/total);
        Vector3 direction=Normalize(new Vector3(local.x<0?-wx:wx,local.y<0?-wy:wy,local.z<0?-wz:wz));
        return new VertexSample(local,direction,weights,Pattern(q));
    }

    public static float Browning(VertexSample sample,float[] faces)
    {
        // FoodState.Sides order: up, down, left, right, forward, back.
        Vector3 p=sample.Local,w=sample.FaceWeights;
        return Math.Max(0f,w.x*Math.Max(0f,faces[p.x<0?2:3])+
            w.y*Math.Max(0f,faces[p.y<0?1:0])+w.z*Math.Max(0f,faces[p.z<0?5:4]));
    }

    public static float Amplitude(Vector3 dimensions)
    {
        float min=Math.Min(Math.Abs(dimensions.x),Math.Min(Math.Abs(dimensions.y),Math.Abs(dimensions.z)));
        return Math.Min(MaximumMetres,min*ThicknessFraction);
    }

    public static float Growth(float b) => Smooth((b-.045f)/.67f);

    public static Vector3 Displace(VertexSample sample,float[] faces,Vector3 dimensions,float factor=1f)
    {
        float b=Browning(sample,faces),amplitude=Amplitude(dimensions)*Saturate(factor)*Growth(b);
        if(amplitude<=0f)return sample.Local;
        // Reduce amplitude only at multi-face seams; the central steak
        // surfaces keep the full depth while very small edge triangles do not fold.
        Vector3 w=sample.FaceWeights;
        float ambiguous=1f-Math.Max(w.x,Math.Max(w.y,w.z));
        float edgeScale=1f-.45f*Smooth(ambiguous/.5f);
        float distance=amplitude*sample.Pattern*edgeScale;
        Vector3 p=sample.Local,d=sample.Direction;
        // Actual distance is in metres even on a non-uniformly scaled steak.
        // Clamp within original unit proxy; pits and raised islands cannot
        // enlarge physics bounds or pierce the cooking contact surface.
        return new Vector3(Clamp(p.x+d.x*distance/Math.Max(.0001f,Math.Abs(dimensions.x)),-.5f,.5f),
                           Clamp(p.y+d.y*distance/Math.Max(.0001f,Math.Abs(dimensions.y)),-.5f,.5f),
                           Clamp(p.z+d.z*distance/Math.Max(.0001f,Math.Abs(dimensions.z)),-.5f,.5f));
    }

    public static float DisplacementMetres(Vector3 before,Vector3 after,Vector3 dimensions) =>
        Length(new Vector3((after.x-before.x)*dimensions.x,(after.y-before.y)*dimensions.y,(after.z-before.z)*dimensions.z));
}
