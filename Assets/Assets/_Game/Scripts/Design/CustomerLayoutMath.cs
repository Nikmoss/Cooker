using UnityEngine;

// Geometry-only layout contract. All positions are in the 1280x720 logical
// coordinate system, independent of actual viewport pixel density.
public static class CustomerLayoutMath
{
    const float ReferenceWidth=1280f,ReferenceHeight=720f;
    public struct Layout
    {
        public Rect Portrait,Bubble,Menu;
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
