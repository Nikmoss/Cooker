using System.Collections.Generic;
using Cooker.Campaign;
using UnityEngine;

// Screen-space service illustration. The waist is anchored to the projected
// rear edge of the real kitchen, never to a gameplay collider. This does not
// alter camera, cursor, input raycasts, recipes or the score snapshot.
public sealed class CustomerPresentation
{
    const string PortraitFolder="CookerArt/Customers/";
    readonly Dictionary<string,Texture2D> portraits=new();
    readonly List<Texture2D> generated=new();
    Texture2D fallback,bubbleTexture,shadowTexture,tailTexture,darkTexture,buttonTexture,buttonHover;
    GUIStyle bubble,shadow,dark,menuButton,eyebrow,dish,request,footer,lightEyebrow,
        lightTitle,lightText,smallLight,campaignCompact,scoreText,smallScore,summaryRow,sandboxText;
    static readonly Color Ink=new Color(.18f,.15f,.12f);
    static readonly Color Cream=new Color(.98f,.94f,.85f);
    static readonly Color Amber=new Color(.56f,.31f,.13f);
    static readonly Color Dark=new Color(.095f,.115f,.12f,.98f);
    static readonly Color Light=new Color(.98f,.96f,.90f);
    static readonly Color Muted=new Color(.74f,.79f,.76f);
    float scroll;
    LiquidPourer[] bottles;
    GrabController grab;

    static float Scale => CustomerLayoutMath.Scale(Screen.width,Screen.height);
    static Rect MenuRect(float w,float h) => CustomerLayoutMath.MenuRect(w,h);

    // Input System mouse coordinates are native bottom-left pixels. The
    // existing unlocked grab click must not re-lock over our menu button.
    public static bool HitMainMenuButton(Vector2 screenPoint) =>
        CustomerLayoutMath.HitMenu(screenPoint,Screen.width,Screen.height);

    public static CustomerLayoutMath.Layout ComputeLayout(float w,float h,float anchorX,float rearY,float aspect)
        => CustomerLayoutMath.Compute(w,h,anchorX,rearY,aspect);

    // Public calculated bounds aid automated viewport-regression checks.
    public CustomerLayoutMath.Layout LastLayout { get; private set; }
    public bool ShowingCustomer { get; private set; }
    public string VisibleCustomerName { get; private set; }
    public bool UsingFallbackPortrait { get; private set; }
    public bool ShowingDisappointedPortrait { get; private set; }
    public string VisibleCampaignDialogue { get; private set; }
    public bool ShowingCampaignReveal { get; private set; }
    public Rect CampaignDialogueRect { get; private set; }

    Texture2D OwnTexture(Texture2D tex)
    {
        generated.Add(tex);return tex;
    }

    Texture2D Portrait(string customer,bool disappointed)
    {
        string key=string.IsNullOrWhiteSpace(customer)?"Guest":customer.Trim();
        string selected=disappointed?key+"Unhappy":key;
        if(portraits.TryGetValue(selected,out Texture2D existing)) return existing;
        Texture2D art=Resources.Load<Texture2D>(PortraitFolder+selected);
        if(!art&&disappointed)art=Portrait(key,false);
        if (!art)
        {
            if (!fallback) fallback=BuildFallback();
            art=fallback;
        }
        portraits[selected]=art;
        return art;
    }

    Texture2D BuildFallback()
    {
        // Original full-bust silhouette, used only if a portrait asset is
        // missing. Transparent outside, no broken UI or generic tiny icon.
        const int w=140,h=180;
        Texture2D tex=new Texture2D(w,h,TextureFormat.RGBA32,false)
        { name="Fallback guest",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
        var pixels=new Color32[w*h];
        Color coat=new Color(.23f,.38f,.37f),shirt=new Color(.80f,.76f,.64f),
              skin=new Color(.74f,.53f,.36f),hair=new Color(.22f,.19f,.17f);
        bool Oval(float x,float y,float cx,float cy,float rx,float ry)
            => ((x-cx)/rx)*((x-cx)/rx)+((y-cy)/ry)*((y-cy)/ry)<=1f;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            float u=(x+.5f)/w,v=(y+.5f)/h;
            Color c=Color.clear;
            if (Oval(u,v,.50f,.15f,.49f,.31f)) c=coat;
            if (v<.35f && Mathf.Abs(u-.50f)<(.13f+.10f*(1f-v/.35f))) c=shirt;
            if (v>.30f && v<.56f && Mathf.Abs(u-.50f)<.10f) c=skin;
            if (Oval(u,v,.50f,.73f,.235f,.245f)) c=hair;
            if (Oval(u,v,.50f,.69f,.195f,.225f)) c=skin;
            if (Oval(u,v,.45f,.86f,.18f,.085f) || Oval(u,v,.665f,.78f,.051f,.115f)) c=hair;
            if (Oval(u,v,.425f,.705f,.023f,.015f) || Oval(u,v,.565f,.705f,.023f,.015f)) c=Ink;
            if (Oval(u,v,.495f,.603f,.056f,.008f)) c=new Color(.47f,.27f,.22f);
            pixels[y*w+x]=c;
        }
        tex.SetPixels32(pixels);tex.Apply(false,true);
        return OwnTexture(tex);
    }

    Texture2D Rounded(string name,Color fill,Color border,float radius=13f,float line=1.5f)
    {
        const int n=64;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false)
        {name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float dx=Mathf.Max(0,Mathf.Abs(x+.5f-n*.5f)-(n*.5f-radius-1));
            float dy=Mathf.Max(0,Mathf.Abs(y+.5f-n*.5f)-(n*.5f-radius-1));
            float distance=Mathf.Sqrt(dx*dx+dy*dy)-radius;
            float outer=Mathf.Clamp01(.5f-distance);
            float inner=Mathf.Clamp01(.5f-distance-line);
            Color c=Color.Lerp(border,fill,inner);
            c.a*=outer;
            pixels[y*n+x]=c;
        }
        tex.SetPixels32(pixels);tex.Apply(false,true);return OwnTexture(tex);
    }

    Texture2D Tail()
    {
        const int w=28,h=28;
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false)
        {name="Speech bubble tail",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var p=new Color32[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            // Tip left, base right. Cream behind dark rim; the main body
            // covers the vertical base seam by a few pixels.
            float half=12f*(x+1f)/w;
            float distance=Mathf.Abs(y+.5f-h*.5f)-half;
            Color c=Color.Lerp(Ink,Cream,Mathf.Clamp01(-distance-1f));
            c.a=Mathf.Clamp01(.5f-distance);
            p[y*w+x]=c;
        }
        tex.SetPixels32(p);tex.Apply(false,true);return OwnTexture(tex);
    }

    static GUIStyle Text(int size,Color color,FontStyle weight=FontStyle.Normal,bool wrap=true,
                         TextAnchor alignment=TextAnchor.UpperLeft)
    {
        var style=new GUIStyle(GUI.skin.label)
        {
            fontSize=size,fontStyle=weight,wordWrap=wrap,alignment=alignment,
            padding=new RectOffset(0,0,0,0),margin=new RectOffset(0,0,0,0)
        };
        style.normal.textColor=color;return style;
    }

    static GUIStyle Panel(Texture2D tex)
    {
        return new GUIStyle(GUI.skin.box)
        {
            border=new RectOffset(16,16,16,16),padding=new RectOffset(0,0,0,0),
            normal={background=tex,textColor=Ink}
        };
    }

    void EnsureStyles()
    {
        if (bubble!=null) return;
        bubbleTexture=Rounded("Warm speech bubble",Cream,Ink);
        shadowTexture=Rounded("Speech shadow",new Color(.12f,.10f,.08f,.48f),new Color(.12f,.10f,.08f,.48f));
        tailTexture=Tail();
        darkTexture=Rounded("Service report panel",Dark,new Color(.57f,.44f,.30f),13f,1.4f);
        buttonTexture=Rounded("Menu button",new Color(.14f,.22f,.22f),new Color(.58f,.78f,.70f),11f,1.3f);
        buttonHover=Rounded("Menu hover",new Color(.23f,.38f,.35f),new Color(.72f,.91f,.80f),11f,1.3f);
        bubble=Panel(bubbleTexture);shadow=Panel(shadowTexture);dark=Panel(darkTexture);
        menuButton=new GUIStyle(GUI.skin.button)
        {
            fontSize=13,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,
            border=new RectOffset(14,14,14,14),padding=new RectOffset(6,6,0,0)
        };
        menuButton.normal.background=buttonTexture;menuButton.normal.textColor=Light;
        menuButton.hover.background=buttonHover;menuButton.hover.textColor=Light;
        menuButton.active.background=buttonHover;menuButton.active.textColor=Light;
        eyebrow=Text(11,Amber,FontStyle.Bold);
        dish=Text(21,Ink,FontStyle.Bold);
        request=Text(15,Ink);
        footer=Text(11,new Color(.36f,.31f,.23f),FontStyle.Bold);
        lightEyebrow=Text(12,Muted,FontStyle.Bold);
        lightTitle=Text(25,Light,FontStyle.Bold);
        lightText=Text(16,Light);
        smallLight=Text(13,Muted);
        campaignCompact=Text(11,Muted);
        scoreText=Text(25,Light,FontStyle.Bold,false,TextAnchor.MiddleCenter);
        smallScore=Text(15,Light,FontStyle.Bold,false,TextAnchor.MiddleCenter);
        summaryRow=Text(17,Light,FontStyle.Bold);
        sandboxText=Text(12,Muted,FontStyle.Bold,false,TextAnchor.MiddleCenter);
    }

    static Color GradeColor(int score) => score>=90?new Color(.20f,.62f,.44f):
        score>=75?new Color(.30f,.58f,.53f):score>=50?new Color(.76f,.48f,.23f):
        new Color(.70f,.25f,.19f);

    void RectFill(Rect r,Color color)
    {
        Color old=GUI.color;GUI.color=color;
        GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
    }

    public bool DrawFree()
    {
        EnsureStyles();
        ShowingCustomer=false;ShowingDisappointedPortrait=false;VisibleCustomerName=null;UsingFallbackPortrait=false;LastLayout=default;
        ClearCampaignDialogue();
        Matrix4x4 oldMatrix=GUI.matrix;int oldDepth=GUI.depth;
        try
        {
            float scale=Scale,w=Screen.width/scale,h=Screen.height/scale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));GUI.depth=-10;
            Rect label=new Rect(w-244,h-55,232,26);
            GUI.Box(label,GUIContent.none,dark);
            GUI.Label(label,"FREE COOKING  ·  ESC  MENU",sandboxText);
            return DrawMainMenu(w,h);
        }
        finally {GUI.matrix=oldMatrix;GUI.depth=oldDepth;}
    }

    bool DrawMainMenu(float w,float h)
    {
        // Do not invite a mouse click until the gameplay cursor is released.
        return Cursor.lockState!=CursorLockMode.Locked && GUI.Button(MenuRect(w,h),"MAIN MENU",menuButton);
    }

    public bool DrawService(ServiceSession service,Order order,float arrivalProgress,string notice,
                            IReadOnlyList<Order> tickets)
    {
        ClearCampaignDialogue();
        if (service==null || order==null) return false;
        EnsureStyles();
        Matrix4x4 oldMatrix=GUI.matrix;int oldDepth=GUI.depth;Color oldColor=GUI.color;
        try
        {
            float s=Scale,w=Screen.width/s,h=Screen.height/s;
            GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));
            GUI.depth=-10;
            string name=string.IsNullOrWhiteSpace(order.customerName)?"Guest":order.customerName;
            ShowingCustomer=service.Phase!=ServicePhase.Finished;
            VisibleCustomerName=ShowingCustomer?name:null;
            if (ShowingCustomer)
            {
                ShowingDisappointedPortrait=service.Phase==ServicePhase.Judged&&service.LastResult.Score<75;
                Texture2D portrait=Portrait(name,ShowingDisappointedPortrait);
                UsingFallbackPortrait=portrait==fallback;
                // Rear edge of existing counter/ingredient bench. Projection
                // remains accurate if screen resolution or camera view changes.
                Vector3 world=new Vector3(1.31f,.05f,.824f);
                Vector3 screen=Camera.main?Camera.main.WorldToScreenPoint(world):new Vector3(Screen.width*.67f,Screen.height*.76f,1f);
                float rearY=(Screen.height-screen.y)/s;
                float anchorX=screen.x/s;
                float aspect=portrait.height>0?portrait.width/(float)portrait.height:.78f;
                CustomerLayoutMath.Layout layout=ComputeLayout(w,h,anchorX,rearY,aspect);
                // Existing held-bottle aiming/remaining HUD occupies native
                // pixels y10..36 at top-right. Keep it legible instead of
                // painting over it; speech still wraps in the rear band.
                if (bottles==null) bottles=Object.FindObjectsByType<LiquidPourer>(FindObjectsSortMode.None);
                foreach(var bottle in bottles)
                    if (bottle && bottle.IsHeld)
                    {
                        layout=CustomerLayoutMath.ReserveTopStrip(layout,39f/s);
                        break;
                    }
                // General ingredient containers share the aiming/readout
                // area used by the original bottles. A hovered jar also
                // shows its actual remaining mass here.
                if(!grab)grab=Object.FindAnyObjectByType<GrabController>();
                if(grab && ((grab.HeldItem&&grab.HeldItem.GetComponent<MixJar>()) ||
                    (!grab.Holding && Camera.main && Physics.Raycast(Camera.main.ScreenPointToRay(grab.Pointer),
                        out RaycastHit ingredientHit,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                        ingredientHit.collider.GetComponent<MixJar>())))
                    layout=CustomerLayoutMath.ReserveTopStrip(layout,39f/s);
                LastLayout=layout;
                DrawCustomer(service,order,name,portrait,layout,arrivalProgress,notice);
                if (service.Phase==ServicePhase.Arriving || service.Phase==ServicePhase.Cooking)
                    DrawCampaignDialogue(service.CampaignArrival,layout,w,h,s);
            }
            else {LastLayout=default;UsingFallbackPortrait=false;}
            if (service.Phase==ServicePhase.Judged) DrawGrade(w,h,service,name);
            else if (service.Phase==ServicePhase.Finished) DrawSummary(w,h,service,tickets);
            else scroll=0f;
            return DrawMainMenu(w,h);
        }
        finally
        {
            GUI.matrix=oldMatrix;GUI.depth=oldDepth;GUI.color=oldColor;
        }
    }

    void ClearCampaignDialogue()
    {
        VisibleCampaignDialogue=null;
        ShowingCampaignReveal=false;
        CampaignDialogueRect=default;
    }

    // Narrative is a separate, read-only caption, not a change to the order
    // bubble, grade report, input or service state. Reserve the native pan HUD
    // at y=10..56; use the rear band when there is room, otherwise a compact
    // bottom-left caption outside the menu button's bottom-right area.
    void DrawCampaignDialogue(CampaignArrival arrival,CustomerLayoutMath.Layout layout,float w,float h,float scale)
    {
        if (arrival==null || (!arrival.IsReveal && arrival.TicketIndex>1)) return;
        float x=12f,y=Mathf.Max(60f/scale,56f);
        float width=Mathf.Min(490f,layout.Portrait.x-x-12f);
        float available=layout.Portrait.yMax-y-4f;
        if (width<245f || available<86f)
        {
            width=Mathf.Min(490f,w-210f);
            available=Mathf.Min(118f,h-28f);
            y=h-available-12f;
        }
        if (width<120f || available<44f) return;
        const float header=24f,padding=10f;
        string dialogue=arrival.Dialogue;
        var body=smallLight;
        float innerWidth=width-2f*padding;
        float measured=body.CalcHeight(new GUIContent(dialogue),innerWidth);
        if (measured>available-header-padding && arrival.IsReveal)
        {
            // Compact view still names a real prior fact, preferring a mistake.
            SpyObservation fact=arrival.RevealedObservations[0];
            foreach(var observed in arrival.RevealedObservations)
                if(observed.Evidence.IsMistake){fact=observed;break;}
            dialogue="My AI customers recorded "+fact.Evidence.Description+". Next: a cook-off.";
            measured=body.CalcHeight(new GUIContent(dialogue),innerWidth);
        }
        if (measured>available-header-padding)
        {
            body=campaignCompact;
            measured=body.CalcHeight(new GUIContent(dialogue),innerWidth);
        }
        float height=Mathf.Min(available,Mathf.Max(52f,header+measured+padding));
        var panel=new Rect(x,y,width,height);
        GUI.Box(panel,GUIContent.none,dark);
        GUI.Label(new Rect(x+padding,y+6f,innerWidth,16f),
            arrival.IsReveal?"THE OWNER  ·  REVEAL":"CUSTOMER NOTE",lightEyebrow);
        GUI.Label(new Rect(x+padding,y+header,innerWidth,height-header-4f),dialogue,body);
        VisibleCampaignDialogue=dialogue;
        ShowingCampaignReveal=arrival.IsReveal;
        CampaignDialogueRect=panel;
    }

    void DrawCustomer(ServiceSession service,Order order,string name,Texture2D portrait,
                      CustomerLayoutMath.Layout layout,float arrivalProgress,string notice)
    {
        Rect p=layout.Portrait,r=layout.Bubble;
        float progress=service.Phase==ServicePhase.Arriving?Mathf.Clamp01(arrivalProgress):1f;
        float ease=1f-Mathf.Pow(1f-progress,3f);
        // A crisp physical-looking arrival, not a blocking modal.
        p.x+=12f*(1f-ease);
        Color prior=GUI.color;
        GUI.color=new Color(1f,1f,1f,Mathf.Lerp(.30f,1f,ease));
        GUI.DrawTexture(p,portrait,ScaleMode.ScaleToFit,true);
        GUI.color=prior;

        string heading,spoken,foot;
        if (service.Phase==ServicePhase.Judged)
        {
            heading=service.LastResult.Dish;
            spoken=service.LastResult.Reaction;
            foot=$"CUSTOMER SCORE  {service.LastResult.Score}/100";
        }
        else
        {
            heading=string.IsNullOrWhiteSpace(order.dishName)?"Your order":order.dishName;
            spoken=order.request;
            foot=service.Phase==ServicePhase.Arriving?"CUSTOMER ARRIVING":
                string.IsNullOrEmpty(notice)?"ENTER  SERVE  ·  BACKSPACE  RESTART":notice;
        }

        // Speech stays within rear band; long requests wrap naturally.
        float needed=54f+request.CalcHeight(new GUIContent(spoken),Mathf.Max(1f,r.width-26f))+28f;
        float h=Mathf.Min(r.height,Mathf.Max(106f,needed));
        r.height=h;
        Rect shade=r;shade.x+=3f;shade.y+=4f;
        GUI.Box(shade,GUIContent.none,shadow);
        GUI.DrawTexture(new Rect(r.x-17f,r.y+Mathf.Min(40f,r.height*.37f),23f,24f),tailTexture);
        GUI.Box(r,GUIContent.none,bubble);
        GUI.Label(new Rect(r.x+13f,r.y+9f,r.width-26f,17f),
            $"{name.ToUpperInvariant()}   ·   ORDER {service.OrderIndex+1}/{service.OrderCount}",eyebrow);
        GUI.Label(new Rect(r.x+13f,r.y+26f,r.width-26f,29f),heading,dish);
        GUI.Label(new Rect(r.x+13f,r.y+56f,r.width-26f,Mathf.Max(20f,r.height-78f)),spoken,request);
        GUI.Label(new Rect(r.x+13f,r.yMax-19f,r.width-26f,18f),foot,footer);
    }

    void DrawGrade(float w,float h,ServiceSession service,string name)
    {
        PlateResult result=service.LastResult;
        if (result==null) return;
        float panelW=Mathf.Min(560f,w-24f),panelH=Mathf.Min(432f,h-36f);
        Rect panel=new Rect((w-panelW)*.5f,(h-panelH)*.5f,panelW,panelH);
        Rect shade=panel;shade.x+=4f;shade.y+=5f;
        GUI.Box(shade,GUIContent.none,shadow);
        GUI.Box(panel,GUIContent.none,dark);
        RectFill(new Rect(panel.x+18f,panel.y+16f,4f,59f),GradeColor(result.Score));
        GUI.Label(new Rect(panel.x+30f,panel.y+15f,panel.width-166f,18f),
            $"SERVICE REPORT  ·  {name.ToUpperInvariant()}",lightEyebrow);
        GUI.Label(new Rect(panel.x+30f,panel.y+35f,panel.width-150f,35f),result.Dish,lightTitle);
        Rect badge=new Rect(panel.xMax-119f,panel.y+17f,100f,56f);
        RectFill(badge,GradeColor(result.Score));
        GUI.Label(badge,$"{result.Score}/100",scoreText);
        GUI.Label(new Rect(panel.x+20f,panel.y+82f,panel.width-40f,25f),result.Reaction,lightText);
        RectFill(new Rect(panel.x+20f,panel.y+111f,panel.width-40f,1f),new Color(.50f,.58f,.55f,.5f));
        GUI.Label(new Rect(panel.x+20f,panel.y+122f,panel.width-40f,18f),"PLATE BREAKDOWN",lightEyebrow);

        Rect feedback=new Rect(panel.x+20f,panel.y+146f,panel.width-40f,panel.height-196f);
        float contentH=smallLight.CalcHeight(new GUIContent(result.Feedback),feedback.width-12f);
        if(contentH<=feedback.height)
            GUI.Label(feedback,result.Feedback,smallLight);
        else
        {
            Vector2 position=GUI.BeginScrollView(feedback,new Vector2(0,scroll),
                new Rect(0,0,feedback.width-18f,contentH));
            scroll=position.y;
            GUI.Label(new Rect(0,0,feedback.width-20f,contentH),result.Feedback,smallLight);
            GUI.EndScrollView();
        }
        RectFill(new Rect(panel.x+20f,panel.yMax-46f,panel.width-40f,1f),new Color(.48f,.54f,.52f,.5f));
        GUI.Label(new Rect(panel.x+20f,panel.yMax-35f,panel.width-40f,22f),
            service.OrderIndex+1==service.OrderCount?"ENTER  VIEW SHIFT RESULTS":"ENTER  NEXT CUSTOMER  ·  FRESH STATION",
            lightEyebrow);
    }

    void DrawSummary(float w,float h,ServiceSession service,IReadOnlyList<Order> tickets)
    {
        float panelW=Mathf.Min(560f,w-24f),panelH=Mathf.Min(390f,h-36f);
        Rect panel=new Rect((w-panelW)*.5f,(h-panelH)*.5f,panelW,panelH);
        GUI.Box(panel,GUIContent.none,dark);
        GUI.Label(new Rect(panel.x+20f,panel.y+18f,panel.width-40f,20f),"COOKER  ·  DAY 01",lightEyebrow);
        GUI.Label(new Rect(panel.x+20f,panel.y+42f,panel.width-155f,40f),"Shift complete",lightTitle);
        Rect grade=new Rect(panel.xMax-124f,panel.y+20f,104f,68f);
        RectFill(grade,GradeColor(service.AverageScore));
        GUI.Label(grade,$"{service.AverageScore}/100",scoreText);
        GUI.Label(new Rect(panel.x+20f,panel.y+86f,panel.width-40f,24f),
            "Today's average customer score",smallLight);
        int count=service.Results.Count;
        for(int i=0;i<count && i<6;i++)
        {
            float y=panel.y+120f+i*47f;
            var result=service.Results[i];
            string guest=tickets!=null && i<tickets.Count && tickets[i]!=null?tickets[i].customerName:"Guest";
            RectFill(new Rect(panel.x+20f,y,panel.width-40f,42f),new Color(.20f,.25f,.24f,.75f));
            GUI.Label(new Rect(panel.x+30f,y+4f,panel.width-124f,20f),$"{i+1}. {guest}",summaryRow);
            GUI.Label(new Rect(panel.x+30f,y+23f,panel.width-124f,17f),result.Dish,smallLight);
            Rect r=new Rect(panel.xMax-95f,y+4f,66f,34f);
            RectFill(r,GradeColor(result.Score));GUI.Label(r,$"{result.Score}/100",smallScore);
        }
        GUI.Label(new Rect(panel.x+20f,panel.yMax-36f,panel.width-40f,23f),
            "ENTER  START A NEW SHIFT  ·  ESC  MAIN MENU",lightEyebrow);
    }

    public void Dispose()
    {
        foreach(var tex in generated) if(tex) Object.Destroy(tex);
        generated.Clear();
    }
}
