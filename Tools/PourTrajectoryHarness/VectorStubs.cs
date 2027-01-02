// Minimal mathematics only; actual world-space collision/mesh validation uses Unity.
namespace UnityEngine
{
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 down => new Vector3(0,-1,0);
        public static Vector3 operator+(Vector3 a,Vector3 b) => new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator*(Vector3 a,float b) => new Vector3(a.x*b,a.y*b,a.z*b);
    }
    public static class Mathf
    {
        public static float Sqrt(float f) => System.MathF.Sqrt(f);
    }
}
