using System;
using UnityEngine;
static class Program
{
    static int checks;
    static void Check(bool v,string name)
    { if(!v)throw new Exception("FAIL: "+name);checks++;Console.WriteLine("PASS: "+name); }
    static void Main()
    {
        foreach(var dims in new[]{(1280f,720f),(1600f,900f),(1920f,1080f)})
        {
            float s=CustomerLayoutMath.Scale(dims.Item1,dims.Item2);
            float w=dims.Item1/s,h=dims.Item2/s;
            Check(Math.Abs(w-1280)<.01f&&Math.Abs(h-720)<.01f,$"{dims} coherent UI scale");
            foreach(float aspect in new[]{495f/512f,434f/512f,496f/512f})
            {
                var layout=CustomerLayoutMath.Compute(w,h,870,174,aspect);
                Check(layout.Portrait.height>=160&&layout.Portrait.width>=130,$"{dims} substantial waist-up customer");
                Check(Math.Abs(layout.Portrait.width/layout.Portrait.height-aspect)<.001f,$"{dims} aspect-preserving portrait");
                Check(layout.Portrait.y>=0&&layout.Portrait.yMax<=174.001f&&layout.Bubble.yMax<=174.001f,
                    $"{dims} no overdraw into reachable countertop");
                Check(layout.Portrait.x>=760&&layout.Bubble.x>layout.Portrait.xMax&&layout.Bubble.width>=280&&layout.Bubble.xMax<w,
                    $"{dims} clear all pan HUDs and keep speech readable beside guest");
                var held=CustomerLayoutMath.ReserveTopStrip(layout,39f/s);
                Check(held.Bubble.y>=39f/s && held.Bubble.yMax<=174.001f && held.Bubble.height>=125f,
                    $"{dims} held bottle HUD remains readable without covering counter");
            }
            var m=CustomerLayoutMath.MenuRect(w,h);
            var point=new Vector2((m.x+m.width*.5f)*s,dims.Item2-(m.y+m.height*.5f)*s);
            Check(CustomerLayoutMath.HitMenu(point,dims.Item1,dims.Item2),$"{dims} native click hits menu");
            Check(!CustomerLayoutMath.HitMenu(new Vector2(640*s,360*s),dims.Item1,dims.Item2),
                $"{dims} gameplay centre does not hit menu");
        }
        Console.WriteLine($"Customer layout: {checks}/{checks} checks passed");
    }
}
