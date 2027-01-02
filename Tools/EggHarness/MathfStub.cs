namespace UnityEngine
{
    static class Mathf
    {
        public static float Min(float a,float b)=>System.MathF.Min(a,b);
        public static float Max(float a,float b)=>System.MathF.Max(a,b);
        public static float Clamp01(float a)=>System.Math.Clamp(a,0f,1f);
        public static float Exp(float a)=>System.MathF.Exp(a);
        public static float InverseLerp(float a,float b,float v)=>a==b?0f:Clamp01((v-a)/(b-a));
    }
}
