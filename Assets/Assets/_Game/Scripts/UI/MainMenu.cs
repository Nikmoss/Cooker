using UnityEngine;
using UnityEngine.InputSystem;

// Native, offline main menu; uses the same lightweight IMGUI approach as the
// kitchen HUD. Mouse and keyboard are read from the project's active Input
// System directly, so the menu does not need a legacy-input EventSystem.
[DisallowMultipleComponent]
public sealed class MainMenu : MonoBehaviour
{
    enum Page { Home, Recipes, Controls, Quit }
    Page page = Page.Home;
    int selected, recipeIndex, quitIndex;
    const int RecipeGroupSize=9;
    int RecipeGroup=>recipeIndex/RecipeGroupSize;
    int RecipeStart=>RecipeGroup*RecipeGroupSize;
    int RecipeEnd=>Mathf.Min(CookerRecipeBook.Entries.Length,RecipeStart+RecipeGroupSize);
    int RecipeGroupCount=>Mathf.CeilToInt(CookerRecipeBook.Entries.Length/(float)RecipeGroupSize);
    bool transitioning;

    static readonly string[] Titles = { "Demo", "Campaign", "Free cooking", "Taste challenge", "Recipe book", "Controls", "Quit" };
    static readonly string[] Subtitles =
    {
        "Your first three customers. Unlock the kitchen.",
        "Take orders. Perfect every plate.",
        "Your own station, your own pace.",
        "Two customers, two real flavor briefs.",
        "Ingredients, dishes and techniques.",
        "Learn the tools of the kitchen.",
        "Leave the kitchen."
    };

    static readonly Color Ink = new Color(.07f,.065f,.058f,1);
    static readonly Color Panel = new Color(.095f,.086f,.073f,.97f);
    static readonly Color Row = new Color(.125f,.112f,.091f,.93f);
    static readonly Color RowFocused = new Color(.20f,.164f,.112f,.98f);
    static readonly Color Brass = new Color(.87f,.67f,.42f,1);
    static readonly Color BrassMuted = new Color(.48f,.36f,.225f,1);
    static readonly Color Ivory = new Color(.97f,.935f,.86f,1);
    static readonly Color Muted = new Color(.80f,.76f,.68f,1);
    static readonly Color Quiet = new Color(.65f,.61f,.54f,1);

    Texture2D backdrop, fallbackBackdrop, scrim;
    Font serif;
    GUIStyle hero, title, kicker, rowTitle, body, detail, note, keyStyle, rightText, stepNumber;

    struct Layout
    {
        public readonly float Scale, W, H, Left, Top;
        public readonly Rect PageRect;
        public Layout(float width, float height)
        {
            // Fixed virtual layout with aspect-ratio-aware letterboxing; the
            // smallest dimension owns scaling, not separate X/Y stretches.
            Scale = Mathf.Max(.001f, Mathf.Min(width / 1100f, height / 720f));
            W = width / Scale; H = height / Scale;
            Left = Mathf.Clamp(W * .065f, 62f, 100f);
            Top = (H - 720f) * .5f;
            PageRect = new Rect((W-1040f)*.5f,(H-670f)*.5f,1040f,670f);
        }
        public Rect HomeRow(int i) => new Rect(Left, Top+205f+i*58f, 515f, 54f);
        public Rect RecipeTab(int i) => new Rect(PageRect.x+24f+i*148f,PageRect.y+123f,146f,31f);
        public Rect RecipeRow(int i) => new Rect(PageRect.x+24f,PageRect.y+164f+i*44f,294f,40f);
        public Rect Back => new Rect(PageRect.x+24f,PageRect.yMax-52f,160f,34f);
        public Rect Previous => new Rect(PageRect.xMax-250f,PageRect.yMax-52f,110f,34f);
        public Rect Next => new Rect(PageRect.xMax-130f,PageRect.yMax-52f,106f,34f);
        public Rect Dialog => new Rect((W-510f)*.5f,(H-250f)*.5f,510f,250f);
        public Rect QuitButton(int i) => new Rect(Dialog.x+28f+i*232f,Dialog.yMax-71f,220f,43f);
    }

    Layout CurrentLayout => new Layout(Screen.width,Screen.height);

    // Useful, read-only state for diagnostics and genuine input playtests.
    public string CurrentPage => page.ToString();
    public int SelectedItem => page==Page.Recipes?recipeIndex:page==Page.Quit?quitIndex:selected;
    public int SelectedRecipeGroup=>RecipeGroup;

    void Awake()
    {
        CookerGameFlow.EnterMenu();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        backdrop = Resources.Load<Texture2D>("CookerArt/MenuBackdrop");
        if (!backdrop) fallbackBackdrop = MakeBackdrop();
        scrim = MakeScrim();
        // OS serif is optional; the ordinary GUI font remains the fallback.
        serif = Font.CreateDynamicFontFromOSFont(
            new[] { "Georgia", "Times New Roman", "Liberation Serif", "DejaVu Serif" }, 70);
    }

    void Update()
    {
        if (transitioning) return;
        Layout l=CurrentLayout;
        var k=Keyboard.current;
        var mouse=Mouse.current;
        bool escape=k!=null && k.escapeKey.wasPressedThisFrame;
        bool enter=k!=null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame ||
                              k.spaceKey.wasPressedThisFrame);
        bool prev=k!=null && (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame ||
                              k.leftArrowKey.wasPressedThisFrame);
        bool next=k!=null && (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame ||
                              k.rightArrowKey.wasPressedThisFrame);
        if(k!=null && k.tabKey.wasPressedThisFrame)
        {
            bool shift=k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            if(shift)prev=true;else next=true;
        }

        Vector2 point=mouse==null?new Vector2(-1,-1):MousePoint(mouse,l);
        bool click=mouse!=null && mouse.leftButton.wasPressedThisFrame;
        bool motion=mouse!=null && mouse.delta.ReadValue().sqrMagnitude>.01f;

        switch(page)
        {
            case Page.Home:
                if(prev)selected=Wrap(selected-1,Titles.Length);
                if(next)selected=Wrap(selected+1,Titles.Length);
                for(int i=0;i<Titles.Length;i++)
                {
                    if(!l.HomeRow(i).Contains(point))continue;
                    if(motion || click)selected=i;
                    if(click){ActivateHome(i);return;}
                }
                if(enter)ActivateHome(selected);
                else if(escape)OpenQuit();
                break;
            case Page.Recipes:
                if(escape){BackHome();return;}
                int count=CookerRecipeBook.Entries.Length;
                if(prev)recipeIndex=Wrap(recipeIndex-1,count);
                if(next)recipeIndex=Wrap(recipeIndex+1,count);
                if(k!=null && k.homeKey.wasPressedThisFrame)recipeIndex=0;
                if(k!=null && k.endKey.wasPressedThisFrame)recipeIndex=count-1;
                if(k!=null&&k.pageDownKey.wasPressedThisFrame)recipeIndex=Mathf.Min(count-1,(RecipeGroup+1)*RecipeGroupSize);
                if(k!=null&&k.pageUpKey.wasPressedThisFrame)recipeIndex=Mathf.Max(0,(RecipeGroup-1)*RecipeGroupSize);
                if(click)
                {
                    if(l.Back.Contains(point)){BackHome();return;}
                    if(l.Previous.Contains(point)){recipeIndex=Wrap(recipeIndex-1,count);return;}
                    if(l.Next.Contains(point)){recipeIndex=Wrap(recipeIndex+1,count);return;}
                    for(int i=0;i<RecipeGroupCount;i++)
                        if(l.RecipeTab(i).Contains(point)){recipeIndex=i*RecipeGroupSize;return;}
                    for(int i=RecipeStart;i<RecipeEnd;i++)
                        if(l.RecipeRow(i-RecipeStart).Contains(point)){recipeIndex=i;return;}
                }
                if(enter)recipeIndex=Wrap(recipeIndex+1,count);
                break;
            case Page.Controls:
                if(escape || enter || (click&&l.Back.Contains(point)))BackHome();
                break;
            case Page.Quit:
                if(escape){BackHome();return;}
                if(prev || next)quitIndex=1-quitIndex;
                for(int i=0;i<2;i++)
                    if(l.QuitButton(i).Contains(point))
                    {
                        if(motion||click)quitIndex=i;
                        if(click){ConfirmQuit(i);return;}
                    }
                if(enter)ConfirmQuit(quitIndex);
                break;
        }
    }

    static int Wrap(int i,int length)=>(i%length+length)%length;
    static Vector2 MousePoint(Mouse m,Layout l)
    {
        Vector2 p=m.position.ReadValue();
        return new Vector2(p.x/l.Scale,(Screen.height-p.y)/l.Scale);
    }

    void ActivateHome(int i)
    {
        switch(i)
        {
            case 0: transitioning=true;CookerGameFlow.StartDemo();break;
            case 1: transitioning=true;CookerGameFlow.StartCampaign();break;
            case 2: transitioning=true;CookerGameFlow.StartFreeCooking();break;
            case 3: transitioning=true;CookerGameFlow.StartTasteChallenge();break;
            case 4: page=Page.Recipes;recipeIndex=0;break;
            case 5: page=Page.Controls;break;
            case 6: OpenQuit();break;
        }
    }

    void OpenQuit(){page=Page.Quit;quitIndex=0;}
    void BackHome(){page=Page.Home;}
    void ConfirmQuit(int i)
    {
        if(i==0){BackHome();return;}
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying=false;
#else
        Application.Quit();
#endif
    }

    void EnsureStyles()
    {
        if(hero!=null)return;
        hero=Style(78,Ivory,FontStyle.Normal,TextAnchor.MiddleLeft,false,serif);
        title=Style(46,Ivory,FontStyle.Normal,TextAnchor.MiddleLeft,false,serif);
        kicker=Style(14,Brass,FontStyle.Bold,TextAnchor.MiddleLeft);
        rowTitle=Style(25,Ivory,FontStyle.Bold,TextAnchor.MiddleLeft);
        body=Style(18,Ivory,FontStyle.Normal,TextAnchor.UpperLeft,true);
        detail=Style(17,Muted,FontStyle.Normal,TextAnchor.MiddleLeft);
        note=Style(15,Muted,FontStyle.Normal,TextAnchor.UpperLeft,true);
        keyStyle=Style(15,Brass,FontStyle.Bold,TextAnchor.MiddleCenter);
        rightText=Style(16,Quiet,FontStyle.Normal,TextAnchor.MiddleRight);
        stepNumber=Style(22,Brass,FontStyle.Bold,TextAnchor.MiddleCenter);
    }

    static GUIStyle Style(int size,Color color,FontStyle style,TextAnchor anchor,bool wrap=false,Font font=null)
    {
        var s=new GUIStyle(GUI.skin.label)
        {
            fontSize=size,fontStyle=style,alignment=anchor,wordWrap=wrap,
            padding=new RectOffset(0,0,0,0),margin=new RectOffset(0,0,0,0)
        };
        s.normal.textColor=color;
        if(font)s.font=font;
        return s;
    }

    static void Fill(Rect r,Color color)
    {
        Color old=GUI.color;GUI.color=color;
        GUI.DrawTexture(r,Texture2D.whiteTexture);
        GUI.color=old;
    }
    static void Line(Rect r,Color color)=>Fill(r,color);
    static void Outline(Rect r,Color color,float width=1f)
    {
        Fill(new Rect(r.x,r.y,r.width,width),color);
        Fill(new Rect(r.x,r.yMax-width,r.width,width),color);
        Fill(new Rect(r.x,r.y,width,r.height),color);
        Fill(new Rect(r.xMax-width,r.y,width,r.height),color);
    }

    void OnGUI()
    {
        EnsureStyles();
        // Only repaint; hit testing is explicit and independent of IMGUI events.
        if(Event.current.type!=EventType.Repaint)return;
        Layout l=CurrentLayout;
        var old=GUI.matrix;Color oldColor=GUI.color;
        GUI.matrix=Matrix4x4.Scale(new Vector3(l.Scale,l.Scale,1));
        GUI.color=Color.white;
        Rect all=new Rect(0,0,l.W,l.H);
        Fill(all,Ink);
        GUI.DrawTexture(all,backdrop?backdrop:fallbackBackdrop,ScaleMode.ScaleAndCrop,false);
        GUI.DrawTexture(all,scrim,ScaleMode.StretchToFill,true);
        if(page==Page.Home || page==Page.Quit)DrawHome(l);
        else if(page==Page.Recipes)DrawRecipeBook(l);
        else DrawControls(l);
        if(page==Page.Quit)DrawQuit(l);
        GUI.matrix=old;GUI.color=oldColor;
    }

    void DrawHome(Layout l)
    {
        float x=l.Left, top=l.Top;
        GUI.Label(new Rect(x,top+42f,515f,22f),"COOKING SIMULATOR  /  THE WORKSTATION",kicker);
        Line(new Rect(x,top+71f,53f,2f),Brass);
        GUI.Label(new Rect(x,top+76f,600f,88f),"COOKER",hero);
        GUI.Label(new Rect(x,top+166f,515f,30f),"The craft is in your hands.",detail);
        var mouse=Mouse.current;
        Vector2 m=mouse==null?new Vector2(-1,-1):MousePoint(mouse,l);
        for(int i=0;i<Titles.Length;i++)
        {
            Rect r=l.HomeRow(i);
            bool focus=selected==i,hover=r.Contains(m);
            Fill(r,focus||hover?RowFocused:Row);
            Outline(r,focus?Brass:hover?BrassMuted:new Color(.37f,.31f,.23f,.65f),focus?1.8f:1f);
            if(focus)Fill(new Rect(r.x,r.y,4f,r.height),Brass);
            GUI.Label(new Rect(r.x+18f,r.y+1f,430f,28f),Titles[i],rowTitle);
            GUI.Label(new Rect(r.x+19f,r.y+28f,432f,24f),Subtitles[i],detail);
            if(focus)GUI.Label(new Rect(r.xMax-46f,r.y+2f,32f,50f),">",stepNumber);
        }
        Line(new Rect(x,top+623f,515f,1f),BrassMuted);
        GUI.Label(new Rect(x,top+635f,515f,27f),"↑ ↓  /  Tab select     Enter confirm     Esc quit",detail);
        GUI.Label(new Rect(x,top+673f,515f,23f),"COOKER  •  PLAYTEST",kicker);
        GUI.Label(new Rect(l.W-330f,l.H-48f,280f,24f),"THE ART OF COOKING",rightText);
    }

    void DrawPageFrame(Layout l,string eyebrow,string heading,string subtitle)
    {
        Fill(new Rect(0,0,l.W,l.H),new Color(.025f,.022f,.018f,.50f));
        Rect p=l.PageRect;
        Fill(p,Panel);Outline(p,BrassMuted);
        Fill(new Rect(p.x,p.y, p.width,3f),Brass);
        GUI.Label(new Rect(p.x+25f,p.y+18f,p.width-50f,20f),eyebrow,kicker);
        GUI.Label(new Rect(p.x+24f,p.y+40f,p.width-48f,48f),heading,title);
        GUI.Label(new Rect(p.x+25f,p.y+88f,p.width-50f,22f),subtitle,detail);
        Line(new Rect(p.x+24f,p.y+112f,p.width-48f,1f),BrassMuted);
    }

    void SmallButton(Rect r,string text,bool focus=false)
    {
        var mouse=Mouse.current;
        bool hover=mouse!=null && r.Contains(MousePoint(mouse,CurrentLayout));
        Fill(r,focus||hover?RowFocused:Row);
        Outline(r,focus||hover?Brass:BrassMuted);
        GUI.Label(r,text,keyStyle);
    }

    void DrawRecipeBook(Layout l)
    {
        DrawPageFrame(l,"THE KITCHEN HANDBOOK","Recipe book","Techniques, indicators and tested game targets.");
        Rect p=l.PageRect;
        for(int i=0;i<RecipeGroupCount;i++)
            SmallButton(l.RecipeTab(i),i==0?"FOUNDATIONS":"MIXING & PREP",i==RecipeGroup);
        for(int i=RecipeStart;i<RecipeEnd;i++)
        {
            Rect r=l.RecipeRow(i-RecipeStart);bool focus=i==recipeIndex;
            Fill(r,focus?RowFocused:Row);
            Outline(r,focus?Brass:BrassMuted,focus?1.5f:1f);
            if(focus)Fill(new Rect(r.x,r.y,3f,r.height),Brass);
            GUI.Label(new Rect(r.x+13f,r.y+1f,r.width-24f,r.height-2f),CookerRecipeBook.Entries[i].Name,detail);
        }

        float cx=p.x+344f, cw=p.width-370f, y=p.y+121f;
        Line(new Rect(p.x+331f,p.y+121f,1f,p.height-192f),BrassMuted);
        var entry=CookerRecipeBook.Entries[recipeIndex];
        GUI.Label(new Rect(cx,y,cw,22f),entry.Badge,kicker);y+=23f;
        GUI.Label(new Rect(cx,y,cw,44f),entry.Name,title);y+=46f;
        float descHeight=body.CalcHeight(new GUIContent(entry.Description),cw);
        GUI.Label(new Rect(cx,y,cw,descHeight),entry.Description,body);y+=descHeight+15f;
        Fill(new Rect(cx,y,cw,65f),new Color(.18f,.144f,.095f,.75f));
        GUI.Label(new Rect(cx+10f,y+4f,cw-20f,20f),"GAME TARGET",kicker);
        GUI.Label(new Rect(cx+10f,y+25f,cw-20f,38f),entry.Target,note);
        y+=77f;
        for(int j=0;j<entry.Steps.Length;j++)
        {
            float height=Mathf.Max(28f,body.CalcHeight(new GUIContent(entry.Steps[j]),cw-46f));
            GUI.Label(new Rect(cx,y,36f,30f),(j+1).ToString("00"),stepNumber);
            GUI.Label(new Rect(cx+44f,y+2f,cw-44f,height),entry.Steps[j],body);
            y+=height+12f;
        }
        float noteHeight=note.CalcHeight(new GUIContent(entry.Note),cw-18f);
        // Keep the footer clear; recipe entries are short enough to fit and
        // text metrics adapt to the selected installed font.
        float footY=p.yMax-66f;
        float boxY=Mathf.Min(y+2f,footY-noteHeight-15f);
        Fill(new Rect(cx,boxY,cw,noteHeight+14f),Row);
        GUI.Label(new Rect(cx+9f,boxY+7f,cw-18f,noteHeight),entry.Note,note);

        SmallButton(l.Back,"<  BACK");
        SmallButton(l.Previous,"<  PREV");
        SmallButton(l.Next,"NEXT  >");
        GUI.Label(new Rect(p.x+204f,p.yMax-49f,560f,30f),
            $"{recipeIndex+1}/{CookerRecipeBook.Entries.Length}   •   Game targets only, not real-food safety guidance.",note);
    }

    static readonly string[,] PrepKeys=
    {
        {"LMB","Pick up or drop; rest food in a prep tray to coat."},
        {"Shift + LMB","Gather neighboring pieces of the same ingredient."},
        {"Scroll","Adjust the height of a held object."},
        {"RMB • move","Free rotate a single item; rotate held groups."},
        {"Q / E • F","Turn by 90°; F flips the held item."},
        {"R • C • Ctrl","Set knife direction, cut, or make a precise free cut."},
        {"Space / G","Pour, plate or tip basket; G fills scoop / spoon."},
        {"Shift/Ctrl + X","Separate white / yolk into the large bowl; retain the other."},
        {"P • 1/2/3","P portions; held shaker: 1 fine / 2 normal / 3 coarse."},
        {"Esc • click","Release / recapture the kitchen cursor."}
    };
    static readonly string[,] CookKeys=
    {
        {"H J K / O / L","Hobs H/J/K; oven O power, L tray/door (Free Cooking)."},
        {"Shift + H/J/K/O","Cycle hob heat; oven 100 / 140 / 180 / 220°C."},
        {"B (hold)","Baste when shallow hot butter is present."},
        {"X","Crack raw eggs; peel / halve cooked boiled eggs."},
        {"M (hold)","Whisk / stir; drag held plating spoon over sauce."},
        {"N","Start or stop the mixer once the bowl snaps onto its base."},
        {"Enter","Serve the active campaign plate; advance results."},
        {"Backspace","Reset the current station."},
        {"Thermometer / F1","Pick up thermometer and hover to measure; F1 food info."},
        {"- / +","Adjust the gameplay cursor speed (default 2.2x)."}
    };

    void DrawControls(Layout l)
    {
        DrawPageFrame(l,"THE WORKSTATION","Controls","Designed around direct, hands-on cooking.");
        Rect p=l.PageRect;
        DrawKeyColumn(new Rect(p.x+26f,p.y+126f,478f,467f),"PREP & HANDLING",PrepKeys);
        DrawKeyColumn(new Rect(p.x+536f,p.y+126f,478f,467f),"HEAT & SERVICE",CookKeys);
        SmallButton(l.Back,"<  BACK");
        GUI.Label(new Rect(p.x+204f,p.yMax-49f,804f,30f),
            "Use Free Cooking to practice without an active customer ticket. Esc returns from this page.",detail);
    }

    void DrawKeyColumn(Rect r,string caption,string[,] rows)
    {
        GUI.Label(new Rect(r.x,r.y,r.width,23f),caption,kicker);
        for(int i=0;i<rows.GetLength(0);i++)
        {
            Rect row=new Rect(r.x,r.y+31f+i*43f,r.width,39f);
            Fill(row,Row);Outline(row,new Color(.35f,.28f,.20f,.7f));
            Fill(new Rect(row.x+6f,row.y+4f,138f,31f),new Color(.22f,.17f,.11f,.88f));
            GUI.Label(new Rect(row.x+6f,row.y+4f,138f,31f),rows[i,0],keyStyle);
            GUI.Label(new Rect(row.x+155f,row.y+3f,row.width-164f,36f),rows[i,1],note);
        }
    }

    void DrawQuit(Layout l)
    {
        Fill(new Rect(0,0,l.W,l.H),new Color(.02f,.017f,.012f,.75f));
        Rect d=l.Dialog;
        Fill(d,Panel);Outline(d,Brass,1.8f);
        GUI.Label(new Rect(d.x+28f,d.y+24f,d.width-56f,25f),"FINISH SERVICE",kicker);
        GUI.Label(new Rect(d.x+28f,d.y+56f,d.width-56f,52f),"Leave the kitchen?",title);
        GUI.Label(new Rect(d.x+29f,d.y+121f,d.width-58f,36f),"Your next shift will start at the main menu.",body);
        SmallButton(l.QuitButton(0),"KEEP COOKING",quitIndex==0);
        SmallButton(l.QuitButton(1),"QUIT GAME",quitIndex==1);
    }

    static Texture2D MakeScrim()
    {
        const int n=256;var pixels=new Color[n];
        for(int x=0;x<n;x++)
        {
            float u=(float)x/(n-1);
            float a=Mathf.Lerp(.91f,.035f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.30f,.93f,u)));
            pixels[x]=new Color(.042f,.033f,.021f,a);
        }
        var t=new Texture2D(n,1,TextureFormat.RGBA32,false,false)
        { name="Menu charcoal-to-clear scrim",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
        t.SetPixels(pixels);t.Apply(false,true);return t;
    }

    static Texture2D MakeBackdrop()
    {
        // Original abstract food-photography setting, used only until/if a
        // proper CookerArt/MenuBackdrop image is supplied. Fine-grain amber
        // light and concentric plate lines remain available offline.
        const int w=384,h=216;var pixels=new Color32[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            float u=(x+.5f)/w,v=(y+.5f)/h;
            float dx=(u-.76f)*1.78f,dy=v-.48f;
            float distance=Mathf.Sqrt(dx*dx+dy*dy);
            float glow=Mathf.Exp(-3.2f*(dx*dx+dy*dy));
            float ring=Mathf.Exp(-Mathf.Pow((distance-.35f)/.009f,2f))*.075f+
                       Mathf.Exp(-Mathf.Pow((distance-.29f)/.006f,2f))*.035f;
            float grain=((x*29+y*17+x*y*3)%23-11)*.0004f;
            Color c=new Color(.075f,.061f,.044f)+new Color(.19f,.13f,.065f)*glow+
                new Color(.84f,.62f,.35f)*ring+new Color(grain,grain,grain);
            c.a=1;pixels[y*w+x]=c;
        }
        var t=new Texture2D(w,h,TextureFormat.RGBA32,false,false)
        { name="Original menu fallback",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
        t.SetPixels32(pixels);t.Apply(false,true);return t;
    }

    void OnDestroy()
    {
        if(scrim)Destroy(scrim);
        if(fallbackBackdrop)Destroy(fallbackBackdrop);
        if(serif)Destroy(serif);
    }
}
