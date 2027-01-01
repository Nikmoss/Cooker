using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Reflection;
static class Program {
    static float dt=1f/60, t;
    static MethodInfo panUpdate=typeof(Pan).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic);
    static MethodInfo foodAwake=typeof(FoodState).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic);
    static MethodInfo foodLate=typeof(FoodState).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);
    static Pan pan; static FoodState steak,butter;
    static LiquidData butterL=new(){liquidName="Butter",maxTemp=180,heatTransfer=1.5f,keepsWet=false};
    static IngredientData steakD=new(){water=.7f,fat=.1f,protein=.2f,sugar=0};
    static IngredientData butterD=new(){water=.16f,fat=.82f,protein=.01f,sugar=.01f,canMelt=true,meltingTemperature=30,meltingRate=5,meltedLiquid=butterL,liquidLevelPer100g=.01f};
    static void SetFloat(Pan p,string field,float value){typeof(Pan).GetField(field)?.SetValue(p,value);}
    static void Init(float step=1/60f){
        dt=step; t=0;FoodState.All.Clear();Time.frameCount=0;Keyboard.current[Key.B].isPressed=false;
        var g=new GameObject();pan=g.Add(new Pan());g.transform.position=new(0,.07f,0);g.transform.localScale=new(.5f,.02f,.5f);
        pan.temperature=200;pan.on=true;pan.level=0;pan.butterLiquid=butterL;
        SetFloat(pan,"dryCoreRate",.0008f);SetFloat(pan,"liquidCoreRate",.0025f);SetFloat(pan,"bastingCoreRate",.004f);
        SetFloat(pan,"bastingCrustMultiplier",.15f);SetFloat(pan,"bastingSurfaceMultiplier",.35f);
        // Optional candidate tuning overrides.
        foreach(var f in typeof(Pan).GetFields())if(f.FieldType==typeof(float)&&Environment.GetEnvironmentVariable(f.Name) is string s&&float.TryParse(s,out float v))f.SetValue(pan,v);
        steak=Food(steakD,350,new(.25f,.08f,.15f),-.03f);butter=null;
    }
    static FoodState Food(IngredientData data,float amount,Vector3 scale,float x){
        var g=new GameObject();var f=g.Add(new FoodState());g.Add(new Renderer());g.Add(new Collider());g.transform.localScale=scale;g.transform.position=new(x,.09f+scale.y/2,0);
        f.amount=amount;f.temperature=20;f.core=20;f.data=data;foodAwake.Invoke(f,null);FoodState.All.Add(f);return f;
    }
    static void AddButter(){if(butter is null)butter=Food(butterD,100,new(.07f,.07f,.07f),.17f);}
    static void Flip(){steak.transform.flipped=!steak.transform.flipped;steak.transform.position=new(-.03f,.09f+steak.transform.localScale.y/2,0);}
    static void Tick(bool baste){
        Time.deltaTime=dt;Time.frameCount++;Keyboard.current[Key.B].isPressed=baste;
        panUpdate.Invoke(pan,null);
        foreach(var f in FoodState.All.ToArray())foodLate?.Invoke(f,null);
        t+=dt;
    }
    static void Print(string label){Console.WriteLine($"{label,-26} t={t,7:F1}s | core={steak.core,6:F1} | surf avg={steak.temperature,6:F1} | crust1={steak.browning[1]:F2} crust0={steak.browning[0]:F2} | butter={pan.butterAmount:F1}g");}
    static (float time,bool pass) Run(string mode,float step=1/60f){
        Init(step);Console.WriteLine($"\nScenario: {mode}, dt={dt:F4}");bool early=mode=="early butter", dry=mode.StartsWith("dry"), baste=mode!="butter no B";
        if(early)AddButter();
        while(t<300&&steak.browning[1]<.6f&&steak.core<75)Tick(early&&baste);
        Print("first face");
        Flip();
        while(t<450&&steak.browning[0]<.6f&&steak.core<75)Tick(early&&baste);
        Print("second face");
        if(!early&&!dry)AddButter();
        float start=t,nextFlip=t+10;bool meltReported=false;
        while(t<600&&steak.core<58){
            Tick((!dry||mode=="dry B")&&baste);
            if(!meltReported&&pan.butterAmount>=5){meltReported=true;Print("butter >=5g");}
            if(t>=nextFlip){Flip();nextFlip=t+10;}
        }
        Print("core>=58 / timeout");
        float elapsed=t;
        bool crustPass=steak.browning[0]>=.6f&&steak.browning[0]<=1.3f&&steak.browning[1]>=.6f&&steak.browning[1]<=1.3f&&steak.browning.Max()<=1.5f;
        bool corePass=steak.core>=58&&steak.core<=68;
        Console.WriteLine($"finish time after two sides={t-start:F1}s; crust pass={crustPass}; core pass={corePass}");
        if(foodLate!=null){
            steak.transform.position=new(1,.1f,0);
            float startSurface=steak.temperature,rest=t;
            while(t<rest+10)Tick(false);
            Print("after 10s rest");
            Check(steak.temperature<startSurface,"surface cools off pan");
        }
        return (elapsed,crustPass&&corePass);
    }
    static void Check(bool good,string description){
        if(!good)throw new System.Exception("FAIL: "+description);
        Console.WriteLine("PASS: "+description);
    }
    static void Potato(float step){
        Init(step);
        FoodState.All.Clear();
        var potatoD=new IngredientData{water=.78f,protein=.02f,starch=.18f,sugar=.01f};
        var oil=new LiquidData{liquidName="Oil",maxTemp=180,heatTransfer=2,keepsWet=false,limitsCoreTemperature=true,coreTemperatureLimit=100};
        var water=new LiquidData{liquidName="Water",maxTemp=100,heatTransfer=3,keepsWet=true,limitsCoreTemperature=true,coreTemperatureLimit=100};
        pan.oilLiquid=oil;pan.waterLiquid=water;
        pan.liquid=oil;pan.temperature=180;pan.level=.18f;
        var fry=Food(potatoD,5,new(.025f,.025f,.10f),0);
        float minCrust=0;
        while(t<240&&(fry.core<88||minCrust<.5f)){
            Tick(false);
            minCrust=fry.browning.OrderByDescending(x=>x).Take(2).Average();
        }
        Console.WriteLine($"Fries direct in oil: {t:F1}s core {fry.core:F1}, top2 crust {minCrust:F2}, max {fry.browning.Max():F2}");
        Check(fry.core>=88&&fry.core<=100&&minCrust>=.5f&&minCrust<=1.3f&&fry.browning.Max()<=1.5f,"fries reach valid doneness and crust");

        Init(step);FoodState.All.Clear();pan.waterLiquid=water;pan.oilLiquid=oil;pan.liquid=water;pan.temperature=100;pan.level=.05f;
        fry=Food(potatoD,5,new(.025f,.025f,.10f),0);
        while(t<240&&fry.core<88)Tick(false);
        Console.WriteLine($"Fries in boiling water: {t:F1}s core {fry.core:F1}, max crust {fry.browning.Max():F2}");
        Check(fry.core>=88&&fry.core<=100&&fry.browning.Max()==0,"boil without browning");
        float transfer=t;pan.liquid=oil;pan.temperature=180;pan.level=.18f;
        minCrust=0;
        while(t<transfer+240&&minCrust<.5f) {Tick(false);minCrust=fry.browning.OrderByDescending(x=>x).Take(2).Average();}
        Console.WriteLine($"Then fry: {t-transfer:F1}s, core {fry.core:F1}, crust {minCrust:F2}");
        Check(fry.core>=88&&fry.core<=100&&minCrust>=.5f&&minCrust<=1.3f,"boil then fry gets valid order");
    }
    // Sizes and masses measured from actual Cutter vertical/horizontal divisions.
    // These fixtures exercise the production thermal rules after a cut.
    static void CrossCutFry(float step, float width, float mass, float earliestCore, float latestCore)
    {
        Init(step);
        FoodState.All.Clear();
        var potatoD = new IngredientData { water=.78f, protein=.02f, starch=.18f, sugar=.01f };
        var oil = new LiquidData { liquidName="Oil", maxTemp=180, heatTransfer=2, keepsWet=false,
                                   limitsCoreTemperature=true, coreTemperatureLimit=100 };
        pan.oilLiquid=oil;
        pan.liquid=oil;
        pan.temperature=180;
        pan.level=.18f;
        var fry = Food(potatoD, mass, new(width,.12f,width), 0);
        float core88=-1, golden=-1, tooDark=-1;
        while(t<180 && tooDark<0)
        {
            Tick(false);
            float crust = fry.browning.OrderByDescending(x=>x).Take(2).Average();
            if(core88<0 && fry.core>=88) core88=t;
            if(golden<0 && crust>=.5f) golden=t;
            if(tooDark<0 && crust>1.3f) tooDark=t;
            CheckCoreLimit(fry.core);
        }

        Console.WriteLine($"Cut {width*100:0}cm × 12cm × {width*100:0}cm ({mass:0.##}g): core 88°C at {core88:F1}s, golden at {golden:F1}s, dark crust at {tooDark:F1}s");
        Check(core88>=earliestCore && core88<=latestCore,
            "cut potato core progresses gradually rather than hitting boiling early");
        Check(golden>0 && tooDark>Math.Max(core88,golden)+10,
            "cut potato has a usable golden and cooked window");
    }

    static void CheckCoreLimit(float core)
    {
        if(core>100.01f) throw new Exception("FAIL: moist core exceeds its liquid temperature limit");
    }

    static void ButterConservation(float step){
        Init(step);pan.liquid=new(){liquidName="Oil",heatTransfer=2,keepsWet=false,maxTemp=180,limitsCoreTemperature=true,coreTemperatureLimit=100f};pan.level=.18f;
        pan.oilLiquid=pan.liquid;pan.temperature=180;AddButter();
        while(t<30)Tick(true);
        Check(butter.amount==100f&&pan.butterAmount==0,"incompatible oil prevents butter disappearance");
    }
    static void Main(string[] args){
        float[] steps=args.Length>0?new[]{float.Parse(args[0])}:new[]{1f/30,1f/60,1f/120};
        float previous=0;
        foreach(float step in steps){
            var good=Run("sear then butter",step);var dry=Run("dry only",step);var early=Run("early butter",step);var passive=Run("butter no B",step);var dryB=Run("dry B",step);
            Check(good.pass&&good.time>=120&&good.time<=210,"sear then active baste reaches the order in 2–3.5 minutes");
            Check(dry.time>good.time+45,"dry-only is meaningfully slower");
            Check(passive.time>good.time+5,"active basting beats passive butter");
            Check(!early.pass,"early active basting cannot shortcut crust");
            Check(Math.Abs(dryB.time-dry.time)<.2f,"B without butter cannot boost cooking");
            if(previous>0)Check(Math.Abs(previous-good.time)<1.5f,"timing stable across 30/60/120 FPS");
            previous=good.time;
            Potato(step);
            CrossCutFry(step,.06f,25f,40f,60f);
            CrossCutFry(step,.03f,6.25f,20f,32f);
            ButterConservation(step);
        }
    }
}
