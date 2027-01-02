using System.Collections.Generic;
using Cooker.Campaign;
using UnityEngine;

// Screen-space front-counter presentation on arrival and result; a compact
// projected rear-counter HUD while cooking. Never changes the gameplay camera,
// cursor, input raycasts, recipes or the immutable score snapshot.
public sealed class CustomerPresentation
{
    const string PortraitFolder="CookerArt/Customers/";
    readonly Dictionary<string,Texture2D> portraits=new();
    readonly List<Texture2D> generated=new();
    Texture2D fallback,bubbleTexture,shadowTexture,tailTexture,darkTexture,buttonTexture,buttonHover;
    GUIStyle bubble,shadow,dark,menuButton,eyebrow,dish,request,footer,compactDish,compactRequest,compactFooter,lightEyebrow,
        lightTitle,lightText,smallLight,campaignCompact,scoreText,smallScore,summaryRow,sandboxText,
        frontTitle,frontQuote,frontFeedback,frontScore,frontScoreLabel,frontMasthead,frontNote;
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
    public CustomerLayoutMath.FrontLayout LastFrontLayout { get; private set; }
    public bool ShowingFrontCounter { get; private set; }
    public bool ShowingResultCard { get; private set; }
    public int? VisibleScore { get; private set; }
    public string VisibleDishName { get; private set; }
    public string VisibleReaction { get; private set; }
    public string VisibleFeedback { get; private set; }
    public string VisibleTasteBrief { get; private set; }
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
        compactDish=Text(17,Ink,FontStyle.Bold);
        compactRequest=Text(13,Ink);
        compactFooter=Text(9,new Color(.36f,.31f,.23f),FontStyle.Bold);
        lightEyebrow=Text(12,Muted,FontStyle.Bold);
        lightTitle=Text(25,Light,FontStyle.Bold);
        lightText=Text(16,Light);
        smallLight=Text(13,Muted);
        campaignCompact=Text(11,Muted);
        scoreText=Text(25,Light,FontStyle.Bold,false,TextAnchor.MiddleCenter);
        smallScore=Text(15,Light,FontStyle.Bold,false,TextAnchor.MiddleCenter);
        summaryRow=Text(17,Light,FontStyle.Bold);
        sandboxText=Text(12,Muted,FontStyle.Bold,false,TextAnchor.MiddleCenter);
        frontTitle=Text(34,Light,FontStyle.Bold);
        frontQuote=Text(20,Ink,FontStyle.Normal,true,TextAnchor.MiddleLeft);
        frontFeedback=Text(15,Light);
        frontScore=Text(63,Light,FontStyle.Bold,false,TextAnchor.MiddleCenter);
        frontScoreLabel=Text(14,Light,FontStyle.Bold,false,TextAnchor.MiddleCenter);
        frontMasthead=Text(24,Light,FontStyle.Bold,false);
        frontNote=Text(17,Light);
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
        ClearCampaignDialogue();ClearFront();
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
        ClearCampaignDialogue();ClearFront();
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
                float aspect=portrait.height>0?portrait.width/(float)portrait.height:.78f;
                if (service.Phase==ServicePhase.Arriving || service.Phase==ServicePhase.Judged)
                {
                    LastLayout=default;
                    DrawFrontCounter(service,order,name,portrait,aspect,w,h,arrivalProgress,notice);
                }
                else
                {
                    // Project the existing counter only during actual cooking.
                    Vector3 world=new Vector3(CookerGameFlow.IsDemo&&CookerGameFlow.Demo.StageIndex==0?.70f:1.31f,.05f,.824f);
                    Vector3 screen=Camera.main?Camera.main.WorldToScreenPoint(world):new Vector3(Screen.width*.67f,Screen.height*.76f,1f);
                    float rearY=(Screen.height-screen.y)/s;
                    float anchorX=screen.x/s;
                    bool reveal=service.CampaignArrival!=null&&service.CampaignArrival.IsReveal;
                    CustomerLayoutMath.Layout layout=CustomerLayoutMath.Cooking(w,h,anchorX,rearY,aspect,s,reveal);
                    // Existing held-bottle/container aiming HUD stays visible.
                    if (bottles==null) bottles=Object.FindObjectsByType<LiquidPourer>(FindObjectsSortMode.None);
                    foreach(var bottle in bottles)
                        if (bottle && bottle.IsHeld)
                        {
                            layout=CustomerLayoutMath.ReserveTopStrip(layout,39f/s);
                            break;
                        }
                    if(!grab)grab=Object.FindAnyObjectByType<GrabController>();
                    if(grab && ((grab.HeldItem&&grab.HeldItem.GetComponent<MixJar>()) ||
                        (!grab.Holding && Camera.main && Physics.Raycast(Camera.main.ScreenPointToRay(grab.Pointer),
                            out RaycastHit ingredientHit,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                            ingredientHit.collider.GetComponent<MixJar>())))
                        layout=CustomerLayoutMath.ReserveTopStrip(layout,39f/s);
                    LastLayout=layout;
                    DrawCustomer(service,order,name,portrait,layout,notice);
                    if(reveal) DrawCampaignDialogue(service.CampaignArrival,layout.Note);
                    scroll=0f;
                }
            }
            else
            {
                LastLayout=default;UsingFallbackPortrait=false;ShowingDisappointedPortrait=false;
                DrawSummary(w,h,service,tickets);
            }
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

    void ClearFront()
    {
        ShowingFrontCounter=false;ShowingResultCard=false;LastFrontLayout=default;
        VisibleScore=null;VisibleDishName=null;VisibleReaction=null;VisibleFeedback=null;VisibleTasteBrief=null;
    }

    static string CompactReveal(CampaignArrival arrival)
    {
        SpyObservation fact=arrival.RevealedObservations[0];
        foreach(var observed in arrival.RevealedObservations)
            if(observed.Evidence.IsMistake){fact=observed;break;}
        return "AI observers recorded "+fact.Evidence.Description+". Next: a cook-off.";
    }

    // Cooking only: never put a story caption in the native FoodInfo/F1 column.
    // The full owner reveal has already been shown on the front counter.
    void DrawCampaignDialogue(CampaignArrival arrival,Rect panel)
    {
        if (arrival==null || !arrival.IsReveal || panel.width<120f || panel.height<56f) return;
        const float header=24f,padding=8f;
        float innerWidth=panel.width-2f*padding;
        string dialogue=arrival.Dialogue;
        var body=smallLight;
        if(body.CalcHeight(new GUIContent(dialogue),innerWidth)>panel.height-header-padding)
            dialogue=CompactReveal(arrival);
        if(body.CalcHeight(new GUIContent(dialogue),innerWidth)>panel.height-header-padding)
            body=campaignCompact;
        GUI.Box(panel,GUIContent.none,dark);
        GUI.Label(new Rect(panel.x+padding,panel.y+5f,innerWidth,16f),"OWNER REVEAL",lightEyebrow);
        GUI.Label(new Rect(panel.x+padding,panel.y+header,innerWidth,panel.height-header-4f),dialogue,body);
        VisibleCampaignDialogue=dialogue;
        ShowingCampaignReveal=true;
        CampaignDialogueRect=panel;
    }

    // Original warm charcoal/terracotta dining room, drawn entirely using
    // Cooker colours and existing game portraits. No imported reference art.
    void DrawFrontRoom(CustomerLayoutMath.FrontLayout l,float w,float h)
    {
        RectFill(new Rect(0,0,w,h),new Color(.07f,.085f,.085f));
        Rect stage=l.Stage;
        RectFill(stage,new Color(.15f,.21f,.20f));
        // A panelled restaurant wall and two inset brass-framed panes.
        RectFill(new Rect(stage.x+12f,stage.y+12f,stage.width-24f,l.Counter.y-stage.y-12f),new Color(.26f,.34f,.30f));
        float paneTop=stage.y+74f,paneH=l.Counter.y-paneTop-14f;
        for(int i=0;i<2;i++)
        {
            float px=stage.x+34f+i*stage.width*.245f,pw=stage.width*.215f;
            RectFill(new Rect(px-4f,paneTop-4f,pw+8f,paneH+8f),new Color(.47f,.33f,.20f));
            RectFill(new Rect(px,paneTop,pw,paneH),new Color(.11f,.19f,.19f));
            RectFill(new Rect(px+5f,paneTop+5f,pw-10f,paneH*.52f),new Color(.19f,.29f,.27f));
            RectFill(new Rect(px+pw*.5f-2f,paneTop,4f,paneH),new Color(.50f,.37f,.23f));
            RectFill(new Rect(px,paneTop+paneH*.52f,pw,4f),new Color(.50f,.37f,.23f));
        }
        RectFill(new Rect(stage.x+16f,stage.y+60f,stage.width-32f,2f),new Color(.67f,.48f,.27f));
        GUI.Label(l.Header,"COOKER  /  THE COUNTER",frontMasthead);
    }

    void DrawFrontCounter(ServiceSession service,Order order,string name,Texture2D portrait,float aspect,float w,float h,float progress,string notice)
    {
        bool judged=service.Phase==ServicePhase.Judged;
        PlateResult result=judged?service.LastResult:null;
        if(judged&&result==null)return;
        var l=CustomerLayoutMath.Front(w,h,aspect);
        LastFrontLayout=l;ShowingFrontCounter=true;ShowingResultCard=judged;
        DrawFrontRoom(l,w,h);
        // Customer is behind the physical-looking counter. Animate entry only;
        // judged results use the original happy/disappointed portrait variant.
        Rect person=l.Portrait;
        float ease=judged?1f:1f-Mathf.Pow(1f-Mathf.Clamp01(progress),3f);
        person.x-=14f*(1f-ease);
        Color previous=GUI.color;
        GUI.color=new Color(1f,1f,1f,Mathf.Lerp(.45f,1f,ease));
        GUI.DrawTexture(person,portrait,ScaleMode.ScaleToFit,true);
        GUI.color=previous;
        // Counter surface is drawn after the waist-up portrait; card and grade
        // sit on/above it without a fabricated dish image, tip or subscore.
        RectFill(l.Counter,new Color(.24f,.15f,.10f));
        RectFill(new Rect(l.Counter.x,l.Counter.y,l.Counter.width,12f),new Color(.68f,.47f,.28f));
        RectFill(new Rect(l.Counter.x,l.Counter.y+12f,l.Counter.width,5f),new Color(.39f,.25f,.15f));
        RectFill(new Rect(l.Counter.x+12f,l.Counter.yMax-16f,l.Counter.width-24f,2f),new Color(.50f,.33f,.19f));
        Rect shade=l.Card;shade.x+=5f;shade.y+=6f;
        GUI.Box(shade,GUIContent.none,shadow);GUI.Box(l.Card,GUIContent.none,dark);
        GUI.Label(new Rect(l.Title.x,l.Card.y+18f,l.Title.width,20f),
            (judged?"SERVICE RESULT":"ORDER AT THE COUNTER")+"  ·  "+name.ToUpperInvariant(),lightEyebrow);
        string title=judged?result.Dish:(string.IsNullOrWhiteSpace(order.dishName)?"Your order":order.dishName);
        VisibleDishName=title;
        GUI.Label(l.Title,title,frontTitle);
        // Visible spoken request or the true plate reaction in a separate bubble.
        GUI.DrawTexture(new Rect(l.Speech.x-15f,l.Speech.y+30f,22f,25f),tailTexture);
        GUI.Box(l.Speech,GUIContent.none,bubble);
        var speechRect=new Rect(l.Speech.x+15f,l.Speech.y+12f,l.Speech.width-30f,l.Speech.height-24f);
        string speech=judged?result.Reaction:order.DisplayRequest;
        VisibleTasteBrief=order.HasTasteBrief?order.TasteBrief:null;
        GUI.Label(speechRect,speech,!judged&&order.HasTasteBrief?FitTasteText(frontQuote,speech,speechRect):frontQuote);
        if(judged)
        {
            VisibleScore=result.Score;VisibleReaction=result.Reaction;VisibleFeedback=result.Feedback;
            GUI.Box(l.Score,GUIContent.none,dark);
            RectFill(new Rect(l.Score.x+5f,l.Score.y+10f,6f,l.Score.height-20f),GradeColor(result.Score));
            GUI.Label(new Rect(l.Score.x+12f,l.Score.y+2f,l.Score.width-24f,74f),$"{result.Score}/100",frontScore);
            GUI.Label(new Rect(l.Score.x+12f,l.Score.y+78f,l.Score.width-24f,20f),"CUSTOMER SCORE",frontScoreLabel);
            GUI.Label(new Rect(l.Detail.x,l.Detail.y-23f,l.Detail.width,19f),"PLATE BREAKDOWN  ·  ACTUAL EVALUATION",lightEyebrow);
            DrawFrontFeedback(l.Detail,result.Feedback);
            GUI.Label(l.Footer,CookerGameFlow.IsDemo
                ? (!string.IsNullOrEmpty(notice)?notice:(service.OrderIndex+1==service.OrderCount?"ENTER  FINISH DEMO  ·  R RETRY":"ENTER  CONTINUE  ·  R RETRY"))
                : service.OrderIndex+1==service.OrderCount?"ENTER   VIEW SHIFT RESULTS":"ENTER   NEXT CUSTOMER",lightEyebrow);
        }
        else
        {
            // Big authored order ticket on the counter, no fabricated scores.
            GUI.Box(l.Score,GUIContent.none,dark);
            GUI.Label(new Rect(l.Score.x+12f,l.Score.y+12f,l.Score.width-24f,38f),$"ORDER {service.OrderIndex+1:00} / {service.OrderCount:00}",frontMasthead);
            GUI.Label(new Rect(l.Score.x+12f,l.Score.y+55f,l.Score.width-24f,30f),"ENTER TO ACCEPT",lightEyebrow);
            var arrival=service.CampaignArrival;
            if(arrival!=null && (arrival.IsReveal||arrival.TicketIndex<=1))
            {
                GUI.Label(new Rect(l.Detail.x,l.Detail.y-23f,l.Detail.width,19f),arrival.IsReveal?"THE OWNER  ·  REVEAL":"CUSTOMER NOTE",lightEyebrow);
                GUI.Label(l.Detail,arrival.Dialogue,frontNote);
                VisibleCampaignDialogue=arrival.Dialogue;ShowingCampaignReveal=arrival.IsReveal;CampaignDialogueRect=l.Detail;
            }
            else if(CookerGameFlow.IsDemo)
            {
                GUI.Label(new Rect(l.Detail.x,l.Detail.y-23f,l.Detail.width,19f),"KITCHEN UNLOCK",lightEyebrow);
                GUI.Label(l.Detail,CookerGameFlow.Demo.Stage.UnlockMessage,frontNote);
            }
            else GUI.Label(l.Detail,"A fresh order, prepared to the customer's request.",frontNote);
            GUI.Label(l.Footer,"ENTER TO START COOKING   ·   OR WAIT",lightEyebrow);
            scroll=0f;
        }
    }

    void DrawFrontFeedback(Rect feedback,string text)
    {
        float contentH=frontFeedback.CalcHeight(new GUIContent(text),feedback.width);
        if(contentH<=feedback.height)GUI.Label(feedback,text,frontFeedback);
        else
        {
            float contentWidth=feedback.width-20f;
            contentH=frontFeedback.CalcHeight(new GUIContent(text),contentWidth);
            Vector2 position=GUI.BeginScrollView(feedback,new Vector2(0,scroll),new Rect(0,0,contentWidth,contentH));
            scroll=position.y;
            GUI.Label(new Rect(0,0,contentWidth,contentH),text,frontFeedback);
            GUI.EndScrollView();
        }
    }

    // Preserve legacy typography; only extended taste briefs may need a
    // smaller font to remain readable in the established cooking-safe HUD.
    static GUIStyle FitTasteText(GUIStyle original,string text,Rect bounds)
    {
        var content=new GUIContent(text);
        if(original.CalcHeight(content,bounds.width)<=bounds.height)return original;
        var fit=new GUIStyle(original);
        while(fit.fontSize>10&&fit.CalcHeight(content,bounds.width)>bounds.height)fit.fontSize--;
        return fit;
    }

    void DrawCustomer(ServiceSession service,Order order,string name,Texture2D portrait,
                      CustomerLayoutMath.Layout layout,string notice)
    {
        Rect p=layout.Portrait,r=layout.Bubble;
        GUI.DrawTexture(p,portrait,ScaleMode.ScaleToFit,true);
        string heading=string.IsNullOrWhiteSpace(order.dishName)?"Your order":order.dishName;
        string spoken=order.DisplayRequest;
        VisibleTasteBrief=order.HasTasteBrief?order.TasteBrief:null;
        string foot=string.IsNullOrEmpty(notice)?"ENTER  SERVE  ·  BACKSPACE  RESTART":notice;
        // Speech stays within rear band; long requests wrap naturally.
        bool compact=r.width<265f;
        var dishStyle=compact?compactDish:dish;
        var requestStyle=compact?compactRequest:request;
        var footerStyle=compact?compactFooter:footer;
        float needed=54f+requestStyle.CalcHeight(new GUIContent(spoken),Mathf.Max(1f,r.width-26f))+28f;
        float h=Mathf.Min(r.height,Mathf.Max(106f,needed));
        r.height=h;
        Rect shade=r;shade.x+=3f;shade.y+=4f;
        GUI.Box(shade,GUIContent.none,shadow);
        GUI.DrawTexture(new Rect(r.x-17f,r.y+Mathf.Min(40f,r.height*.37f),23f,24f),tailTexture);
        GUI.Box(r,GUIContent.none,bubble);
        GUI.Label(new Rect(r.x+13f,r.y+9f,r.width-26f,17f),
            $"{name.ToUpperInvariant()}   ·   ORDER {service.OrderIndex+1}/{service.OrderCount}",eyebrow);
        GUI.Label(new Rect(r.x+13f,r.y+26f,r.width-26f,29f),heading,dishStyle);
        var spokenRect=new Rect(r.x+13f,r.y+56f,r.width-26f,Mathf.Max(20f,r.height-78f));
        GUI.Label(spokenRect,spoken,order.HasTasteBrief?FitTasteText(requestStyle,spoken,spokenRect):requestStyle);
        GUI.Label(new Rect(r.x+13f,r.yMax-19f,r.width-26f,18f),foot,footerStyle);
    }

    void DrawSummary(float w,float h,ServiceSession service,IReadOnlyList<Order> tickets)
    {
        float panelW=Mathf.Min(560f,w-24f),panelH=Mathf.Min(CookerGameFlow.IsDemo?440f:390f,h-36f);
        Rect panel=new Rect((w-panelW)*.5f,(h-panelH)*.5f,panelW,panelH);
        GUI.Box(panel,GUIContent.none,dark);
        GUI.Label(new Rect(panel.x+20f,panel.y+18f,panel.width-40f,20f),CookerGameFlow.IsDemo?"COOKER  ·  DEMO":CookerGameFlow.IsTasteChallenge?"COOKER  ·  TASTE CHALLENGE":"COOKER  ·  DAY 01",lightEyebrow);
        GUI.Label(new Rect(panel.x+20f,panel.y+42f,panel.width-155f,40f),CookerGameFlow.IsDemo?"Demo complete":"Shift complete",lightTitle);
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
        if(CookerGameFlow.IsDemo)
        {
            var hook=CookerGameFlow.Demo.FinishHook;
            var hookRect=new Rect(panel.x+20f,panel.y+270f,panel.width-40f,Mathf.Max(28f,panel.height-310f));
            GUI.Label(hookRect,hook,FitTasteText(frontNote,hook,hookRect));
        }
        GUI.Label(new Rect(panel.x+20f,panel.yMax-36f,panel.width-40f,23f),
            CookerGameFlow.IsDemo?"ENTER  REPLAY DEMO  ·  ESC  MAIN MENU":"ENTER  START A NEW SHIFT  ·  ESC  MAIN MENU",lightEyebrow);
    }

    public void Dispose()
    {
        foreach(var tex in generated) if(tex) Object.Destroy(tex);
        generated.Clear();
    }
}
