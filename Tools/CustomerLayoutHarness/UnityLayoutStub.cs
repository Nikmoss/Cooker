// Layout math only. Actual GUI style/portrait rendering is verified in Unity.
namespace UnityEngine
{
    public struct Vector2
    {
        public float x,y;
        public Vector2(float x,float y){this.x=x;this.y=y;}
    }
    public struct Rect
    {
        public float x,y,width,height;
        public Rect(float x,float y,float width,float height){this.x=x;this.y=y;this.width=width;this.height=height;}
        public float xMax=>x+width;
        public float yMax=>y+height;
        public bool Contains(Vector2 v)=>v.x>=x && v.y>=y && v.x<xMax && v.y<yMax;
    }
    public static class Mathf
    {
        public static float Max(float a,float b)=>System.MathF.Max(a,b);
        public static float Min(float a,float b)=>System.MathF.Min(a,b);
        public static float Clamp(float v,float a,float b)=>System.Math.Clamp(v,a,b);
    }
}
