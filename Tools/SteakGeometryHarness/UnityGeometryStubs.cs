// Narrow deterministic mesh-buffer fixture, not the Unity runtime or renderer.
using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine
{
    public class ScriptableObject {public static implicit operator bool(ScriptableObject x)=>x!=null;}
    public class Texture2D{}
    [AttributeUsage(AttributeTargets.Class)]public class CreateAssetMenuAttribute:Attribute{public string menuName;}
    [AttributeUsage(AttributeTargets.Field)]public class HeaderAttribute:Attribute{public HeaderAttribute(string name){}}
    [AttributeUsage(AttributeTargets.Field)]public class RangeAttribute:Attribute{public RangeAttribute(float a,float b){}}
    public struct Color
    {
        public float r,g,b,a;public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;}
        public static Color white=>new Color(1,1,1);
        public static Color Lerp(Color x,Color y,float t)=>new Color(Mathf.Lerp(x.r,y.r,t),Mathf.Lerp(x.g,y.g,t),Mathf.Lerp(x.b,y.b,t),Mathf.Lerp(x.a,y.a,t));
    }
    public struct Quaternion
    {
        System.Numerics.Quaternion value;
        public static Quaternion Euler(Vector3 e)=>new Quaternion{value=System.Numerics.Quaternion.CreateFromYawPitchRoll(e.y*MathF.PI/180,e.x*MathF.PI/180,e.z*MathF.PI/180)};
        public static Quaternion Inverse(Quaternion q)=>new Quaternion{value=System.Numerics.Quaternion.Inverse(q.value)};
        public static Vector3 operator*(Quaternion q,Vector3 p){var v=System.Numerics.Vector3.Transform(new System.Numerics.Vector3(p.x,p.y,p.z),q.value);return new Vector3(v.X,v.Y,v.Z);}
    }
    public struct Vector2{public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}}
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public float this[int i]{get=>i==0?x:i==1?y:z;set{if(i==0)x=value;else if(i==1)y=value;else z=value;}}
        public static Vector3 zero=>new Vector3(0,0,0);public static Vector3 one=>new Vector3(1,1,1);
        public static Vector3 right=>new Vector3(1,0,0);public static Vector3 left=>new Vector3(-1,0,0);
        public static Vector3 up=>new Vector3(0,1,0);public static Vector3 down=>new Vector3(0,-1,0);
        public static Vector3 forward=>new Vector3(0,0,1);public static Vector3 back=>new Vector3(0,0,-1);
        public float sqrMagnitude=>x*x+y*y+z*z;
        public float magnitude=>MathF.Sqrt(sqrMagnitude);
        public Vector3 normalized=>magnitude>1e-5f?this/magnitude:default;
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator *(Vector3 a,float b)=>new Vector3(a.x*b,a.y*b,a.z*b);
        public static Vector3 operator /(Vector3 a,float b)=>new Vector3(a.x/b,a.y/b,a.z/b);
        public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        public static Vector3 Cross(Vector3 a,Vector3 b)=>new Vector3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
        public static Vector3 Scale(Vector3 a,Vector3 b)=>new Vector3(a.x*b.x,a.y*b.y,a.z*b.z);
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>a+(b-a)*Math.Clamp(t,0,1);
    }
    public struct Vector4 {public float x,y,z,w; public Vector4(float x,float y,float z,float w){this.x=x;this.y=y;this.z=z;this.w=w;}}
    public static class Mathf
    {
        public const float PI=MathF.PI;
        public static int RoundToInt(float v)=>(int)MathF.Round(v);
        public static float Abs(float v)=>MathF.Abs(v);
        public static float Max(float a,float b)=>MathF.Max(a,b);
        public static float Sqrt(float a)=>MathF.Sqrt(a);
        public static float Clamp(float x,float low,float high)=>Math.Clamp(x,low,high);
        public static int Clamp(int x,int low,int high)=>Math.Clamp(x,low,high);
        public static float Min(float a,float b)=>MathF.Min(a,b);
        public static float Clamp01(float x)=>Clamp(x,0,1);
        public static float Sin(float v)=>MathF.Sin(v);public static float Cos(float v)=>MathF.Cos(v);
        public static float Pow(float a,float b)=>MathF.Pow(a,b);public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
        public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
        public static float SmoothStep(float a,float b,float t){t=Clamp01(t);return a+(b-a)*t*t*(3-2*t);}
    }
    public sealed class Mesh
    {
        Vector3[] verts=Array.Empty<Vector3>(),norms=Array.Empty<Vector3>();Vector4[] tangs=Array.Empty<Vector4>();
        readonly List<int[]> subIndices=new List<int[]>();
        public int[] triangles=>subIndices.SelectMany(x=>x).ToArray();
        public int subMeshCount{get=>subIndices.Count;set{while(subIndices.Count<value)subIndices.Add(Array.Empty<int>());while(subIndices.Count>value)subIndices.RemoveAt(subIndices.Count-1);}}
        public float[] uv=Array.Empty<float>(),uv1=Array.Empty<float>();
        public Color[] colors=Array.Empty<Color>();
        public void SetColors(List<Color> source)=>colors=source.ToArray();
        public string name;
        public int VertexWrites,NormalWrites,TangentWrites,BoundsUpdates;
        public bool IsDynamic;
        public Mesh(){}
        public Mesh(Vector3[] v,Vector3[] n,Vector4[] t,int[] tris,float[] uv,int submeshes)
        {verts=(Vector3[])v.Clone();norms=(Vector3[])n.Clone();tangs=(Vector4[])t.Clone();subMeshCount=submeshes;subIndices[0]=(int[])tris.Clone();this.uv=(float[])uv.Clone();}
        public Vector3[] vertices {get=>(Vector3[])verts.Clone();set{verts=(Vector3[])value.Clone();VertexWrites++;}}
        public Vector3[] normals {get=>(Vector3[])norms.Clone();set{norms=(Vector3[])value.Clone();NormalWrites++;}}
        public Vector4[] tangents {get=>(Vector4[])tangs.Clone();set{tangs=(Vector4[])value.Clone();TangentWrites++;}}
        public void SetVertices(List<Vector3> x)=>verts=x.ToArray();public void SetNormals(List<Vector3> x)=>norms=x.ToArray();
        public void SetUVs(int channel,List<Vector2> x){var a=x.SelectMany(v=>new[]{v.x,v.y}).ToArray();if(channel==0)uv=a;else uv1=a;}
        public void SetTriangles(List<int> x,int submesh,bool recalc)=>subIndices[submesh]=x.ToArray();
        public void RecalculateTangents(){tangs=norms.Select(n=>{var t=(Vector3.right-n*Vector3.Dot(n,Vector3.right)).normalized;if(t.sqrMagnitude<1e-6f)t=(Vector3.forward-n*Vector3.Dot(n,Vector3.forward)).normalized;return new Vector4(t.x,t.y,t.z,1);}).ToArray();}
        public void RecalculateBounds()=>BoundsUpdates++;
        public void MarkDynamic()=>IsDynamic=true;
    }
    public class Transform {public Vector3 localScale;public Vector3 lossyScale=>localScale;}
}
// Only the read-only geometry inputs needed by the actual production builder.
public enum FoodAppearance {Steak,Potato,ChickenBreast,Salmon,Carrot,Onion,Butter}
public class IngredientData {public bool canMelt;}
public class FoodState
{
    public static readonly UnityEngine.Vector3[] Sides={UnityEngine.Vector3.up,UnityEngine.Vector3.down,UnityEngine.Vector3.left,UnityEngine.Vector3.right,UnityEngine.Vector3.forward,UnityEngine.Vector3.back};
    public UnityEngine.Vector3 FatMaskMin=UnityEngine.Vector3.zero,FatMaskSize=UnityEngine.Vector3.one;
    public UnityEngine.Transform transform=new UnityEngine.Transform();
    public IngredientData data=new IngredientData();
    public bool[] isCut=new bool[6];
}
