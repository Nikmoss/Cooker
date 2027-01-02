using UnityEngine;

// Geometry-only layout contract. All positions are in the 1280x720 logical
// coordinate system, independent of actual viewport pixel density.
public static class CustomerLayoutMath
{
    const float ReferenceWidth=1280f,ReferenceHeight=720f;
    public struct Layout
    {
        public Rect Portrait,Bubble,Menu,Note;
    }

    public struct FrontLayout
    {
        public Rect Stage,Header,Portrait,Counter,Card,Title,Speech,Detail,Score,Footer,Menu;
    }

    // FoodInfo labels extend to native x=610, y=55 through the bottom of
    // the food list. Keep the entire optional cooking caption to their right
    // even when F1 turns debug back on. Native pan rows end at y=56.
    public static float DebugSafeLeft(float scale) => 622f/scale;
    public static float PanSafeTop(float scale) => 60f/scale;

    // Distinct front counter frame. Geometry stays in logical coordinates;
    // the existing projection/interaction camera is never moved.
    public static FrontLayout Front(float w,float h,float aspect)
    {
        float sw=Mathf.Min(1200f,w-32f),sh=Mathf.Min(660f,h-28f);
        var stage=new Rect((w-sw)*.5f,(h-sh)*.5f,sw,sh);
        float counterY=stage.y+sh*.72f;
        float portraitH=Mathf.Min(sh*.62f,(sw*.45f)/Mathf.Clamp(aspect,.4f,1.3f));
        float portraitW=portraitH*Mathf.Clamp(aspect,.4f,1.3f);
        float guestCenter=stage.x+sw*.255f;
        Rect portrait=new Rect(guestCenter-portraitW*.5f,counterY-portraitH+2f,portraitW,portraitH);
        Rect card=new Rect(stage.x+sw*.505f,stage.y+sh*.105f,sw*.45f,sh*.78f);
        const float gap=22f;
        float cx=card.x+gap,cw=card.width-2f*gap;
        return new FrontLayout {
            Stage=stage,Header=new Rect(stage.x+28f,stage.y+20f,sw-56f,32f),
            Portrait=portrait,Counter=new Rect(stage.x,counterY,sw,stage.yMax-counterY),Card=card,
            Title=new Rect(cx,card.y+40f,cw,52f),
            Speech=new Rect(cx,card.y+104f,cw,105f),
            Detail=new Rect(cx,card.y+239f,cw,card.height-296f),
            Score=new Rect(stage.x+sw*.085f,counterY+20f,sw*.34f,106f),
            Footer=new Rect(cx,card.yMax-40f,cw,24f),Menu=MenuRect(w,h)
        };
    }

    // Compact cooking HUD. Preserve the old rear projection when no note is
    // needed and it lies outside the debug list. When a reveal is active, fit
    // a third small note column to the right of debug rather than covering food.
    public static Layout Cooking(float w,float h,float anchorX,float rearY,float aspect,float scale,bool reveal)
    {
        Layout original=Compute(w,h,anchorX,rearY,aspect);
        float safe=DebugSafeLeft(scale),right=w-12f,room=right-safe;
        float top=PanSafeTop(scale),bottom=original.Portrait.yMax;
        bool canNote=reveal && room>=440f && bottom-top>=68f;
        if(!canNote && original.Portrait.x>=safe) return original;
        // On very small windows, preserve the order rather than inventing a
        // caption over the debug list. The full reveal is in the front view.
        if(room<275f) return original;
        float noteW=canNote?Mathf.Clamp(room*.34f,150f,265f):0f;
        float afterNote=safe+(canNote?noteW+12f:0f);
        float remaining=right-afterNote;
        float bubbleW=Mathf.Clamp(remaining*.61f,190f,328f);
        float personW=Mathf.Max(40f,remaining-bubbleW-12f);
        float a=Mathf.Clamp(aspect,.4f,1.3f);
        float personH=Mathf.Min(original.Portrait.height,personW/a);
        float pw=personH*a;
        // Right-align the pair. Pan rows only overlap the compact note if it
        // starts too high; its top is reserved above, while the actual portrait
        // and speech stay in the rear-right band.
        float bubbleX=right-bubbleW;
        var portrait=new Rect(bubbleX-pw-12f,bottom-personH,pw,personH);
        float by=original.Bubble.y;
        var speech=new Rect(bubbleX,by,bubbleW,Mathf.Max(44f,bottom-by-3f));
        return new Layout {Portrait=portrait,Bubble=speech,Menu=original.Menu,
            Note=canNote?new Rect(safe,top,noteW,bottom-top-3f):default};
    }

    public static float Scale(float pixelWidth,float pixelHeight) =>
        Mathf.Max(.25f,Mathf.Min(pixelWidth/ReferenceWidth,pixelHeight/ReferenceHeight));

    public static Rect MenuRect(float w,float h) => new Rect(w-177f,h-91f,165f,34f);

    public static bool HitMenu(Vector2 screenPoint,float pixelWidth,float pixelHeight)
    {
        float s=Scale(pixelWidth,pixelHeight);
        return MenuRect(pixelWidth/s,pixelHeight/s).Contains(
            new Vector2(screenPoint.x/s,(pixelHeight-screenPoint.y)/s));
    }

    public static Layout ReserveTopStrip(Layout layout,float logicalY)
    {
        if(logicalY<=layout.Bubble.y) return layout;
        Rect bubble=layout.Bubble;
        float bottom=bubble.yMax;
        bubble.y=Mathf.Min(logicalY,bottom-44f);
        bubble.height=bottom-bubble.y;
        layout.Bubble=bubble;
        return layout;
    }

    public static Layout Compute(float w,float h,float anchorX,float rearY,float aspect)
    {
        // Keep all painting above the counter's rear edge. Camera projection
        // changes with the viewport, so a fixed fraction is not assumed.
        rearY=Mathf.Clamp(rearY,70f,h*.38f);
        float top=8f;
        float portraitHeight=Mathf.Min(198f,Mathf.Max(40f,rearY-top-1f));
        float portraitWidth=portraitHeight*Mathf.Clamp(aspect,.4f,1.3f);
        // Reserve speech-bubble room even at narrower supported windows.
        float bubbleWidth=Mathf.Min(328f,Mathf.Max(200f,w*.245f));
        float maxLeft=w-bubbleWidth-28f-portraitWidth;
        float left=Mathf.Clamp(anchorX-portraitWidth*.5f,12f,Mathf.Max(12f,maxLeft));
        float by=Mathf.Max(top,Mathf.Min(20f,rearY-128f));
        Rect portrait=new Rect(left,rearY-portraitHeight,portraitWidth,portraitHeight);
        Rect speech=new Rect(portrait.xMax+16f,by,Mathf.Max(1f,Mathf.Min(bubbleWidth,w-portrait.xMax-29f)),
                             Mathf.Max(44f,rearY-by-3f));
        return new Layout {Portrait=portrait,Bubble=speech,Menu=MenuRect(w,h)};
    }
}
