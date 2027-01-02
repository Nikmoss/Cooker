using System.Collections.Generic;
using System.Linq;
using Cooker.Demo;
using UnityEngine;
using UnityEngine.InputSystem;

// The old first-service coach adapted to the Demo's actual per-customer
// unlocks. It observes food and tools only; cannot grant progress or scores.
public sealed class DemoTutorialCoach:MonoBehaviour
{
    Plate plate;
    Requirement main;
    GrabController grab;
    Pan skillet,fryer;
    FryerBasket basket;
    bool picked,basted,basketLifted,tasted;
    bool f2Held=true,f3Held=true,f4Held=true;
    float nextObservation;
    float core,peak,crustFirst,crustSecond,mainMass,platedMass,cutMass,readyMass,loadedMass;
    int pieces,golden;
    float chili,heat;
    bool chiliEnough,seasoned,combined,collected,saucePlated,hasSweet,hasSour;
    string doseSummary="",sauceSummary="";
    GUIStyle heading,body,reading,small;
    public DemoTutorialProgress Progress {get;private set;}
    public bool Active=>plate&&Progress!=null&&plate.Demo!=null&&plate.Session!=null&&
        plate.Session.Phase==ServicePhase.Cooking&&!Progress.Completed;
    public string Heading=>Progress==null?"":Tip().title;
    public string Instruction=>Progress==null?"":Tip().instruction;
    public string LiveReading=>Progress==null?"":Live();
    public Rect PanelBounds {get;private set;}

    public void Initialize(Plate owner)
    {
        plate=owner;
        if(!plate||plate.Demo==null||plate.ActiveOrder==null){enabled=false;return;}
        Progress=new DemoTutorialProgress(plate.Demo.StageIndex);
        main=plate.ActiveOrder.items?.FirstOrDefault(r=>r!=null&&r.ingredient);
        if(main==null)enabled=false;
    }
    void Start()=>FindTools();
    void FindTools()
    {
        if(!grab)grab=Object.FindAnyObjectByType<GrabController>();
        foreach(var pan in Pan.All)
        {
            if(!pan)continue;
            if(pan.key==Key.H)skillet=pan;
            if(pan.key==Key.K)fryer=pan;
        }
        if(!basket)foreach(var b in FryerBasket.All)if(b){basket=b;break;}
    }
    static bool Edge(bool pressed,ref bool held)
    {
        bool edge=pressed&&!held;held=pressed;return edge;
    }
    void LateUpdate()
    {
        if(Progress==null||!plate||plate.Session==null)return;
        if(plate.Session.Phase==ServicePhase.Judged||plate.Session.Phase==ServicePhase.Finished)
        {Progress.Observe(new DemoTutorialObservation{Served=true});return;}
        if(!Active)return;
        FindTools();
        var keys=Keyboard.current;
        bool toggle=Edge(keys!=null&&keys.f2Key.isPressed,ref f2Held);
        bool prev=Edge(keys!=null&&keys.f3Key.isPressed,ref f3Held);
        bool next=Edge(keys!=null&&keys.f4Key.isPressed,ref f4Held);
        if(grab&&grab.InputActive)
        {
            if(toggle)Progress.ToggleVisible();
            if(Progress.Visible&&prev)Progress.Previous();
            if(Progress.Visible&&next)Progress.Next();
        }
        // Observe brief gestures each frame, then sample the heavier actual
        // recipe measurements at a stable unscaled interval.
        if(grab&&grab.HeldItem)
        {
            var food=grab.HeldItem.GetComponent<FoodState>();
            picked|=food&&food.data==main.ingredient;
            basketLifted|=basket&&grab.HeldItem.gameObject==basket.gameObject;
        }
        if(skillet&&skillet.IsBasting&&FoodState.All.Any(f=>f&&f.data==main.ingredient&&skillet.Contains(f)))basted=true;
        if(Time.unscaledTime<nextObservation)return;
        nextObservation=Time.unscaledTime+.15f;
        Progress.Observe(ObserveFood());
    }
    public void MarkTasted()
    {
        if(Progress==null||!Active)return;
        var state=ObserveFood();
        // A legitimate taste of cooked fries before any sauce was plated
        // does not prematurely skip guidance on the finished sweet/sour dish.
        tasted|=state.MainPlated&&(Progress.Stage!=2||state.SaucePlated);
        state.Tasted=tasted;Progress.Observe(state);
    }
    public void MarkServed()
    {
        if(Progress!=null)Progress.Observe(new DemoTutorialObservation{Served=true});
    }

    static int Pair(FoodState food)
    {
        int best=0;
        for(int i=2;i<6;i+=2)
            if(Mathf.Min(food.browning[i],food.browning[i+1])>Mathf.Min(food.browning[best],food.browning[best+1]))best=i;
        return best;
    }
    float Dose(FoodState food,SeasoningData seasoning,int side)
    {
        if(main.bothSides)return food.Level(seasoning,Pair(food)+side);
        float value=0;for(int i=0;i<6;i++)value+=food.Level(seasoning,i);return value;
    }
    bool Seasoned(FoodState food)
    {
        if(main.seasonings==null)return true;
        foreach(var need in main.seasonings)
        {
            if(need==null||!need.seasoning)continue;
            // Adequate technique is recognized even if someone overshoots;
            // the actual dose target range still appears in live readings.
            if(Dose(food,need.seasoning,0)<need.min||main.bothSides&&Dose(food,need.seasoning,1)<need.min)return false;
        }
        return true;
    }
    string DoseSummary(IReadOnlyList<FoodState> foods)
    {
        if(main.seasonings==null||main.seasonings.Length==0)return "";
        var words=new List<string>();float mass=Mathf.Max(1f,mainMass);
        foreach(var need in main.seasonings)
        {
            if(need==null||!need.seasoning)continue;
            float a=0,b=0;
            foreach(var food in foods){a+=Dose(food,need.seasoning,0)*food.amount;if(main.bothSides)b+=Dose(food,need.seasoning,1)*food.amount;}
            string value=main.bothSides?$"{a/mass:0.0}/{b/mass:0.0}":$"{a/mass:0.0}";
            words.Add($"{need.seasoning.name} {value} ({need.min:0.#}–{need.max:0.#})");
        }
        return string.Join("  ·  ",words);
    }
    DemoTutorialObservation ObserveFood()
    {
        core=peak=crustFirst=crustSecond=mainMass=platedMass=cutMass=readyMass=loadedMass=chili=heat=0;
        pieces=golden=0;float firstMass=0,bothMass=0,restedMass=0,seasonMass=0;
        bool heated=false;
        var foods=new List<FoodState>();
        foreach(var food in FoodState.All)
        {
            if(!food||food.data!=main.ingredient||food.amount<=.001f)continue;
            foods.Add(food);pieces++;mainMass+=food.amount;
            core+=food.core*food.amount;peak+=food.DonenessCore*food.amount;
            float high=0,low=0;
            for(int i=0;i<6;i+=2)
            {
                high=Mathf.Max(high,Mathf.Max(food.browning[i],food.browning[i+1]));
                low=Mathf.Max(low,Mathf.Min(food.browning[i],food.browning[i+1]));
            }
            crustFirst+=high*food.amount;crustSecond+=low*food.amount;
            if(high>=main.minCrust)firstMass+=food.amount;
            if(low>=main.minCrust)bothMass+=food.amount;
            if(Seasoned(food))seasonMass+=food.amount;
            bool inSkillet=skillet&&skillet.Contains(food);
            heated|=inSkillet&&skillet.on||food.DonenessCore>26||food.surfaceTemp.Any(t=>t>48);
            if(!inSkillet&&food.DonenessCore>=main.minCore)restedMass+=food.amount;
            for(int side=0;side<6;side++)chili+=food.TasteSeasoning.Grams(MixIngredient.Chili,side);
            if(food.isCut.Any(v=>v))cutMass+=food.amount;
            if(basket&&basket.Docked&&basket.Contains(food))loadedMass+=food.amount;
            float fryCrust=food.browning.OrderByDescending(x=>x).Take(2).Average();
            bool cooked=food.DonenessCore>=main.minCore&&food.DonenessCore<=main.maxCore&&
                fryCrust>=main.minCrust&&fryCrust<=main.maxCrust&&high<=1.5f;
            if(cooked){readyMass+=food.amount;golden++;}
            if(food.edible&&!FoodDropPhysics.Moving(food)&&plate.SupportsFood(food)&&food.DonenessCore>=main.minCore&&
                (Progress.Stage!=2||fryCrust>=main.minCrust))
                platedMass+=food.amount;
        }
        float norm=Mathf.Max(1f,mainMass);core/=norm;peak/=norm;crustFirst/=norm;crustSecond/=norm;
        float target=Mathf.Max(1f,main.minAmount);
        doseSummary=DoseSummary(foods);seasoned=seasonMass>=target;
        if(Progress.Stage==1&&chili>.001f&&plate.ActiveOrder.TryTasteTargets(out var targets))
        {
            var measure=TasteModel.Assess(TastePlateSnapshot.Capture(foods),targets);
            foreach(var axis in measure.Results)if(axis.Target.Axis==TasteAxis.ChiliHeat)
            {heat=(float)axis.Intensity;chiliEnough=axis.Intensity>=axis.Target.Min;}
        }
        else chiliEnough=false;
        combined=collected=saucePlated=hasSweet=hasSour=false;sauceSummary="";
        if(Progress.Stage==2)
        {
            MixBatch best=null;
            void Batch(MixBatch batch,bool inCup,bool onPlate)
            {
                if(batch==null||batch.Mass<=.001f)return;
                bool sweet=batch[MixIngredient.Sugar]>.001f,sour=batch[MixIngredient.Acid]>.001f,both=sweet&&sour;
                hasSweet|=sweet;hasSour|=sour;combined|=both;collected|=inCup&&both;saucePlated|=onPlate&&both;
                if(best==null||both&&!(best[MixIngredient.Sugar]>.001f&&best[MixIngredient.Acid]>.001f)||
                    both==(best[MixIngredient.Sugar]>.001f&&best[MixIngredient.Acid]>.001f)&&batch.Mass>best.Mass)best=batch;
            }
            foreach(var bowl in MixBowl.All)if(bowl)Batch(bowl.Batch,false,false);
            foreach(var cup in VesselCup.All)if(cup)Batch(cup.Batch,true,false);
            foreach(var food in FoodState.All)
                if(food&&food.TryGetComponent(out MixPortionAppearance mix))
                    Batch(mix.Batch,false,food.edible&&!FoodDropPhysics.Moving(food)&&plate.SupportsFood(food));
            sauceSummary=best==null?"Bowl empty":$"Actual mix {best.Mass:0}g · sugar {best[MixIngredient.Sugar]:0.#}g · lemon {best[MixIngredient.Acid]:0.#}g";
        }
        bool mainPlated=platedMass>=target;
        return new DemoTutorialObservation{
            Picked=picked,Heated=heated,FirstSear=firstMass>=target,BothSeared=bothMass>=target,
            Basted=basted,Rested=restedMass>=target,MainPlated=mainPlated,SteakSeasoned=seasoned&&chiliEnough,
            PotatoCut=pieces>=4&&cutMass>=target,BasketLoaded=loadedMass>=target,FriesReady=readyMass>=target,
            BasketLifted=basketLifted,BasketReturned=basket&&basket.Docked&&(basketLifted||mainPlated)&&(!grab||!grab.Holding||grab.HeldItem.gameObject!=basket.gameObject),
            FriesSeasoned=seasoned,SauceCombined=combined,SauceCollected=collected,SaucePlated=saucePlated,Tasted=tasted
        };
    }

    (string title,string instruction) Tip()
    {
        switch(Progress.Step)
        {
            case DemoTutorialStep.Pickup:return ("Welcome, chef!","LMB picks up the steak. Move the mouse; LMB again places it on the green outline. F flips a held steak.");
            case DemoTutorialStep.HeatSkillet:return ("Heat the skillet","H toggles heat (Shift+H changes level). Hold SPACE with the oil bottle over the pan, then place the steak.");
            case DemoTutorialStep.SearFirst:return ("Sear the first face",$"Let one broad face brown to {main.minCrust:0.0}+ crust before flipping. High heat sears quickly; watch the color.");
            case DemoTutorialStep.FlipSear:return ("Flip and sear the other face",$"Pick up the steak, press F, place it back in the skillet. Aim for {main.minCrust:0.0}+ crust on both faces.");
            case DemoTutorialStep.Baste:return ("Butter and baste","Add the butter cube to the pan. When melted, hold B with the steak in the skillet; finish gently.");
            case DemoTutorialStep.Rest:return ("Rest for carryover cooking",$"Lift the steak out near {main.minCore-3:0}–{main.minCore:0}°C. It keeps cooking off heat. LMB pick up the thermometer and hover over steak to check core.");
            case DemoTutorialStep.PlateSteak:return ("Plate the steak",$"LMB move the rested steak onto the plate. Target core {main.minCore:0}–{main.maxCore:0}°C and both broad faces browned.");
            case DemoTutorialStep.SeasonSteak:return ("Season both faces and add chili","Hold a shaker over steak, SPACE shakes; 1 fine / 2 normal / 3 coarse. F flips steak. Red chili adds heat, pepper doesn't.");
            case DemoTutorialStep.CutPotato:return ("Cut the potato into fries","Place potato on the cutting area. Aim and C cuts along the green line; R changes direction. Cut into at least four pieces.");
            case DemoTutorialStep.LoadBasket:return ("Load the fryer basket","Shift+LMB gathers cut potato pieces. Move above the docked basket and LMB drops the group at the green outlines.");
            case DemoTutorialStep.FryPotato:return ("Fry until golden",$"K starts the fryer (Shift+K changes level). Keep fries in the oil until core reaches {main.minCore:0}°C and crust is golden.");
            case DemoTutorialStep.TipBasket:return ("Lift and tip the basket","LMB the basket handle to lift. Aim above the plate and tap SPACE to tip the cooked fries; let them settle.");
            case DemoTutorialStep.ReturnBasket:return ("Return the empty basket","Bring basket back over the fryer and LMB to lower. It docks only at the fryer; the counter cannot hold it.");
            case DemoTutorialStep.SeasonFries:return ("Season the fries","Use salt and pepper with SPACE over the actual fries; 1 fine / 2 normal / 3 coarse sets the shake rate.");
            case DemoTutorialStep.MixSauce:return ("Build a sweet-and-sour sauce",!hasSweet||!hasSour?"Hold sugar and lemon jars above the mixing bowl; SPACE pours. Add both and M whisk. Adjust taste later.":"Combine sugar and lemon in the same bowl, then hold M to whisk. No fixed recipe: balance the flavor.");
            case DemoTutorialStep.PlateSauce:return ("Serve and style the sauce",collected?"Aim the loaded spoon/scoop above the plate and tap SPACE. Hold M and sweep the spoon over the sauce to style (optional).":"Hold G with the spoon/scoop over your bowl, then tap SPACE over plate. You can pour directly from the bowl too.");
            case DemoTutorialStep.Taste:return ("Taste before serving",Progress.Stage==2?"Optional: hold M and sweep the spoon over plated sauce to style. T tastes the actual dish; adjust or serve.":"Press T with the cooked dish on the plate for real flavor feedback. Adjust if needed, or serve when ready.");
            default:return ("Serve whenever ready","Put down held tools. ENTER serves the actual plate; read the customer grade. ENTER continues, R retries this order.");
        }
    }
    static string PanTemps(Pan pan)
    {
        string result=$"body {pan.temperature:0}°C";
        if(pan.FatAmount>.001f)result+=$" • fat/oil {pan.FatTemperature:0}°C";
        if(pan.waterAmount>.001f)result+=$" • water {pan.WaterTemperature:0}°C";
        if(pan.TotalLiquidAmount<=.001f)result+=" • dry";
        return result;
    }
    string Live()
    {
        if(!string.IsNullOrEmpty(plate.DemoNotice))return plate.DemoNotice;
        var step=Progress.Step;
        if(step==DemoTutorialStep.HeatSkillet&&skillet)return $"Skillet {PanTemps(skillet)} • oil {skillet.oilAmount:0.#}g • LMB thermometer; hover probe";
        if(step==DemoTutorialStep.Baste&&skillet)return $"Steak core {core:0}°C • skillet {PanTemps(skillet)} • butter {skillet.butterAmount:0.#}g";
        if(step==DemoTutorialStep.SeasonSteak)return $"{doseSummary}  ·  Chili {chili:0.00}g • heat {heat:0}/100 (65–92)";
        if(step==DemoTutorialStep.SeasonFries)return doseSummary;
        if(step==DemoTutorialStep.MixSauce||step==DemoTutorialStep.PlateSauce)return sauceSummary;
        if(step==DemoTutorialStep.CutPotato)return $"Cut potato {pieces} pieces • {cutMass:0}g cut • aim for at least 4 equal pieces";
        if(step==DemoTutorialStep.LoadBasket)return $"Docked basket {loadedMass:0}g loaded • required portion {main.minAmount:0}g";
        if(step==DemoTutorialStep.ReturnBasket)return basket&&basket.Docked?"Basket docked at fryer":"Basket is lifted • aim over fryer and LMB to lower";
        if(step==DemoTutorialStep.FryPotato&&fryer)return $"Fries {golden}/{pieces} • core {core:0}°C • fryer {PanTemps(fryer)}";
        if(Progress.Stage==2)
            return $"Fries {golden}/{pieces} ready • {readyMass:0}g cooked • core {core:0}°C • plated {platedMass:0}g";
        return $"Core {core:0}°C (peak {peak:0}°C; target {main.minCore:0}–{main.maxCore:0}) • crust {crustFirst:0.00}/{crustSecond:0.00}";
    }
    static void Fill(Rect rect,Color color)
    {Color old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;}
    void OnGUI()
    {
        if(!Active)return;
        if(heading==null)
        {
            heading=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};heading.normal.textColor=new Color(.97f,.94f,.87f);
            body=new GUIStyle(GUI.skin.label){fontSize=14,wordWrap=true};body.normal.textColor=new Color(.97f,.94f,.87f);
            reading=new GUIStyle(GUI.skin.label){fontSize=13};reading.normal.textColor=new Color(.87f,.95f,.77f);
            small=new GUIStyle(GUI.skin.label){fontSize=11,alignment=TextAnchor.MiddleRight};small.normal.textColor=new Color(.84f,.73f,.47f);
        }
        int oldDepth=GUI.depth;GUI.depth=-8;
        try
        {
            float width=Mathf.Min(Screen.width-20f,850f);
            if(!Progress.Visible)
            {
                PanelBounds=new Rect((Screen.width-178f)*.5f,Screen.height-59f,178f,23f);
                Fill(PanelBounds,new Color(.08f,.12f,.10f,.92f));
                GUI.Label(new Rect(PanelBounds.x+5f,PanelBounds.y,PanelBounds.width-10f,22f),"F2  Show kitchen coach",small);
                return;
            }
            // Native held-tool panels terminate at y=height-121 or above.
            // Leave them and the bottom pickup/basket controls unobstructed.
            var panel=new Rect((Screen.width-width)*.5f,Screen.height-118f,width,81f);PanelBounds=panel;
            Fill(panel,new Color(.075f,.105f,.09f,.95f));
            Fill(new Rect(panel.x,panel.y,4,panel.height),new Color(.25f,.76f,.58f));
            var tip=Tip();
            GUI.Label(new Rect(panel.x+10,panel.y+2,panel.width-255,22),
                $"COACH {Progress.Stage+1}/3  ·  {Progress.Index+1}/{Progress.Count}  ·  {tip.title}",heading);
            GUI.Label(new Rect(panel.xMax-254,panel.y+2,246,21),
                (Progress.Reviewing?"Review · ":"")+"F2 hide • F3 back • F4 next",small);
            GUI.Label(new Rect(panel.x+10,panel.y+24,panel.width-20,35),tip.instruction,body);
            GUI.Label(new Rect(panel.x+10,panel.y+57,panel.width-20,21),Live(),reading);
            Fill(new Rect(panel.x+5,panel.yMax-2,(panel.width-5)*(Progress.AutomaticIndex+1f)/Progress.Count,2),new Color(.25f,.76f,.58f));
        }
        finally {GUI.depth=oldDepth;}
    }
}
