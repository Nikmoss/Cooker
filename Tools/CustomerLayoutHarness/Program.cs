using System;
using UnityEngine;
static class Program
{
    static int checks;
    static void Check(bool v,string name)
    { if(!v)throw new Exception("FAIL: "+name);checks++;Console.WriteLine("PASS: "+name); }
    static bool Contains(Rect outer,Rect inner)=>inner.x>=outer.x-.001f&&inner.y>=outer.y-.001f&&inner.xMax<=outer.xMax+.001f&&inner.yMax<=outer.yMax+.001f;
    static bool Overlap(Rect a,Rect b)=>a.width>0&&a.height>0&&b.width>0&&b.height>0&&a.x<b.xMax&&a.xMax>b.x&&a.y<b.yMax&&a.yMax>b.y;
    static void FrontAndCooking()
    {
        // Actual included portrait aspect ratios plus portrait fallback.
        foreach(var dims in new[]{(1280f,720f),(1920f,1080f),(1024f,768f),(1600f,900f),(2560f,1440f),(3440f,1440f),(800f,600f)})
        {
            float scale=CustomerLayoutMath.Scale(dims.Item1,dims.Item2),w=dims.Item1/scale,h=dims.Item2/scale;
            var viewport=new Rect(0,0,w,h);
            foreach(float a in new[]{495f/512f,434f/512f,496f/512f,427f/512f,494f/512f,140f/180f})
            {
                var front=CustomerLayoutMath.Front(w,h,a);
                Check(Contains(viewport,front.Stage)&&Contains(front.Stage,front.Card)&&Contains(front.Stage,front.Counter),$"{dims} front frame stays within viewport");
                Check(Contains(front.Stage,front.Portrait)&&front.Portrait.height>=380&&Math.Abs(front.Portrait.width/front.Portrait.height-a)<.001f,$"{dims} front portrait is large and aspect-correct");
                Check(Math.Abs(front.Portrait.yMax-front.Counter.y-2f)<.001f&&!Overlap(front.Portrait,front.Card),$"{dims} waist rests behind counter and clear of order/result card");
                Check(Contains(front.Card,front.Title)&&Contains(front.Card,front.Speech)&&Contains(front.Card,front.Detail)&&Contains(front.Card,front.Footer),$"{dims} order, speech, actual breakdown and footer fit card");
                Check(!Overlap(front.Title,front.Speech)&&!Overlap(front.Speech,front.Detail)&&!Overlap(front.Detail,front.Footer),$"{dims} distinct readable order/reaction/detail areas");
                Check(front.Speech.width>=470&&front.Speech.height>=100&&front.Detail.height>=210,$"{dims} prominent request/reaction and feedback capacity");
                Check(Contains(front.Counter,front.Score)&&front.Score.height>=100&&front.Score.width>=390&&!Overlap(front.Score,front.Card),$"{dims} large result badge on counter clear of card");
                Check(!Overlap(front.Card,front.Menu)&&!Overlap(front.Score,front.Menu),$"{dims} actual menu button remains clear");
                // The debug overlay is a native-pixel region. Converted logical
                // bounds are conservatively reserved whether F1 is on or off.
                var debug=new Rect(0,55f/scale,610f/scale,h-55f/scale);
                var pan=new Rect(0,10f/scale,760f/scale,46f/scale);
                var cook=CustomerLayoutMath.Cooking(w,h,w*.68f,174,a,scale,true);
                Check(!Overlap(cook.Note,debug)&&!Overlap(cook.Note,pan),$"{dims} reveal never overlays FoodInfo/F1 or pan rows");
                Check(!Overlap(cook.Note,cook.Portrait)&&!Overlap(cook.Note,cook.Bubble)&&!Overlap(cook.Note,cook.Menu),$"{dims} reveal never overlays portrait, order or menu");
                Check(cook.Note.height==0||cook.Note.yMax<=174.001f,$"{dims} reveal stays in rear band and off reachable counter");
                if(dims.Item1>=1024f)
                {
                    Check(cook.Note.width>=150&&cook.Note.height>=65,$"{dims} visible persistent reveal has usable space");
                    Check(!Overlap(cook.Portrait,debug)&&!Overlap(cook.Bubble,debug),$"{dims} cooking order and guest clear the debug list");
                    Check(cook.Bubble.width>=190&&cook.Bubble.yMax<=174.001f&&cook.Portrait.yMax<=174.001f,$"{dims} compact cooking HUD remains in rear band");
                }
                var held=CustomerLayoutMath.ReserveTopStrip(cook,39f/scale);
                Check(held.Note.x==cook.Note.x&&held.Note.y==cook.Note.y&&held.Note.width==cook.Note.width&&held.Note.height==cook.Note.height,$"{dims} held-container HUD adjustment never moves story into debug region");
                Check(!Overlap(held.Note,held.Bubble),$"{dims} held-container story and order remain separate");
                var plain=CustomerLayoutMath.Cooking(w,h,w*.68f,174,a,scale,false);
                Check(plain.Note.width==0&&plain.Note.height==0,$"{dims} no cooking story caption without reveal");
            }
        }
    }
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
        FrontAndCooking();
        Console.WriteLine($"Customer layout: {checks}/{checks} checks passed");
    }
}
