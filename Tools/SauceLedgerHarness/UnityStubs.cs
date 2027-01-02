// Narrow read-only model fixture; no Unity/scene/thermal claims.
using System;
namespace UnityEngine
{
    public class ScriptableObject{}
    [AttributeUsage(AttributeTargets.Class)]public class CreateAssetMenuAttribute:Attribute{public string menuName;}
    [AttributeUsage(AttributeTargets.Field)]public class MinAttribute:Attribute{public MinAttribute(float a){}}
    [AttributeUsage(AttributeTargets.Field)]public class RangeAttribute:Attribute{public RangeAttribute(float a,float b){}}
    [AttributeUsage(AttributeTargets.Field)]public class SerializeField:Attribute{}
    public struct Color{public float r,g,b,a;public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;}}
    public struct Vector3{public float x,y,z;public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}}
    public static class Mathf
    {
        public static float Abs(float x)=>MathF.Abs(x);
        public static float Max(float a,float b)=>MathF.Max(a,b);
        public static float Clamp01(float x)=>Math.Clamp(x,0f,1f);
    }
}
