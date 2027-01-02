namespace UnityEngine
{
    public static class Mathf
    {
        public static float Sqrt(float n)=>System.MathF.Sqrt(n);
        public static float Clamp01(float n)=>System.Math.Clamp(n,0f,1f);
        public static float Clamp(float n,float a,float b)=>System.Math.Clamp(n,a,b);
        public static float Max(float a,float b)=>System.MathF.Max(a,b);
        public static float Abs(float n)=>System.MathF.Abs(n);
        public static float MoveTowards(float current,float target,float step)
        {
            if(Abs(target-current)<=step)return target;
            return current+System.MathF.Sign(target-current)*step;
        }
    }
}
