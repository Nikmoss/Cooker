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
    static LiquidData oilL=new(){liquidName="Oil",maxTemp=180,heatTransfer=2,keepsWet=false,limitsCoreTemperature=true,coreTemperatureLimit=100};
    static LiquidData waterL=new(){liquidName="Water",maxTemp=100,heatTransfer=3,keepsWet=true,limitsCoreTemperature=true,coreTemperatureLimit=100};
    static LiquidData renderedFatL=new(){liquidName="Beef fat",maxTemp=200,heatTransfer=1,keepsWet=false,
        levelPer100g=.01f,limitsCoreTemperature=true,coreTemperatureLimit=100};
    static IngredientData steakD=new(){water=.7f,fat=.1f,protein=.2f,sugar=0,renderedFat=renderedFatL,
        fatRenderStartTemperature=75f,fatRenderFullTemperature=145f,fatRenderGramsPerSecond=1.3f,retainedFatFraction=.15f};
    static IngredientData butterD=new(){water=.16f,fat=.82f,protein=.01f,sugar=.01f,canMelt=true,meltingTemperature=30,meltingRate=5,meltedLiquid=butterL,liquidLevelPer100g=.01f};
    static void SetFloat(Pan p,string field,float value){typeof(Pan).GetField(field)?.SetValue(p,value);}
    static void Init(float step=1/60f){
        dt=step; t=0;FoodState.All.Clear();Time.frameCount=0;Keyboard.current[Key.B].isPressed=false;
        pan=NewPan(null,0f,200f);

        SetFloat(pan,"dryCoreRate",.0008f);SetFloat(pan,"liquidCoreRate",.0025f);SetFloat(pan,"bastingCoreRate",.004f);
        SetFloat(pan,"bastingCrustMultiplier",.15f);SetFloat(pan,"bastingSurfaceMultiplier",.35f);
        // Optional candidate tuning overrides.
        foreach(var f in typeof(Pan).GetFields())if(f.FieldType==typeof(float)&&Environment.GetEnvironmentVariable(f.Name) is string s&&float.TryParse(s,out float v))f.SetValue(pan,v);
        steak=Food(steakD,350,new(.25f,.08f,.15f),-.03f);butter=null;
    }
    static Pan NewPan(LiquidData initial,float depth,float temp)
    {
        var g=new GameObject();
        var p=g.Add(new Pan());
        g.transform.position=new(0,.07f,0);
        g.transform.localScale=new(.5f,.02f,.5f);
        p.temperature=temp; p.on=true; p.level=depth; p.liquid=initial;
        p.butterLiquid=butterL; p.oilLiquid=oilL; p.waterLiquid=waterL;
        p.heatLevel=HeatIntensity.High;
        return p;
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
    static void Print(string label){Console.WriteLine($"{label,-26} t={t,7:F1}s | core={steak.core,6:F1} | surf avg={steak.temperature,6:F1} | crust1={steak.browning[1]:F2} crust0={steak.browning[0]:F2} | butter={pan.butterAmount:F1}g fat={pan.renderedFatAmount:F1}g");}
    static (float time,bool pass) Run(string mode,float step=1/60f,float targetCore=58,float maxCore=68){
        Init(step);Console.WriteLine($"\nScenario: {mode}, dt={dt:F4}");bool early=mode=="early butter", dry=mode.StartsWith("dry"), baste=mode!="butter no B";
        if(mode=="oil then butter")
        {
            pan.AddLiquid(oilL,50f,20f,new(0,.1f,0));
            pan.temperature=180;
        }
        if(early)AddButter();
        while(t<300&&steak.browning[1]<.6f&&steak.core<75)Tick(early&&baste);
        Print("first face");
        Flip();
        while(t<450&&steak.browning[0]<.6f&&steak.core<75)Tick(early&&baste);
        Print("second face");
        if(mode=="oil then butter")
            Check(steak.core<58f&&steak.browning[0]>=.6f&&steak.browning[1]>=.6f,
                "shallow oil sear leaves room for butter finishing");
        if(!early&&!dry)AddButter();
        float start=t,nextFlip=t+10;bool meltReported=false;
        while(t<600&&steak.core<targetCore){
            Tick((!dry||mode=="dry B")&&baste);
            if(!meltReported&&pan.butterAmount>=5){meltReported=true;Print("butter >=5g");}
            if(t>=nextFlip){Flip();nextFlip=t+10;}
        }
        Print($"core>={targetCore} / timeout");
        if(mode=="oil then butter")
            Check(pan.butterAmount>=5f,"mixed-oil steak gets active butter basting before target core");
        float elapsed=t;
        bool crustPass=steak.browning[0]>=.6f&&steak.browning[0]<=1.3f&&steak.browning[1]>=.6f&&steak.browning[1]<=1.3f&&steak.browning.Max()<=1.5f;
        bool corePass=steak.core>=targetCore&&steak.core<=maxCore;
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
        float transfer=t;
        // Transfer food from the water vessel into a different oil vessel.
        pan=NewPan(oilL,.18f,180);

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

    static void ButterConservation(float step)
    {
        Init(step);
        FoodState.All.Clear();
        pan=NewPan(oilL,.18f,180);
        AddButter();
        float peakFoam=0f;
        while(t<60&&butter.amount>0.001f)
        {
            Tick(false);
            peakFoam=Math.Max(peakFoam,pan.ReactionIntensity);
        }
        Check(peakFoam>.02f,"hot melted butter gives visible transient foam in oil");
        Check(pan.butterAmount>95f&&Math.Abs(butter.amount+pan.butterAmount-100f)<.1f,
            "oil accepts melted butter; solid plus liquid mass is conserved");
        Check(Math.Abs(pan.oilAmount-1800f)<.5f&&pan.level>.18f,
            "initial fryer oil is conserved and fat depth grows");
        Check(!pan.HasBastingButter,"deep fat is not a shallow basting pan");
        Console.WriteLine($"Butter in fryer: {pan.butterAmount:F1}g butter, {pan.oilAmount:F1}g oil, depth={pan.level:F3}");
    }

    static void HeatAndMixing(float step)
    {
        Init(step);FoodState.All.Clear();
        pan=NewPan(null,0f,20);
        pan.on=false;
        Keyboard.current[Key.H].isPressed=true;
        Tick(false);
        Check(pan.on,"H rising edge switches on");
        Tick(false);
        Check(pan.on,"holding H does not toggle repeatedly");
        Keyboard.current[Key.H].isPressed=false;
        Tick(false);
        Keyboard.current[Key.LeftShift].isPressed=true;
        Keyboard.current[Key.H].isPressed=true;
        Tick(false);
        Check(pan.heatLevel==HeatIntensity.Medium&&pan.on,"Shift+H cycles from High to Medium");
        Tick(false);
        Check(pan.heatLevel==HeatIntensity.Medium,"holding Shift+H does not cycle repeatedly");
        Keyboard.current[Key.H].isPressed=false;
        Keyboard.current[Key.LeftShift].isPressed=false;
        Tick(false);
        Keyboard.current[Key.H].isPressed=true;
        Tick(false);
        Check(!pan.on,"next H press switches off");
        Keyboard.current[Key.H].isPressed=false;
        pan.on=true;
        pan.heatLevel=HeatIntensity.Low;
        while(t<20)Tick(false);
        Check(Math.Abs(pan.temperature-110)<.1f,"low dry heat stabilizes at 110");
        pan.heatLevel=HeatIntensity.Medium;
        while(t<40)Tick(false);
        Check(Math.Abs(pan.temperature-155)<.1f,"medium dry heat stabilizes at 155");
        pan.heatLevel=HeatIntensity.High;
        while(t<60)Tick(false);
        Check(Math.Abs(pan.temperature-200)<.1f,"high dry heat stabilizes at 200");
        pan.on=false;
        while(t<65)Tick(false);
        Check(pan.temperature<200&&pan.temperature>20,"off leaves residual heat");

        Init(step);FoodState.All.Clear();pan=NewPan(null,0f,180);
        float addedOil=pan.AddLiquid(oilL,100,20,new(0,.1f,0));
        float afterOil=pan.FatTemperature;
        float addedButter=pan.AddLiquid(butterL,50,45,new(0,.1f,0));
        Check(addedOil==100&&addedButter==50&&pan.oilAmount==100&&pan.butterAmount==50,
            "oil+butter accepts both liquids");
        Check(Math.Abs(pan.level-.015f)<.00001f&&pan.HasBastingButter,
            "shallow mixed fat can be used for basting");
        Check(Math.Abs(afterOil-20)<.001f&&Math.Abs(pan.temperature-180)<.001f&&
            pan.FatTemperature>20&&pan.FatTemperature<45&&pan.ReactionIntensity<=.001f,
            "cold oil/butter mix at their own temperatures; hot cookware is not instantaneous hot oil");
        float coldMix=pan.FatTemperature;
        Tick(false);
        Check(pan.temperature<180&&pan.FatTemperature>coldMix&&pan.FatTemperature<100,
            "finite conduction warms actual fat and draws heat from cookware");

        Init(step);FoodState.All.Clear();pan=NewPan(oilL,.04f,180);
        float before=pan.temperature;
        float waterAdded=pan.AddLiquid(waterL,40,20,new(.03f,.2f,0));
        Check(waterAdded==40&&pan.MixedWaterAndFat&&pan.WaterDepth>0&&pan.FatDepth>0,
            "oil and water remain separate phases");
        Check(pan.ReactionIntensity>.1f&&Math.Abs(pan.temperature-before)<.001f&&
            Math.Abs(pan.WaterTemperature-20)<.001f&&pan.FatTemperature>150,
            "hot actual fat reacts while newly added water remains cold");
        Tick(false);
        Check(pan.WaterTemperature>20&&pan.FatTemperature<before,
            "cool water draws heat from existing hot oil gradually");
        float mass=pan.waterAmount;
        while(t<20)Tick(false);
        Check(pan.waterAmount<mass&&Math.Abs(pan.waterAmount+pan.EvaporatedWater-mass)<.2f,
            "evaporation is explicit and conserves water mass");
        Check(Math.Abs(pan.oilAmount-400f)<.2f,"water evaporation never consumes oil");
        Console.WriteLine($"Hot mixture after 20s: oil {pan.oilAmount:F1}g, water {pan.waterAmount:F1}g, evaporated {pan.EvaporatedWater:F1}g");

        Init(step);FoodState.All.Clear();pan=NewPan(waterL,.05f,20);pan.on=false;
        pan.AddLiquid(oilL,100,20,new(0,.2f,0));
        Check(pan.MixedWaterAndFat&&pan.ReactionIntensity==0,"cold mixture does not splash");
        var chunk=Food(new IngredientData{water=.78f},25,new(.06f,.055f,.06f),0);
        Check(pan.LiquidAtSide(chunk,1)==waterL&&pan.LiquidAtSide(chunk,0)==oilL,
            "lower submerged face contacts water, upper face contacts fat");

        Init(step);FoodState.All.Clear();pan=NewPan(oilL,.18f,180);
        float accepted=pan.AddLiquid(waterL,1000,20,new(0,.2f,0));
        Check(Math.Abs(accepted-400f)<.2f&&pan.level<=pan.maxLiquidLevel+.00001f,
            "a full pan accepts only its available capacity");
        Check(pan.AddLiquid(oilL,100,20,new(0,.2f,0))<.01f,
            "full pan rejects extra without losing supply");
    }

    static void LiquidThermalTests(float step)
    {
        Init(step);FoodState.All.Clear();
        pan=NewPan(null,0f,200);pan.on=true;
        var point=new Vector3(0,.15f,0);
        Check(pan.AddLiquid(oilL,100,20,point)==100&&Math.Abs(pan.FatTemperature-20)<.001,
            "room-temperature oil into a 200C pan stays 20C at acceptance");
        Check(Math.Abs(pan.temperature-200)<.001,"metal initially retains its heat");
        Check(pan.TryLiquidTemperatureAt(point,out float probe,out LiquidData phase)&&phase==oilL&&Math.Abs(probe-20)<.001,
            "probe reads actual local oil, not metal");
        Tick(false);Check(pan.FatTemperature>20&&pan.FatTemperature<40,"one tick warms oil only gradually");
        while(t<5)Tick(false);
        Check(pan.FatTemperature>120&&pan.FatTemperature<180,"warm-up progresses to frying temperatures");
        while(t<20)Tick(false);
        Check(pan.FatTemperature>178&&pan.FatTemperature<=180.01f,"frying thermostat reaches 180 without overshoot");
        float previous=pan.FatTemperature;
        float oldEnergy=100*MixBatch.SpecificHeat(MixIngredient.Oil)*previous;
        pan.AddLiquid(oilL,100,20,point);
        Check(Math.Abs(pan.FatTemperature-(previous+20)*.5f)<.001,"equal mass cold oil cools actual hot fat");
        Check(Math.Abs(200*MixBatch.SpecificHeat(MixIngredient.Oil)*pan.FatTemperature-oldEnergy-
            100*MixBatch.SpecificHeat(MixIngredient.Oil)*20)<.1f,"native addition conserves sensible heat");
        var scoop=pan.ExtractNativeLiquid(30,point);
        Check(scoop.Mass>0&&Math.Abs(scoop.Temperature-pan.FatTemperature)<.001,"hot/cold scoop carries actual fat temperature");

        Init(step);FoodState.All.Clear();pan=NewPan(waterL,.05f,20);
        while(t<1)Tick(false);
        Check(pan.WaterTemperature>20&&pan.WaterTemperature<60&&pan.EvaporatedWater<.001,"cold water neither instantly boils nor evaporates");
        while(t<35)Tick(false);
        Check(pan.WaterTemperature>98&&pan.WaterTemperature<=100.001f&&pan.EvaporatedWater>0,
            "high thermostat achieves boiling with real finite warm-up");
        Console.WriteLine($"LIQUID THERMAL dt={step:F4}: boiling water at 35s {pan.WaterTemperature:F2}C; metal {pan.temperature:F2}C");
        float oldWater=pan.waterAmount,hot=pan.WaterTemperature;
        pan.AddLiquid(waterL,200,20,point);
        Check(Math.Abs(pan.WaterTemperature-(hot*oldWater+20*200)/(oldWater+200))<.001f,
            "cold top-up cools boiling water rather than taking the pan's temperature");
        pan.on=false;float warmed=pan.WaterTemperature;
        for(int i=0;i<Math.Ceiling(25/step);i++)Tick(false);
        Check(pan.WaterTemperature<warmed&&pan.WaterTemperature>20,"off cooling retains sensible heat");

        Init(step);FoodState.All.Clear();pan=NewPan(oilL,.18f,20);
        while(t<1)Tick(false);
        Check(pan.FatTemperature>20&&pan.FatTemperature<40,"full cold fryer has real warm-up");
        float fryTime=0;
        while(t<50&&pan.FatTemperature<175)Tick(false);
        fryTime=t;
        Check(fryTime>4&&fryTime<45,"full fryer reaches useful temperature in a compressed but noninstant interval");
        Console.WriteLine($"LIQUID THERMAL dt={step:F4}: full fryer reaches 175C in {fryTime:F2}s");
        var b=new MixBatch();b.Add(MixIngredient.Water,100,80);b.Add(MixIngredient.Oil,100,20);
        float expected=(100*4.18f*80+100*1.95f*20)/(100*4.18f+100*1.95f);
        Check(Math.Abs(b.Temperature-expected)<.001f,"bulk mixed composition uses actual heat capacities");
        var dest=new MixBatch();dest.Add(MixIngredient.Milk,50,20);
        float energy=b.HeatCapacity*b.Temperature+dest.HeatCapacity*dest.Temperature;
        float capacity=b.HeatCapacity+dest.HeatCapacity;
        b.TransferTo(dest,b.Mass);
        Check(Math.Abs(dest.HeatCapacity-capacity)<.01f&&Math.Abs(dest.HeatCapacity*dest.Temperature-energy)<.1f,
            "mixed bath/transfer preserves actual heat and mass");

        Init(step);FoodState.All.Clear();pan=NewPan(null,0f,200);
        pan.RegisterMixtureInput(50,20,40,0,point);
        Check(Math.Abs(pan.temperature-200)<.001f,"generic cold mixture does not instantly cool cookware");
        float sourceHeat=250*.9f*pan.temperature;
        float actualHeat=pan.AccountMixtureHeat(point,20000,20,100);
        Check(actualHeat>0&&actualHeat<20000&&Math.Abs(sourceHeat-pan.temperature*250*.9f-actualHeat)<.05f,
            "generic finite heat transfer is bounded by and debits actual cookware");
        float metal=200,fluid=20,ca=225,cb=400;
        float e=ca*metal+cb*fluid;
        NativeLiquidThermalState.Exchange(ref metal,ref fluid,ca,cb,150f,step,240,100);
        Check(Math.Abs(ca*metal+cb*fluid-e)<.03f&&fluid>20&&metal<200,"conductive exchange conserves sensible heat");
        metal=200;fluid=99.99f;e=ca*metal+cb*fluid;
        NativeLiquidThermalState.Exchange(ref metal,ref fluid,ca,cb,150f,2,240,100);
        Check(fluid<=100.001f&&Math.Abs(ca*metal+cb*fluid-e)<.03f,"boiling limit does not silently discard exchange heat");
    }

    static IngredientData GenericVegetable(float release=0,float retained=.25f)
    {
        return new IngredientData{name="Generic fixture (not a food-specific branch)",water=.80f,protein=.06f,starch=.06f,sugar=.05f,fat=.02f,
            physicalProfile=new IngredientPhysicalProfile{
                enabled=true,stableId="generic-test",version=1,referenceMassGrams=100,referenceDimensions=new Vector3(.07f,.06f,.07f),
                densityGramsPerLiter=850,geometryFillFraction=.4f,specificHeat=3.6f,thermalConductivity=.55f,
                surfaceHeatMultiplier=1.2f,coreHeatMultiplier=1.3f,initialSurfaceMoisture=.20f,
                evaporationGramsPerSecond=.85f,waterRetentionFraction=retained,waterReleaseGramsPerSecond=release,
                waterReleaseStartTemperature=70,browningStartTemperature=125,burnStartTemperature=165,
                softeningStartTemperature=45,softeningFullTemperature=78,softeningRate=.08f,
                surfaceDryingRate=.25f,surfaceSetRate=.08f,aromaticReleaseRate=.1f,aromaticReleaseFraction=.5f}};
    }
    static void PhysicalProfileTests(float step)
    {
        var data=GenericVegetable();
        Check(data.ValidatePhysical(out _)&&data.PhysicalProfile!=null&&data.StableId=="generic-test"&&
            data.Appearance==FoodAppearance.Automatic,"generic asset has validated stable ID and no legacy food case");
        Check(Math.Abs(data.DefaultMassGrams-100)<.001f&&Math.Abs(data.DefaultDimensions.x-.07f)<.001f,
            "authored portion mass and dimensions are reusable");
        var derived=GenericVegetable();derived.physicalProfile.referenceMassGrams=0;
        Check(derived.ValidatePhysical(out _)&&Math.Abs(derived.DefaultMassGrams-derived.physicalProfile.EstimatedMassGrams)<.001f&&derived.DefaultMassGrams>0,
            "density and geometric fill can derive a new portion mass");
        var invalid=GenericVegetable();invalid.physicalProfile.stableId="Tomato!";
        Check(!invalid.ValidatePhysical(out _)&&invalid.PhysicalProfile==null,"invalid stable ID is safely rejected");
        invalid=GenericVegetable();invalid.water=1;
        Check(!invalid.ValidatePhysical(out _)&&invalid.PhysicalProfile==null,"impossible composition rejected");
        invalid=GenericVegetable();invalid.physicalProfile.specificHeat=-1;
        Check(!invalid.ValidatePhysical(out _)&&invalid.PhysicalProfile==null,"negative heat capacity rejected");
        invalid=GenericVegetable();invalid.taste.sweet=float.NaN;
        Check(!invalid.ValidatePhysical(out _)&&invalid.PhysicalProfile==null,"invalid taste coefficient rejected");
        invalid=GenericVegetable();invalid.canMelt=true;
        Check(!invalid.ValidatePhysical(out _)&&invalid.PhysicalProfile==null,"missing melt liquid safely rejected");
        Check(steakD.PhysicalProfile==null,"legacy asset has exact non-profile path");

        Init(step);FoodState.All.Clear();
        var g=new GameObject();var late=g.Add(new FoodState());g.Add(new Renderer());g.Add(new Collider());
        foodAwake.Invoke(late,null);late.data=data;late.amount=80;late.InitializePhysical();
        Check(Math.Abs(late.InitialWaterGrams-64)<.001f&&Math.Abs(late.FlavorBasisGrams-80)<.001f,
            "runtime data assigned after Awake initializes actual portion water and flavor");
        var parent=Food(data,100,new(.07f,.06f,.07f),0);
        float evaporated=parent.RemoveProfileWater(5,false),released=parent.RemoveProfileWater(3,true);
        Check(evaporated==5&&released==3&&Math.Abs(parent.amount-92)<.001f&&
            Math.Abs(parent.RemainingWaterGrams-72)<.001f&&Math.Abs(parent.InitialWaterGrams-parent.RemainingWaterGrams-
            parent.EvaporatedWaterGrams-parent.ReleasedWaterGrams)<.001f,"real water loss shrinks solid and balances history");
        Check(Math.Abs(parent.FlavorBasisGrams-100)<.001f&&parent.FlavorBasisGrams>parent.amount,
            "evaporating/releasing pure water retains extensive flavor basis");
        Check(parent.RemoveAromaticFlavorBasis(12)==12&&Math.Abs(parent.FlavorBasisGrams-88)<.001f&&
            Math.Abs(parent.ReleasedFlavorBasisGrams-12)<.001f&&Math.Abs(parent.amount-92)<.001f,
            "accepted aromatic basis debit is finite and not phantom solid mass");
        parent.AddProfileBurn(0,.35f);
        parent.core=80;parent.AdvanceProfileSoftening(5f);
        parent.surfaceTemp=new[]{60f,170f,70f,120f,40f,90f};
        float parentHeat=parent.ProfileSensibleHeatJoules;
        var left=Food(data,1,new(.035f,.06f,.07f),0);var right=Food(data,1,new(.035f,.06f,.07f),0);
        left.InheritFatSlice(parent,0,-.5f,0);right.InheritFatSlice(parent,0,0,.5f);
        Check(Math.Abs(left.amount+right.amount-parent.amount)<.001f&&
            Math.Abs(left.InitialWaterGrams+right.InitialWaterGrams-parent.InitialWaterGrams)<.001f&&
            Math.Abs(left.RemainingWaterGrams+right.RemainingWaterGrams-parent.RemainingWaterGrams)<.001f&&
            Math.Abs(left.EvaporatedWaterGrams+right.EvaporatedWaterGrams-parent.EvaporatedWaterGrams)<.001f&&
            Math.Abs(left.ReleasedWaterGrams+right.ReleasedWaterGrams-parent.ReleasedWaterGrams)<.001f,
            "cut partitions actual mass and all water quantities");
        Check(Math.Abs(left.FlavorBasisGrams+right.FlavorBasisGrams-parent.FlavorBasisGrams)<.001f&&
            Math.Abs(left.ReleasedFlavorBasisGrams+right.ReleasedFlavorBasisGrams-parent.ReleasedFlavorBasisGrams)<.001f&&
            left.Softening==parent.Softening&&right.Softening==parent.Softening&&left.Burn(0)==parent.Burn(0)&&
            left.Burn(3)==0&&right.Burn(2)==0,"cut retains extensive flavor, softness and exterior burn without phantom fresh-face history");
        Check(Math.Abs(left.ProfileSensibleHeatJoules+right.ProfileSensibleHeatJoules-parentHeat)<.05f&&
            left.core==parent.core&&right.core==parent.core&&left.surfaceTemp[3]==parent.core&&right.surfaceTemp[2]==parent.core&&
            left.surfaceTemp[2]==parent.surfaceTemp[2]&&right.surfaceTemp[3]==parent.surfaceTemp[3],
            "actual profile cut conserves extensive sensible heat; fresh face and old exterior temperatures stay real");
        float leftHeat=left.ProfileSensibleHeatJoules;
        var a=Food(data,1,new(.015f,.06f,.07f),0);var b=Food(data,1,new(.020f,.06f,.07f),0);
        float plane=.015f/.035f-.5f;
        a.InheritFatSlice(left,0,-.5f,plane);b.InheritFatSlice(left,0,plane,.5f);
        Check(Math.Abs(a.ProfileSensibleHeatJoules+b.ProfileSensibleHeatJoules-leftHeat)<.05f&&
            a.ProfileCoreHeatFraction>.05f&&b.ProfileCoreHeatFraction>.05f&&a.surfaceTemp[3]==left.core&&b.surfaceTemp[2]==left.core,
            "repeated unequal 15mm cut conserves sensible heat and finite interior capacity");
        Check(Math.Abs(parent.RemoveProfileWater(100,false)-52)<.001f&&Math.Abs(parent.RemainingWaterGrams-20)<.001f&&
            parent.AvailableWaterGrams<.001f,"evaporation cannot consume retained-water floor");
        Check(parent.RemoveAromaticFlavorBasis(100)==38&&parent.AvailableAromaticFlavorBasisGrams<.001f,
            "aromatic load cap prevents infinite release");

        // Same generic material, two actual pieces on dry hot cookware.
        Init(step);FoodState.All.Clear();pan=NewPan(null,0f,200);
        var thin=Food(data,50,new(.07f,.025f,.07f),-.09f);
        var thick=Food(data,100,new(.07f,.07f,.07f),.09f);
        float brownedAt=-1,burnedAt=-1;
        void ProfileTick()
        {
            Tick(false);
            if(brownedAt<0&&thin.browning[1]>=.45f)brownedAt=t;
            if(burnedAt<0&&thin.Burn(1)>.05f)burnedAt=t;
        }
        while(t<20)ProfileTick();
        Check(thin.core>thick.core+4&&thin.core<=100&&thick.core<=100,"thin generic cut heats faster than thick cut");
        while(t<75)ProfileTick();
        Console.WriteLine($"GENERIC DRY {step:F4}: thin core {thin.core:F1}, thick {thick.core:F1}, crust {thin.browning[1]:F2}, burn {thin.Burn(1):F2}, water {thin.RemainingWaterGrams:F1}, soft {thin.Softening:F2}");
        Check(thin.Softening>0&&thin.EvaporatedWaterGrams>0&&thin.amount<50&&thin.browning[1]>.2f,
            "profiled dry contact softens, evaporates actual water and browns");
        while(t<155)ProfileTick();
        Console.WriteLine($"GENERIC GOLDEN WINDOW: {brownedAt:F1}s browning, {burnedAt:F1}s burn begins");
        Check(brownedAt>0&&burnedAt>brownedAt+3f,"profile has a distinguishable browned-not-burnt cooking window");
        Check(thin.Burn(1)>.05f&&thin.browning[1]>1.15f,"continued hot dry cooking develops separate burn history");
        Check(Math.Abs(thin.amount+thin.EvaporatedWaterGrams+thin.ReleasedWaterGrams-50)<.02f&&
            Math.Abs(thin.FlavorBasisGrams-50)<.001f,"dry cooking conserves edible mass ledger and base taste extent");

        Init(step);FoodState.All.Clear();pan=NewPan(waterL,.12f,100);
        var wet=Food(GenericVegetable(.85f),50,new(.07f,.025f,.07f),0);
        while(t<75)Tick(false);
        Console.WriteLine($"GENERIC WET {step:F4}: core {wet.core:F1}, crust {wet.browning.Max():F2}, burn {wet.Burn(1):F2}, water {wet.RemainingWaterGrams:F1}, soft {wet.Softening:F2}");
        Check(wet.core<=100.01f&&wet.browning.Max()<.05f&&wet.Burn(1)==0&&wet.Softening>0&&wet.EvaporatedWaterGrams<.02f&&wet.ReleasedWaterGrams<.02f&&Math.Abs(wet.amount-50)<.02f,
            "actual submerged wet contact softens without browning/burning or phantom evaporation");
        // New trace exudate enters the real native aqueous phase, while its
        // origin does not silently reconfigure a skillet into a stockpot.
        Init(step);FoodState.All.Clear();pan=NewPan(null,0f,200);
        var juicy=Food(GenericVegetable(.45f,.45f),100,new(.07f,.05f,.07f),0);
        while(t<40)Tick(false);
        Console.WriteLine($"GENERIC EXUDATE {step:F4}: metal {pan.temperature:F1}, water {pan.waterAmount:F2}g, released {juicy.ReleasedWaterGrams:F2}g, evaporated {pan.EvaporatedWater:F2}g");
        Check(juicy.ReleasedWaterGrams>0&&Math.Abs(pan.waterAmount+pan.EvaporatedWater-juicy.ReleasedWaterGrams)<.02f&&
            Math.Abs(juicy.amount+juicy.ReleasedWaterGrams+juicy.EvaporatedWaterGrams-100)<.02f,
            "accepted solid exudate conserves actual grams in food and pan");
        Check(pan.TargetTemperature>150,"shallow profile exudate does not lock dry metal at boiling target");
        while(t<120)Tick(false);
        Console.WriteLine($"GENERIC SAUTE actual exudate: core {juicy.core:F1}, crust {juicy.browning[1]:F2}, soft {juicy.Softening:F2}, burn {juicy.Burn(1):F2}");
        Check(juicy.browning[1]>.40f&&juicy.Softening>.10f&&juicy.core>55f,
            "shallow real exudate does not permanently turn physically contacted metal into immersion");
        pan.AddLiquid(waterL,100,20,new(0,.15f,0));
        Check(pan.TargetTemperature<=100.001f,"ordinary poured water retains original boiling thermostat");

        Init(step);FoodState.All.Clear();pan=NewPan(oilL,.22f,180);
        var blocked=Food(GenericVegetable(.8f),100,new(.07f,.05f,.07f),0);
        while(t<40)Tick(false);
        Check(blocked.ReleasedWaterGrams<.001f&&pan.waterAmount<.001f&&Math.Abs(pan.oilAmount-2200)<.1f,
            "full vessel cannot consume or fake released solid water");
        Init(step);FoodState.All.Clear();pan=NewPan(oilL,.01f,180);
        var saute=Food(GenericVegetable(.45f,.45f),100,new(.07f,.05f,.07f),0);
        while(t<120)Tick(false);
        Check(saute.browning[1]>.40f&&saute.ReleasedWaterGrams>0&&Math.Abs(pan.oilAmount-100)<.02f&&
            Math.Abs(pan.waterAmount+pan.EvaporatedWater-saute.ReleasedWaterGrams)<.02f,
            "trace profiled exudate in hot oil preserves both phases and can still sauté");
        Init(step);FoodState.All.Clear();pan=NewPan(waterL,.10f,95);
        pan.AddLiquid(oilL,100,170,new(0,.15f,0));
        var immersed=Food(GenericVegetable(.85f),50,new(.07f,.025f,.07f),0);
        while(t<75)Tick(false);
        Check(immersed.ReleasedWaterGrams<.001f&&immersed.EvaporatedWaterGrams<.001f&&Math.Abs(immersed.amount-50)<.001f&&
            immersed.Softening>.10f&&immersed.browning.Max()<.05f&&Math.Abs(pan.oilAmount-100)<.02f,
            "ordinary deep mixed water and fat retains submerged solid water and independent oil");
    }

    // Scalar snapshots of the four authored assets from the companion art
    // commit f4ca808, fixture only; production never switches on names.
    static void AuthoredProduceThermalTests()
    {
        var ingredients=new IngredientData[]{
            new IngredientData{name="Tomato fixture",water=0.94f,fat=0.002f,protein=0.009f,starch=0.004f,sugar=0.034f,physicalProfile=new IngredientPhysicalProfile{enabled=true,version=1,stableId="tomato",referenceMassGrams=155f,referenceDimensions=new Vector3(0.074f,0.064f,0.074f),densityGramsPerLiter=800f,geometryFillFraction=0.55f,specificHeat=3.9f,thermalConductivity=0.55f,surfaceHeatMultiplier=0.95f,coreHeatMultiplier=0.95f,dryContactMultiplier=1f,wetContactMultiplier=1f,evaporationGramsPerSecond=1.2f,waterRetentionFraction=0.3f,waterReleaseGramsPerSecond=1.15f,waterReleaseStartTemperature=64f,browningStartTemperature=100f,browningMultiplier=0.75f,burnStartTemperature=170f,burnRate=0.72f,softeningStartTemperature=64f,softeningFullTemperature=90f,softeningRate=0.085f,surfaceSetStartTemperature=55f,surfaceSetFullTemperature=95f,surfaceSetRate=0.09f,shrinkMultiplier=0.73f,initialSurfaceMoisture=0.5f,retainSurfaceWater=true,canCut=true,canCoat=true,allowSeasoning=true,edible=true,allowSlenderTumble=false,grayBand=false,uniformRenderFat=false,aromaticReleaseRate=0.02f,aromaticReleaseStartTemperature=70f,aromaticReleaseFraction=0.2f}},
            new IngredientData{name="Mushroom fixture",water=0.92f,fat=0.003f,protein=0.035f,starch=0.022f,sugar=0.014f,physicalProfile=new IngredientPhysicalProfile{enabled=true,version=1,stableId="mushroom",referenceMassGrams=32f,referenceDimensions=new Vector3(0.064f,0.054f,0.062f),densityGramsPerLiter=330f,geometryFillFraction=0.45f,specificHeat=3.6f,thermalConductivity=0.42f,surfaceHeatMultiplier=0.95f,coreHeatMultiplier=0.95f,dryContactMultiplier=1f,wetContactMultiplier=1f,evaporationGramsPerSecond=0.8f,waterRetentionFraction=0.25f,waterReleaseGramsPerSecond=0.7f,waterReleaseStartTemperature=56f,browningStartTemperature=100f,browningMultiplier=1.1f,burnStartTemperature=174f,burnRate=0.85f,softeningStartTemperature=56f,softeningFullTemperature=88f,softeningRate=0.1f,surfaceSetStartTemperature=55f,surfaceSetFullTemperature=95f,surfaceSetRate=0.09f,shrinkMultiplier=0.7f,initialSurfaceMoisture=0.5f,retainSurfaceWater=true,canCut=true,canCoat=true,allowSeasoning=true,edible=true,allowSlenderTumble=false,grayBand=false,uniformRenderFat=false,aromaticReleaseRate=0.035f,aromaticReleaseStartTemperature=72f,aromaticReleaseFraction=0.22f}},
            new IngredientData{name="Garlic fixture",water=0.6f,fat=0.005f,protein=0.063f,starch=0.29f,sugar=0.035f,physicalProfile=new IngredientPhysicalProfile{enabled=true,version=1,stableId="garlic",referenceMassGrams=9f,referenceDimensions=new Vector3(0.037f,0.022f,0.025f),densityGramsPerLiter=900f,geometryFillFraction=0.49f,specificHeat=3.1f,thermalConductivity=0.34f,surfaceHeatMultiplier=0.95f,coreHeatMultiplier=1.25f,dryContactMultiplier=1f,wetContactMultiplier=1f,evaporationGramsPerSecond=0.12f,waterRetentionFraction=0.35f,waterReleaseGramsPerSecond=0.08f,waterReleaseStartTemperature=65f,browningStartTemperature=105f,browningMultiplier=1.35f,burnStartTemperature=165f,burnRate=1.2f,softeningStartTemperature=65f,softeningFullTemperature=94f,softeningRate=0.075f,surfaceSetStartTemperature=55f,surfaceSetFullTemperature=95f,surfaceSetRate=0.09f,shrinkMultiplier=0.76f,initialSurfaceMoisture=0.26f,retainSurfaceWater=true,canCut=true,canCoat=true,allowSeasoning=true,edible=true,allowSlenderTumble=false,grayBand=false,uniformRenderFat=false,aromaticReleaseRate=0.1f,aromaticReleaseStartTemperature=70f,aromaticReleaseFraction=0.55f}},
            new IngredientData{name="Parsley fixture",water=0.86f,fat=0.006f,protein=0.031f,starch=0.044f,sugar=0.012f,physicalProfile=new IngredientPhysicalProfile{enabled=true,version=1,stableId="parsley",referenceMassGrams=8f,referenceDimensions=new Vector3(0.085f,0.024f,0.065f),densityGramsPerLiter=600f,geometryFillFraction=0.1f,specificHeat=3.7f,thermalConductivity=0.48f,surfaceHeatMultiplier=1.1f,coreHeatMultiplier=1.25f,dryContactMultiplier=1f,wetContactMultiplier=1f,evaporationGramsPerSecond=0.1f,waterRetentionFraction=0.35f,waterReleaseGramsPerSecond=0.03f,waterReleaseStartTemperature=48f,browningStartTemperature=105f,browningMultiplier=0.55f,burnStartTemperature=145f,burnRate=1.2f,softeningStartTemperature=48f,softeningFullTemperature=80f,softeningRate=0.13f,surfaceSetStartTemperature=55f,surfaceSetFullTemperature=95f,surfaceSetRate=0.09f,shrinkMultiplier=0.62f,initialSurfaceMoisture=0.26f,retainSurfaceWater=true,canCut=true,canCoat=false,allowSeasoning=true,edible=true,allowSlenderTumble=false,grayBand=false,uniformRenderFat=false,aromaticReleaseRate=0.14f,aromaticReleaseStartTemperature=65f,aromaticReleaseFraction=0.45f}}
        };
        foreach(var data in ingredients)
        {
            Check(data.ValidatePhysical(out _),"authored physical snapshot valid "+data.StableId);
            Init(1f/60f);FoodState.All.Clear();pan=NewPan(null,0f,200);
            var food=Food(data,data.DefaultMassGrams,data.DefaultDimensions,0);
            float brownedAt=-1,burnedAt=-1;
            while(t<120)
            {
                Tick(false);
                if(brownedAt<0&&food.browning[1]>=.4f)brownedAt=t;
                if(burnedAt<0&&food.Burn(1)>.05f)burnedAt=t;
            }
            Console.WriteLine($"AUTHORED DRY {data.StableId}: mass {food.amount:F2}, core {food.core:F1}, surface {food.surfaceTemp[1]:F1}, brown {food.browning[1]:F2}, soft {food.Softening:F2}, burn {food.Burn(1):F2}, brown at {brownedAt:F1}, burn at {burnedAt:F1}, release {food.ReleasedWaterGrams:F2}");
            Check(food.browning[1]>.40f&&food.Softening>.025f&&brownedAt>0,"authored whole produce can sauté and soften "+data.StableId);
            Console.WriteLine($"AUTHORED MASS ERRORS {data.StableId}: solid {food.amount+food.EvaporatedWaterGrams+food.ReleasedWaterGrams-data.DefaultMassGrams:F6}g, pan {food.ReleasedWaterGrams-pan.waterAmount-pan.EvaporatedWater:F6}g");
            Check(Math.Abs(food.amount+food.EvaporatedWaterGrams+food.ReleasedWaterGrams-data.DefaultMassGrams)<.02f&&
                Math.Abs(food.ReleasedWaterGrams-pan.waterAmount-pan.EvaporatedWater)<.02f,"authored dry mass and exudate conserved "+data.StableId);
            while(t<220&&food.Burn(1)<=.05f)Tick(false);
            if(burnedAt<0&&food.Burn(1)>.05f)burnedAt=t;
            Console.WriteLine($"AUTHORED OVERCOOK {data.StableId}: t {t:F1}, surface {food.surfaceTemp[1]:F1}, burn {food.Burn(1):F2}, retained water {food.RemainingWaterGrams:F1}");
            Check(food.Burn(1)>.05f&&burnedAt>brownedAt+3f,"authored golden window precedes eventual burn "+data.StableId);
            Init(1f/60f);FoodState.All.Clear();pan=NewPan(waterL,.12f,100);
            food=Food(data,data.DefaultMassGrams,data.DefaultDimensions,0);
            while(t<120)Tick(false);
            Console.WriteLine($"AUTHORED WET {data.StableId}: mass {food.amount:F2}, core {food.core:F1}, soft {food.Softening:F2}, release {food.ReleasedWaterGrams:F2}");
            Check(food.Softening>.10f&&food.browning.Max()<.05f&&food.Burn(1)==0&&
                Math.Abs(food.amount-data.DefaultMassGrams)<.02f&&food.ReleasedWaterGrams<.02f,"authored fully submerged softens without destructive water release "+data.StableId);
        }
    }

    static void SaucePanTests()
    {
        bool oldMode=CookerGameFlow.IsFreeCooking;
        var point=new Vector3(0,.15f,0);
        double Units(TasteLoad load)=>FlavorLedger.Units(load);
        FlavorLedger Flavor(string id,double richness,double basis=0)
        {var ledger=new FlavorLedger();ledger.Add(id,new TasteLoad(richness:richness),basis);return ledger;}
        try
        {
            // Gate: baseline campaign/demo still owns all cooking history.
            CookerGameFlow.IsFreeCooking=false;Init(1f/60f);FoodState.All.Clear();
            pan=NewPan(null,0f,200);
            var searData=new IngredientData{water=.6f,protein=.3f,tasteSavoryPotential=.6f};
            steak=Food(searData,100,new(.09f,.04f,.09f),0);
            while(t<100&&steak.browning[1]<.5f)Tick(false);
            Check(steak.browning[1]>=.5f&&pan.FlavorState.FondCount==0,"legacy service path does not export fond");
            CookerGameFlow.IsFreeCooking=true;Init(1f/60f);FoodState.All.Clear();
            pan=NewPan(null,0f,200);
            steak=Food(searData,100,new(.09f,.04f,.09f),0);
            while(t<100&&steak.browning[1]<.65f)Tick(false);
            var fond=pan.FlavorState.FondSnapshot();
            float biteMass=steak.amount*TasteCookingLedger.MassShare(steak.transform.lossyScale,1);
            var cooked=steak.TasteCooking.At(1,biteMass,steak.browning[1],searData.tasteSavoryPotential);
            var baseline=TasteLoad.Cooking(biteMass,Math.Min(1,steak.browning[1]),Math.Max(0,(steak.browning[1]-1)/.6),searData.tasteSavoryPotential);
            Check(pan.FlavorState.FondCount>0&&fond.Total.Umami>0,"new actual dry sear creates fond");
            Check(Math.Abs(cooked.Umami+fond.Total.Umami-baseline.Umami)<.00001,"new actual fond debit equals lost food cooking flavor");
            float oldBrown=steak.browning[1];
            double oldFond=Units(fond.Total);
            pan.FlavorState.ObserveCookedContact(steak,1,oldBrown,null,1);
            Check(Math.Abs(Units(pan.FlavorState.FondSnapshot().Total)-oldFond)<.00001,"stationary/no new browning never duplicates fond");

            Init(1f/60f);FoodState.All.Clear();pan=NewPan(null,0f,20);
            var left=new Vector3(-.12f,.15f,0);var right=new Vector3(.12f,.15f,0);
            pan.FlavorState.DepositFond(left,Flavor("left",5));pan.FlavorState.DepositFond(right,Flavor("right",7));
            var receiver=new FlavorLedger();
            Check(!pan.FlavorState.Dissolve(left,.12f,1,receiver)&&receiver.IsEmpty,"dry pan cannot deglaze a phantom carrier");
            pan.AddLiquid(waterL,20,20,left);
            Check(pan.FlavorState.Dissolve(left,.12f,1,receiver)&&Math.Abs(receiver.Total.Richness-5)<.00001&&
                Math.Abs(pan.FlavorState.FondSnapshot().Total.Richness-7)<.00001,"actual local deglaze transfers only contacted patch");
            Check(pan.FlavorState.FondSnapshot().LoadOf("right").Richness==7,"remote dry fond stays in place");
            Init(1f/60f);FoodState.All.Clear();pan=NewPan(null,0f,20);
            pan.FlavorState.DepositFond(left,Flavor("left",5));pan.FlavorState.DepositFond(right,Flavor("right",7));
            pan.AddLiquid(waterL,10,90,left);
            while(t<.25f)Tick(false);
            Check(pan.NativeFlavor(false).LoadOf("left").Richness>0&&
                Math.Abs(pan.NativeFlavor(false).Total.Richness+pan.FlavorState.FondSnapshot().Total.Richness-12)<.00001,
                "actual native water update dissolves local fond into finite water and conserves load");
            Vector3 rightLocal=pan.transform.InverseTransformPoint(right);
            if(pan.LocalWaterDepth(rightLocal.x,rightLocal.z)<Pan.VisibleFilmDepth)
                Check(pan.NativeFlavor(false).LoadOf("right").Richness==0,"actual water has not yet reached remote dry patch");

            Init(1f/60f);FoodState.All.Clear();pan=NewPan(oilL,.01f,180);
            var aromatic=GenericVegetable();aromatic.physicalProfile.stableId="aroma-fixture";
            aromatic.physicalProfile.aromaticReleaseRate=.20f;aromatic.physicalProfile.aromaticReleaseStartTemperature=45;
            aromatic.physicalProfile.aromaticReleaseFraction=.6f;aromatic.taste=new TasteFlavorCoefficients{sweet=.4f,umami=.6f};
            var herb=Food(aromatic,30,new(.06f,.025f,.05f),0);
            while(t<35)Tick(false);
            var oilFlavor=pan.NativeFlavor(true);
            Check(herb.ReleasedFlavorBasisGrams>.1f&&oilFlavor.BasisOf("aroma-fixture")>0&&pan.NativeFlavorDescription(true).Contains("Aroma fixture"),
                "actual warm aromatic in reachable native oil releases finite flavor");
            Check(Math.Abs(oilFlavor.BasisOf("aroma-fixture")-herb.ReleasedFlavorBasisGrams)<.001f&&
                Math.Abs(oilFlavor.Total.Sweet-.4*herb.ReleasedFlavorBasisGrams)<.001&&
                Math.Abs(herb.FlavorBasisGrams+herb.ReleasedFlavorBasisGrams-herb.InitialFlavorBasisGrams)<.001f,
                "accepted aroma basis and extensive taste exactly conserved, no oil mass added");
            Check(Math.Abs(pan.oilAmount-100)<.001,"aromatic infusion does not create/debit native fat grams");
            Init(1f/60f);FoodState.All.Clear();pan=NewPan(null,0f,200);
            herb=Food(aromatic,30,new(.06f,.025f,.05f),0);
            while(t<35)Tick(false);
            Check(herb.ReleasedFlavorBasisGrams==0&&pan.NativeFlavor(true).IsEmpty&&pan.NativeFlavor(false).IsEmpty,
                "dry warmed aromatic without actual carrier keeps its own flavor");

            Init(1f/60f);FoodState.All.Clear();pan=NewPan(butterL,.01f,150);
            Check(pan.AcceptNativeFlavor(true,Flavor("baste",10,5),point),"real butter carrier accepts actual flavor");
            steak=Food(searData,100,new(.09f,.04f,.09f),0);
            while(t<2)Tick(false);
            Check(steak.GetComponent<FoodInfusion>()==null&&Math.Abs(pan.NativeFlavor(true).Basis-5)<.00001,"no B does not transfer basting flavor");
            while(t<12)Tick(true);
            var infused=steak.GetComponent<FoodInfusion>();
            Check(infused&&infused.Face(0).Basis>0&&infused.Face(1).IsEmpty,"active actual hot butter baste transfers to opposite face");
            Check(Math.Abs(infused.Face(0).Basis+pan.NativeFlavor(true).Basis-5)<.000001&&
                Math.Abs(infused.Face(0).Total.Richness+pan.NativeFlavor(true).Total.Richness-10)<.000001&&Math.Abs(pan.butterAmount-100)<.001,
                "baste transfers exact existing extensive taste and no phantom fat/food mass");

            Init();FoodState.All.Clear();pan=NewPan(oilL,.01f,180);
            Check(pan.AcceptNativeFlavor(true,Flavor("scoop",10,4),point),"actual oil receives payload");
            var preview=pan.PreviewNativePhase(32,point,true);
            Check(Math.Abs(preview.Flavor.Total.Richness-10*preview.Mass/100)<.00001&&Math.Abs(pan.NativeFlavor(true).Total.Richness-10)<.00001&&preview.Mass>0,
                "native preview includes proportional independent flavor");
            preview.Flavor.Clear();
            Check(Math.Abs(pan.NativeFlavor(true).Basis-4)<.00001,"mutating native preview cannot debit source flavor");
            var scoop=pan.ExtractNativePhase(32,point,true);
            Check(Math.Abs(scoop.Flavor.Total.Richness+pan.NativeFlavor(true).Total.Richness-10)<.000001&&
                Math.Abs(scoop.Flavor.Basis+pan.NativeFlavor(true).Basis-4)<.000001&&Math.Abs(scoop.Mass+pan.FatAmount-100)<.001,
                "native actual scoop proportion balances independent mass and flavor");
            var dest=NewPan(null,0,20);
            Check(!dest.AcceptNativeFlavor(true,scoop.Flavor,point),"empty native phase refuses phantom flavor");
            float accepted=dest.AddLiquid(oilL,scoop.Oil,scoop.Temperature,point);
            Check(dest.AcceptNativeFlavor(true,scoop.Flavor.Preview(accepted/scoop.Mass),point)&&
                Math.Abs(dest.NativeFlavor(true).Total.Richness-scoop.Flavor.Total.Richness)<.000001,
                "actual native receiving phase accepts matching accepted payload");

            Init(1f/60f);FoodState.All.Clear();pan=NewPan(waterL,.0005f,100);
            Check(pan.AcceptNativeFlavor(false,Flavor("residue",8,3),point),"real small water accepts flavor");
            while(t<20)Tick(false);
            Check(pan.waterAmount<5&&pan.waterAmount>.001f&&Math.Abs(pan.NativeFlavor(false).Total.Richness-8)<.000001,
                "ordinary native evaporation concentrates retained taste without removing dissolved load");
            // Actual hot adjacent fat can finish a tiny remaining water
            // phase quickly; a cool simmering 5g film alone is slow under
            // the existing finite latent model, not an instant disappearance.
            pan.AddLiquid(oilL,100,180,point);
            while(t<100&&pan.HasWater)Tick(false);
            Console.WriteLine($"NATIVE RESIDUE: time {t:F2}, water {pan.waterAmount:F5}, evap {pan.EvaporatedWater:F5}, oil {pan.FatTemperature:F1}");
            var residue=pan.FlavorState.FondSnapshot();
            Check(!pan.HasWater&&pan.NativeFlavor(false).IsEmpty&&Math.Abs(residue.Total.Richness-8)<.000001&&
                Math.Abs(residue.Basis-3)<.000001,"native evaporation concentrates and deposits conserved dry residue instead of losing load");

            Init();FoodState.All.Clear();pan=NewPan(null,0,20);
            Check(pan.AccountMixtureEvaporationHeat(point,1)==0,"cold metal cannot pay latent reduction");
            pan.temperature=200;float metal=pan.temperature;
            float paid=pan.AccountMixtureEvaporationHeat(point,2);
            Check(Math.Abs(paid-2)<.00001&&Math.Abs((metal-pan.temperature)*250*.9f-paid*2256)<.02f,"hot metal pays exact requested latent sensible heat");
            paid=pan.AccountMixtureEvaporationHeat(point,1000);
            Check(paid>0&&paid<1000&&pan.temperature>=84.99f&&pan.temperature<=85.01f,"latent transfer limited by actual warm reservoir energy");

            Init();FoodState.All.Clear();pan=NewPan(null,0,20);
            for(int i=0;i<80;i++)
            {
                float a=i*2.399963f,r=.22f*(float)Math.Sqrt(i/80f);
                var p=new Vector3((float)Math.Cos(a)*r,.15f,(float)Math.Sin(a)*r);
                Check(pan.FlavorState.DepositFond(p,Flavor("bounded",.1)),"finite accepted fond packet");
            }
            Check(pan.FlavorState.FondCount<=24&&Math.Abs(pan.FlavorState.FondSnapshot().Total.Richness-8)<.00001,
                "bounded visual fond spot count merges without losing actual flavor");
        }
        finally {CookerGameFlow.IsFreeCooking=oldMode;}
    }

    static void OvenFoodTests(float step)
    {
        void OvenTick(FoodState food,float air,float tray,MixBatch drips=null)
        {
            Time.deltaTime=step;Time.frameCount++;
            Func<MixBatch,float,float> receive=drips==null?null:new Func<MixBatch,float,float>((b,g)=>drips.Receive(b,g));
            OvenFoodRules.Advance(food,step,air,tray,true,receive);
            if(foodLate!=null&&food)foodLate.Invoke(food,null);
        }
        // Finite signed sensible heat and no cold-cooking invention.
        Init(step);FoodState.All.Clear();
        var sensible=Food(GenericVegetable(),100,new(.07f,.06f,.07f),0);
        sensible.InitializeOvenThermal(sensible.PhysicalProfile.specificHeat,false);
        float before=sensible.ProfileSensibleHeatJoules;Time.frameCount++;
        var receipt=OvenFoodRules.Advance(sensible,step,50,45,true);
        Check(receipt.TotalJoules>0&&Math.Abs(sensible.ProfileSensibleHeatJoules-before-receipt.TotalJoules)<.05f,
            "oven external sensible heat equals actual stored heat before evaporation");
        before=sensible.ProfileSensibleHeatJoules;Time.frameCount++;
        var cool=OvenFoodRules.Advance(sensible,step,10,10,true);
        Check(cool.TotalJoules<0&&Math.Abs(sensible.ProfileSensibleHeatJoules-before-cool.TotalJoules)<.05f,
            "cool actual air/tray receives signed sensible heat");
        Check(Math.Abs(OvenFoodRules.Advance(sensible,step,200,200,true).TotalJoules)<.00001f&&
            Math.Abs(sensible.ProfileSensibleHeatJoules-before-cool.TotalJoules)<.05f,"same frame cannot double-cook supported food");

        var chicken=new IngredientData{name="Legacy chicken fixture",water=.72f,protein=.23f,fat=.03f};
        var potato=new IngredientData{name="Legacy potato fixture",water=.78f,protein=.02f,starch=.18f,sugar=.01f};
        var produce=GenericVegetable();
        foreach(var sample in new[]{
            (data:chicken,mass:220f,size:new Vector3(.16f,.045f,.09f),core:74f,label:"chicken"),
            (data:steakD,mass:350f,size:new Vector3(.25f,.08f,.15f),core:58f,label:"steak"),
            (data:potato,mass:100f,size:new Vector3(.06f,.06f,.06f),core:88f,label:"potato"),
            (data:produce,mass:100f,size:new Vector3(.07f,.04f,.07f),core:70f,label:"profile produce")})
        {
            Init(step);FoodState.All.Clear();var solid=Food(sample.data,sample.mass,sample.size,0);
            var tray=new MixBatch(500);float elapsed=0,golden=-1,burned=-1,target=-1;
            while(elapsed<260&&target<0)
            {
                OvenTick(solid,180,185,tray);elapsed+=step;
                if(golden<0&&solid.browning.Max()>.4f)golden=elapsed;
                if(burned<0&&Enumerable.Range(0,6).Max(i=>solid.Burn(i))>.05f)burned=elapsed;
                if(solid.core>=sample.core)target=elapsed;
            }
            Console.WriteLine($"OVEN {sample.label}: target {target:F1}s core {solid.core:F1}, brown {solid.browning.Max():F2}, golden {golden:F1}, burn {burned:F1}, mass {solid.amount:F2}, tray {tray.Mass:F2}, softness {solid.Softening:F2}");
            Check(target>0&&target<260&&solid.core>=sample.core,"actual dry oven reaches intended core "+sample.label);
            if(sample.label!="profile produce")
                Check(solid.browning.Max()>.40f&&burned<0,"roast has actual golden exterior before intended doneness without burn "+sample.label);
            Check(Math.Abs(solid.amount+solid.EvaporatedWaterGrams+tray.Mass-sample.mass)<.03f,
                "oven solid water and accepted drippings conserve mass "+sample.label);
            float oldCore=solid.core,maxCore=solid.core;
            for(int i=0;i<Math.Ceiling(15/step);i++)
            {Time.frameCount++;Time.deltaTime=step;foodLate.Invoke(solid,null);maxCore=Math.Max(maxCore,solid.core);}
            Check(solid.DonenessCore>=oldCore&&maxCore>=oldCore-.01f,"oven removal retains doneness and possible carryover "+sample.label);
        }

        // Real kneaded dough, not an item named bread. Actual portion uses
        // the same owned MixBatch and cannot invent grams when expanding.
        Init(step);FoodState.All.Clear();
        var dough=new MixBatch();dough.Add(MixIngredient.Flour,70);dough.Add(MixIngredient.Water,45);dough.Advance(20,1.3f);
        for(int i=0;i<12;i++)dough.Advance(2,1.3f);
        Check(dough.Result==MixResult.Dough,"real flour and water knead into dough");
        var doughFood=Food(new IngredientData{water=.39f,starch=.43f,protein=.07f},dough.Mass,new(.095f,.054f,.09f),0);
        doughFood.edible=false;doughFood.gameObject.Add(new MixPortionAppearance()).Configure(dough);
        float initial=dough.Mass,initialBasis=(float)dough.RetainedTasteBasis(MixIngredient.Flour),elapsedBake=0,edibleAt=-1,burnAt=-1;
        var cold=OvenFoodRules.Advance(doughFood,step,20,20,true);
        Check(!doughFood.edible&&dough.BakeProgress==0&&Math.Abs(dough.Mass-initial)<.0001f,"cold actual tray retains raw dough and mass");
        while(elapsedBake<240&&burnAt<0)
        {
            float setting=edibleAt<0||elapsedBake<edibleAt+12f?180f:220f;
            OvenTick(doughFood,setting,setting);elapsedBake+=step;
            if(edibleAt<0&&doughFood.edible)edibleAt=elapsedBake;
            if(dough.BakeBurn>.2f)burnAt=elapsedBake;
        }
        Console.WriteLine($"OVEN DOUGH: edible {edibleAt:F1}s burn {burnAt:F1}s core {doughFood.core:F1}, progress {dough.BakeProgress:F2}, brown {dough.BakeBrown:F2}, water loss {dough.BakeEvaporatedWater:F2}, expansion {dough.BakedExpansion:F2}");
        Check(edibleAt>0&&edibleAt<200&&dough.BakedEdible&&dough.BakedExpansion>1&&dough.BakedExpansion<=1.25f,
            "actual P dough heat produces edible baked structure and bounded expansion");
        Check(Math.Abs(dough.Mass+dough.BakeEvaporatedWater-initial)<.02f&&Math.Abs(doughFood.amount-dough.Mass)<.001f&&
            Math.Abs(dough.RetainedTasteBasis(MixIngredient.Flour)-initialBasis)<.001,"baked portion owns exact actual mass, water loss and no phantom flour");
        Check(burnAt>edibleAt+3f,"dough has a playable edible-before-burn window");
        float portionMass=dough.Mass;var part=dough.Take(portionMass*.4f);
        Check(part.BakedEdible&&part.HasBakingHistory&&part.BakingDescription.Contains("dough")&&Math.Abs(part.Mass+dough.Mass-portionMass)<.001f&&
            Math.Abs(part.BakeEvaporatedWater+dough.BakeEvaporatedWater-(initial-portionMass))<.02f&&
            Math.Abs(part.RetainedTasteBasis(MixIngredient.Flour)+dough.RetainedTasteBasis(MixIngredient.Flour)-initialBasis)<.001,
            "cut/returned baked payload conserves bake and component history");

        // Direct tray meringue and custard are actual mixtures, never a
        // second phantom proxy. Low heat dries foam, higher heat sets custard.
        var foam=new MixBatch();foam.Add(MixIngredient.White,36);foam.Add(MixIngredient.Sugar,42);
        for(int i=0;i<25;i++)foam.Advance(2,1.5f);
        Check(foam.Result==MixResult.Meringue,"actual whipped egg-sugar foam");
        float foamMass=foam.Mass,foamElapsed=0;
        while(foamElapsed<260&&!foam.BakedEdible){OvenFoodRules.AdvanceBatch(foam,step,100,100);foamElapsed+=step;}
        Console.WriteLine($"OVEN FOAM: edible {foamElapsed:F1}s core {foam.Temperature:F1}, progress {foam.BakeProgress:F2}, water {foam.BakeEvaporatedWater:F2}, brown {foam.BakeBrown:F2}, burn {foam.BakeBurn:F2}");
        Check(foam.BakedEdible&&OvenFoodRules.CanLiftBakedBatch(foam)&&foam.BakeBurn<.2f&&foam.BakeEvaporatedWater>0,
            "low dry oven actually sets and dries aerated meringue");
        Check(Math.Abs(foam.Mass+foam.BakeEvaporatedWater-foamMass)<.02f&&Math.Abs(foam.RetainedTasteBasis(MixIngredient.White)-36)<.001,
            "meringue loses actual constituent water while white taste extent is retained");
        var custard=new MixBatch();custard.Add(MixIngredient.Yolk,18);custard.Add(MixIngredient.Milk,90);custard.Add(MixIngredient.Sugar,15);
        float cMass=custard.Mass,cTime=0;
        while(cTime<180&&!custard.BakedEdible){OvenFoodRules.AdvanceBatch(custard,step,100,100);cTime+=step;}
        Console.WriteLine($"OVEN CUSTARD: edible {cTime:F1}s core {custard.Temperature:F1}, progress {custard.BakeProgress:F2}, water {custard.BakeEvaporatedWater:F2}, damage {custard.BakeDamage:F2}");
        Check(custard.BakedEdible&&custard.BakeBurn<.2f&&custard.BakeDamage<.12f&&custard.Temperature<92f&&OvenFoodRules.CanLiftBakedBatch(custard),
            "actual egg-milk tray custard sets before severe damage");
        Check(Math.Abs(custard.Mass+custard.BakeEvaporatedWater-cMass)<.02f&&Math.Abs(custard.RetainedTasteBasis(MixIngredient.Milk)-90)<.001,
            "custard mass and retained milk flavor basis conserved");
        var quicker=new MixBatch();quicker.Add(MixIngredient.Yolk,18);quicker.Add(MixIngredient.Milk,90);quicker.Add(MixIngredient.Sugar,15);
        float quickerTime=0;
        while(quickerTime<180&&!quicker.BakedEdible){OvenFoodRules.AdvanceBatch(quicker,step,140,140);quickerTime+=step;}
        Console.WriteLine($"OVEN CUSTARD140: edible {quickerTime:F1}s core {quicker.Temperature:F1}, damage {quicker.BakeDamage:F2}");
        Check(quicker.BakedEdible&&quicker.BakeDamage<.35f&&quickerTime<cTime,"140 preset faster actual custard, still viable set window");
        for(int i=0;i<Math.Ceiling(100/step);i++)OvenFoodRules.AdvanceBatch(custard,step,220,220);
        Check(custard.BakeDamage>.5f||custard.BakeBurn>.5f,"continued too-hot custard overcooks instead of remaining perfect");
        var already=new MixBatch();already.Add(MixIngredient.Yolk,18);already.Add(MixIngredient.Milk,90);
        already.RecordCookedState(80,.90f,0);OvenFoodRules.AdvanceBatch(already,step,20,20);
        Check(already.BakedEdible,"cold oven contact retains previously genuine set instead of un-cooking it");
        var sauce=new MixBatch();sauce.Add(MixIngredient.Water,60);sauce.Add(MixIngredient.SolubleSolids,8);sauce.ExtraFlavor.Add("test",new TasteLoad(umami:4));
        for(int i=0;i<Math.Ceiling(60/step);i++)OvenFoodRules.AdvanceBatch(sauce,step,170,170);
        Check(!OvenFoodRules.CanLiftBakedBatch(sauce)&&sauce.BakeEvaporatedWater>0&&Math.Abs(sauce.Mass+sauce.BakeEvaporatedWater-68)<.02f&&
            Math.Abs(sauce.ExtraFlavor.Total.Umami-4)<.001,"direct tray liquid remains scoopable actual reduction, not ghost baked solid");

        Init(step);FoodState.All.Clear();
        var butterFood=Food(butterD,20,new(.045f,.035f,.04f),0);
        var fullTray=new MixBatch(1);fullTray.Add(MixIngredient.Oil,1);
        for(int i=0;i<Math.Ceiling(40/step);i++)OvenTick(butterFood,180,190,fullTray);
        Check(butterFood&&Math.Abs(butterFood.amount+butterFood.EvaporatedWaterGrams-20)<.02f&&Math.Abs(fullTray.Mass-1)<.001f,
            "full actual tray cannot consume rejected solid melt");
        var dripTray=new MixBatch(100);
        for(int i=0;i<Math.Ceiling(60/step)&&butterFood;i++)OvenTick(butterFood,180,190,dripTray);
        Check(dripTray[MixIngredient.Butter]>0&&Math.Abs(dripTray.Mass+butterFood.amount+butterFood.EvaporatedWaterGrams-20)<.03f,
            "accepted melt transfers actual butter grams to tray");
    }

    static void CombinedMealTest()
    {
        Init(1f/60);
        pan.AddLiquid(oilL,50,20,new(0,.1f,0));
        pan.temperature=180;
        var fryer=NewPan(oilL,.18f,180);
        fryer.key=Key.J;
        fryer.transform.position=new(1,.07f,0);
        var potato=new IngredientData{ name="PotatoData",water=.78f,protein=.02f,starch=.18f,sugar=.01f };
        var salt=new SeasoningData{name="Salt"};var pepper=new SeasoningData{name="Pepper"};
        var fries=Enumerable.Range(0,16).Select(i => Food(potato,6.25f,new(.03f,.12f,.03f),2)).ToArray();
        void Both(bool baste)
        {
            Time.deltaTime=dt;Time.frameCount++;Keyboard.current[Key.B].isPressed=baste;
            panUpdate.Invoke(pan,null);panUpdate.Invoke(fryer,null);
            foreach(var f in FoodState.All.ToArray())foodLate.Invoke(f,null);
            t+=dt;
        }
        void DropFries()
        {
            for(int i=0;i<fries.Length;i++)
                fries[i].transform.position=new(1+(i%4-1.5f)*.04f,.09f+fries[i].transform.localScale.y*.5f,(i/4-1.5f)*.04f);
        }
        while(t<300&&steak.browning[1]<.6f) Both(false);
        Flip();bool frying=false;
        while(t<300&&steak.browning[0]<.6f)
        {
            if(!frying&&t>=95){DropFries();frying=true;}
            Both(false);
        }
        if(!frying) DropFries();
        AddButter();float nextFlip=t+10;
        bool steakReady=false,friesReady=false;
        while(t<300&&(!steakReady||!friesReady))
        {
            Both(!steakReady);
            if(!steakReady&&t>=nextFlip){Flip();nextFlip=t+10;}
            if(!steakReady&&steak.core>=60)
            {
                steak.transform.position=new(3,.1f,0);steakReady=true;
                for(int face=0;face<2;face++){steak.AddSeasoning(salt,3,face);steak.AddSeasoning(pepper,2,face);}
            }
            if(!friesReady&&fries.All(f=>f.core>=92&&f.browning.OrderByDescending(x=>x).Take(2).Average()>=.5f))
            {
                friesReady=true;
                foreach(var f in fries){f.transform.position=new(3,.2f,0);f.AddSeasoning(salt,1,0);f.AddSeasoning(pepper,1,0);}
            }
        }
        var recipe=new Order{dishName="Steak & fries",items=new[]{
            new Requirement{ingredient=steakD,minAmount=280,minCore=58,maxCore=68,minCrust=.6f,maxCrust=1.3f,bothSides=true,
                seasonings=new[]{new SeasoningNeed{seasoning=salt,min=2,max=5},new SeasoningNeed{seasoning=pepper,min=1.5f,max=3}}},
            new Requirement{ingredient=potato,minAmount=80,minCore=88,maxCore=100,minCrust=.5f,maxCrust=1.3f,
                seasonings=new[]{new SeasoningNeed{seasoning=salt,min=.5f,max=1.5f},new SeasoningNeed{seasoning=pepper,min=.5f,max=1.5f}}}}};
        var result=PlateJudge.Evaluate(recipe,fries.Append(steak).ToArray());
        Console.WriteLine($"Combined meal: {t:F1}s score {result.Score}; steak core {steak.core:F1}, fries core {fries[0].core:F1}");
        Check(steakReady&&friesReady&&result.Score==100,"concurrent steak and 16 thin fries make a complete first ticket");
    }

    static void ServiceTests()
    {
        Init();
        steakD.name = "SteakData";
        var salt = new SeasoningData { name = "Salt" };
        var pepper = new SeasoningData { name = "Pepper" };
        var potato = new IngredientData { name = "PotatoData" };
        Requirement steakReq = new() {
            ingredient = steakD, minAmount = 280, minCore = 58, maxCore = 68, minCrust = .6f, maxCrust = 1.3f,
            bothSides = true, seasonings = new[] {new SeasoningNeed { seasoning = salt, min=2, max=5 },
                new SeasoningNeed { seasoning=pepper, min=1.5f,max=3 }} };
        Requirement fryReq = new() {
            ingredient = potato, minAmount=80, minCore=88,maxCore=100,minCrust=.5f,maxCrust=1.3f,
            seasonings=new[] { new SeasoningNeed { seasoning=salt,min=.5f,max=1.5f }, new SeasoningNeed { seasoning=pepper,min=.5f,max=1.5f }} };
        var first = new Order { dishName="Steak & fries",items=new[] {steakReq,fryReq} };
        var second = new Order { dishName="Fries",items=new[] {fryReq} };
        var third = new Order { dishName="Medium-well steak",items=new[] {new Requirement {
            ingredient=steakD,minAmount=280,minCore=68,maxCore=76,minCrust=.6f,maxCrust=1.3f,
            bothSides=true,seasonings=steakReq.seasonings }} };
        var fries = Enumerable.Range(0,4).Select(i => Food(potato,25,new(.06f,.12f,.06f),i*.06f)).ToArray();
        steak.core=62; steak.browning[0]=.8f;steak.browning[1]=.9f;
        for(int i=0;i<2;i++){steak.AddSeasoning(salt,3,i);steak.AddSeasoning(pepper,2,i);}
        foreach(var f in fries){f.core=93;f.browning[0]=.8f;f.browning[1]=.8f;f.AddSeasoning(salt,1,0);f.AddSeasoning(pepper,1,0);}
        var all = fries.Append(steak).ToArray();
        var empty = PlateJudge.Evaluate(first,Array.Empty<FoodState>());
        Check(!empty.HasFood && empty.Score==0,"empty plate cannot serve");
        var perfect = PlateJudge.Evaluate(first,all);
        Check(perfect.Score==100,"first correctly completed meal scores 100");
        Check(PlateJudge.Evaluate(first,new[]{steak}).Score==50,"missing fries scores 50");
        Check(PlateJudge.Evaluate(second,fries).Score==100,"fries-only ticket scores 100");
        Check(PlateJudge.Evaluate(second,all).Score==80,"extra steak penalizes fries ticket");
        Check(PlateJudge.Evaluate(second,new[]{fries[0]}).Score==31,"tiny portion caps score by mass");
        fries[0].core=20;
        Check(PlateJudge.Evaluate(second,fries).Score==91,"raw quarter penalized proportionally");
        fries[0].core=93;fries[0].browning[2]=1.7f;
        Check(PlateJudge.Evaluate(second,fries).Score==94,"burnt face penalized even with golden other faces");
        fries[0].browning[2]=0;
        fries[0].AddSeasoning(salt,-1,0);fries[1].AddSeasoning(salt,1,0);
        var uneven=PlateJudge.Evaluate(second,fries);
        Check(uneven.Score==95 && uneven.Feedback.Contains("uneven"),"uneven seasoning cannot hide behind an average");
        Check(PlateJudge.Evaluate(third,new[]{steak}).Score==65,"medium-rare steak fails medium-well doneness");
        steak.core=72;
        Check(PlateJudge.Evaluate(third,new[]{steak}).Score==100,"medium-well steak scores 100");
        var shift=new ServiceSession(3);
        Check(!shift.Submit(perfect)&&shift.Phase==ServicePhase.Arriving,"arrival blocks serving");
        Check(shift.Arrive()&&!shift.Submit(empty)&&shift.Phase==ServicePhase.Cooking,"empty does not advance shift");
        Check(shift.Submit(perfect)&&!shift.Submit(perfect)&&shift.Results.Count==1,"one immutable result per guest");
        Check(shift.Advance()&&shift.OrderIndex==1&&shift.Phase==ServicePhase.Arriving,"second customer arrives");
        Check(!shift.Advance()&&shift.Arrive()&&shift.Submit(uneven),"judged state is required to advance");
        Check(shift.Advance()&&shift.OrderIndex==2&&shift.Arrive(),"third customer arrives");
        Check(shift.Submit(PlateJudge.Evaluate(third,new[]{steak}))&&!shift.Advance()&&shift.Phase==ServicePhase.Finished,"three guests ends shift");
        Check(shift.AverageScore==98&&!shift.Submit(perfect)&&!shift.Advance(),"final summary stable");
        Check(new ServiceSession(3).Results.Count==0,"new shift starts with zero scores");
    }

    static void CookSteakForRest(float target, float step)
    {
        Init(step);
        pan.AddLiquid(oilL,50,20,new(0,.1f,0));pan.temperature=180;
        while(t<300&&steak.browning[1]<.6f) Tick(false);
        Flip();while(t<300&&steak.browning[0]<.6f) Tick(false);
        AddButter();float nextFlip=t+10;
        while(t<300&&steak.core<target)
        {
            Tick(true);if(t>=nextFlip){Flip();nextFlip=t+10;}
        }
        steak.transform.position=new(3,.1f,0);
    }

    static void RestTrace(float step=1f/60f, bool verify=false)
    {
        CookSteakForRest(58,step);
        float start=t, initial=steak.core, max=initial, at30=initial, at60=initial;
        float oldCrust=steak.browning[0];
        Console.WriteLine($"STEAK removal t={t:F1}s core {steak.core:F2} face avg {steak.temperature:F2} faces {string.Join(",",steak.surfaceTemp.Select(v=>v.ToString("F1")))}");
        foreach(float seconds in new[]{5f,10f,20f,30f,45f,60f,90f,120f,180f,300f})
        {
            while(t<start+seconds){Tick(false);max=Math.Max(max,steak.core);}
            if(seconds==30)at30=steak.core;
            if(seconds==60)at60=steak.core;
            Console.WriteLine($"STEAK rest {seconds:F0}s core {steak.core:F2}, avg {steak.temperature:F2}, peak {steak.DonenessCore:F2}");
        }
        if(verify){
            Check(max-initial>=3f&&max-initial<=7f,"steak gains 3–7 degrees after removing heat");
            Check(at30>initial+2&&at60>initial,"steak holds a usable warm serving window");
            Check(steak.core<max&&steak.core>20&&steak.DonenessCore>=max-.01f,"rest cools eventually without reversing doneness");
            Check(steak.browning[0]==oldCrust,"resting creates no new pan crust");
        }
        var salt=new SeasoningData{name="Salt"};var pepper=new SeasoningData{name="Pepper"};
        steakD.name="SteakData";
        for(int i=0;i<2;i++){steak.AddSeasoning(salt,3,i);steak.AddSeasoning(pepper,2,i);}
        var recipe=new Order{dishName="Steak",items=new[]{new Requirement{ingredient=steakD,minAmount=280,minCore=58,maxCore=68,minCrust=.6f,maxCrust=1.3f,bothSides=true,
            seasonings=new[]{new SeasoningNeed{seasoning=salt,min=2,max=5},new SeasoningNeed{seasoning=pepper,min=1.5f,max=3}}}}};
        if(verify){
            var judged=PlateJudge.Evaluate(recipe,new[]{steak});
            Check(judged.Score==100&&judged.Feedback.Contains("Serving core"),"cooled cooked steak is not judged raw; serving temperature is separate");
            var cut=Food(steakD,steak.amount/2,new(.125f,.08f,.15f),3);
            cut.core=steak.core;cut.surfaceTemp=(float[])steak.surfaceTemp.Clone();cut.surfaceTemp[3]=steak.core;cut.InheritDoneness(steak,3);
            Check(Math.Abs(cut.DonenessCore-steak.DonenessCore)<.01f&&Math.Abs(cut.DonenessSurface(3)-steak.DonenessCore)<.01f,"cut interior retains historical doneness rather than old crust");
        }

        Init(step);FoodState.All.Clear();
        var potatoD=new IngredientData{water=.78f,protein=.02f,starch=.18f,sugar=.01f};
        pan.oilLiquid=oilL;pan.liquid=oilL;pan.temperature=180;pan.level=.18f;
        var fry=Food(potatoD,25,new(.06f,.12f,.06f),0);
        while(t<200&&(fry.core<88||fry.browning.OrderByDescending(x=>x).Take(2).Average()<.5f))Tick(false);
        fry.transform.position=new(3,.1f,0);start=t;
        float initialFry=fry.core,peakFry=fry.core;
        Console.WriteLine($"FRY removal t={t:F1}s core {fry.core:F2} avg {fry.temperature:F2}");
        foreach(float seconds in new[]{5f,10f,20f,30f,45f,60f,90f,120f})
        {
            while(t<start+seconds){Tick(false);peakFry=Math.Max(peakFry,fry.core);CheckCoreLimit(fry.core);}
            Console.WriteLine($"FRY rest {seconds:F0}s core {fry.core:F2}, avg {fry.temperature:F2}");
        }
        if(verify){
            Check(peakFry>initialFry&&peakFry<=100f,"moist fries continue cooking within boiling limit");
            Check(fry.core<peakFry&&fry.DonenessCore>=peakFry-.01f,"fries cool but cannot become uncooked");
        }
    }

    static void RestingSkill(float step)
    {
        CookSteakForRest(55,step);
        float start=t;
        while(t<start+45)Tick(false);
        Console.WriteLine($"EARLY PULL: 55 → {steak.core:F2}, peak {steak.DonenessCore:F2}");
        Check(steak.DonenessCore>=58&&steak.DonenessCore<=68,"slightly early removal plus rest can finish first steak ticket");

        CookSteakForRest(66,step);
        start=t;
        while(t<start+45)Tick(false);
        Console.WriteLine($"LATE PULL: 66 → {steak.core:F2}, peak {steak.DonenessCore:F2}");
        Check(steak.DonenessCore>68,"late removal can overshoot medium-rare during rest");

        Init(step);FoodState.All.Clear();pan.on=false;
        var data=new IngredientData{water=.7f};
        var thick=Food(data,350,new(.25f,.08f,.15f),3);
        var thin=Food(data,6.25f,new(.03f,.12f,.03f),4);
        thick.core=thin.core=80;
        thick.surfaceTemp=Enumerable.Repeat(80f,6).ToArray();
        thin.surfaceTemp=Enumerable.Repeat(80f,6).ToArray();
        var raw=Food(data,100,new(.1f,.1f,.1f),5);
        while(t<60)Tick(false);
        Check(thin.core+3f<thick.core,"small pieces cool faster than a whole thick steak");
        Check(Math.Abs(raw.core-20)<.001f&&Math.Abs(raw.temperature-20)<.001f,"ambient food gains no heat on the worktop");

        // A no-convection fixture must redistribute heat without creating it.
        Init(step);FoodState.All.Clear();
        var insulated=Food(data,350,new(.25f,.08f,.15f),3);
        insulated.core=58;insulated.surfaceTemp=new[]{150f,100f,50f,50f,50f,50f};
        typeof(FoodState).GetField("ambientCoolingRate",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(insulated,0f);
        float[] w={.25f*.15f,.25f*.15f,.08f*.15f,.08f*.15f,.25f*.08f,.25f*.08f};
        float energy()=>.75f*insulated.core+.25f*insulated.surfaceTemp.Select((v,i)=>v*w[i]).Sum()/w.Sum();
        float before=energy();
        while(t<90)Tick(false);
        Check(Math.Abs(energy()-before)<.025f&&insulated.core>58,"shell/core conduction conserves thermal energy without ambient losses");
    }

    static void FatEdgeRecipe(float step)
    {
        Init(step);
        // A deliberate fat-cap pre-sear should still leave headroom for
        // browning both broad faces and a butter-basted finish.
        steak.transform.quarterTurnsX=1;
        steak.transform.position=new(-.03f,.09f+steak.transform.worldSize.y*.5f,0);
        while(t<30)Tick(false);
        float prepFat=pan.renderedFatAmount;
        steak.transform.quarterTurnsX=0;
        steak.transform.position=new(-.03f,.09f+steak.transform.worldSize.y*.5f,0);
        while(t<300&&steak.browning[1]<.6f&&steak.core<75)Tick(false);
        Flip();
        while(t<450&&steak.browning[0]<.6f&&steak.core<75)Tick(false);
        float beforeBaste=steak.core;
        Check(prepFat>1f&&beforeBaste<58&&steak.browning[0]>=.6f&&steak.browning[1]>=.6f,
            "fat-cap pre-sear leaves room for two broad sears and butter finishing");
        AddButter();float nextFlip=t+10;
        while(t<600&&steak.core<58)
        {
            Tick(true);if(t>=nextFlip){Flip();nextFlip=t+10;}
        }
        Check(steak.core>=58&&steak.core<=68&&steak.browning[0]<=1.3f&&steak.browning[1]<=1.3f&&steak.browning.Max()<=1.5f,
            "fat-cap-first recipe still achieves a valid steak");
        Check(steak.amount>=280&&Math.Abs(steak.amount+pan.renderedFatAmount-350)<.1f,
            "fat-cap-first steak retains order quantity and mass");
        Console.WriteLine($"FAT-CAP-FIRST {t:F1}s | prep {prepFat:F2}g, total rendered {pan.renderedFatAmount:F2}g, before baste core {beforeBaste:F1}, final core {steak.core:F2}, crust {steak.browning[0]:F2}/{steak.browning[1]:F2}");
    }

    static void FatRendering(float step)
    {
        Init(step);
        Check(Math.Abs(steak.InitialFatGrams-35)<.001f&&Math.Abs(steak.RemainingFatGrams-35)<.001f&&steak.RemainingFatFraction==1f,"350g steak begins with 35g solid lipid");
        steak.transform.position=new(3,.1f,0); // off the pan, even with a hot stove
        while(t<20)Tick(false);
        Check(pan.renderedFatAmount==0&&Math.Abs(steak.amount-350)<.001f,"no rendering off the heat");
        Init(step);pan.on=false;pan.temperature=20;
        while(t<20)Tick(false);
        Check(pan.renderedFatAmount==0&&steak.RemainingFatFraction==1,"cold contact cannot render fat");

        float CookEdge(int turns)
        {
            Init(step);steak.transform.quarterTurnsX=turns;
            steak.transform.position=new(-.03f,.09f+steak.transform.worldSize.y*.5f,0);
            while(t<45)Tick(false);
            float rendered=pan.renderedFatAmount;
            Console.WriteLine($"FAT CONTACT {turns}: {rendered:F2}g in 45s, solid {steak.RemainingFatGrams:F2}g, steak total {steak.amount:F2}g");
            Check(Math.Abs((steak.amount+rendered)-350)<.06f&&Math.Abs((steak.RemainingFatGrams+rendered)-35)<.025f,
                "rendering conserves solid + pan lipid and total mass");
            Check(!pan.HasBastingButter&&Math.Abs(pan.FatAmount-rendered)<.001f,"rendered fat is not butter and cannot activate basting");
            return rendered;
        }
        float broad=CookEdge(0);
        float lean=CookEdge(3); // local -Z side
        float cap=CookEdge(1); // local +Z fat cap
        Check(cap>broad*2&&cap>lean*4&&broad>lean,"fat-cap edge renders more than broad and lean edges");

        var src=steak;
        float parentAmount=src.amount,parentFat=src.RemainingFatGrams,parentInitial=src.InitialFatGrams;
        var left=Food(steakD,parentAmount*.8f,new(.25f,.08f,.12f),3);
        var right=Food(steakD,parentAmount*.2f,new(.25f,.08f,.03f),3.3f);
        left.InheritFatSlice(src,2,-.5f,.3f);
        right.InheritFatSlice(src,2,.3f,.5f);
        Check(Math.Abs(left.amount+right.amount-parentAmount)<.001f&&Math.Abs(left.RemainingFatGrams+right.RemainingFatGrams-parentFat)<.001f,
            "cutting after render conserves total solid and fat mass");
        Check(Math.Abs(left.InitialFatGrams+right.InitialFatGrams-parentInitial)<.001f&&right.RemainingFatGrams>left.RemainingFatGrams*4,
            "cap slice inherits most of fat budget rather than arbitrary fresh fat");
        Check(Math.Abs(right.FatMaskMin.z-.8f)<.0001f&&Math.Abs(right.FatMaskSize.z-.2f)<.0001f&&right.RemainingFatFraction<=src.RemainingFatFraction+.0001f,
            "cut mask is remapped into original ingredient space and melt fraction preserved");
        Check(Math.Abs(FatMaskGeometry.Weight(Vector3.zero,Vector3.one)-1f)<.0001f,
            "fat mask geometric weights normalize to original mass");
        var nestedA=Food(steakD,right.amount*.5f,new(.125f,.08f,.03f),3);
        var nestedB=Food(steakD,right.amount*.5f,new(.125f,.08f,.03f),3.2f);
        nestedA.InheritFatSlice(right,0,-.5f,0);
        nestedB.InheritFatSlice(right,0,0,.5f);
        Check(Math.Abs(nestedA.RemainingFatGrams+nestedB.RemainingFatGrams-right.RemainingFatGrams)<.001f&&
              Math.Abs(nestedB.FatMaskMin.x-.5f)<.0001f,"repeated cuts preserve continuous mask and mass");

        Init(step);pan=NewPan(oilL,.22f,180);
        float fullAmount=steak.amount;
        while(t<45)Tick(false);
        Check(pan.renderedFatAmount==0f&&Math.Abs(steak.amount-fullAmount)<.001f,
            "full vessel does not silently consume solid fat");
        Check(Math.Abs(pan.oilAmount-2200)<.1f,"full fryer retains authored oil");
        Init(step);FoodState.All.Clear();
        pan=NewPan(oilL,.03f,180);
        pan.AddLiquid(butterL,30,30,new(0,.1f,0));
        pan.AddRenderedFat(renderedFatL,15,145,new(0,.1f,0));
        pan.AddLiquid(oilL,99999,20,new(0,.1f,0));
        float fullPrevious=pan.renderedFatAmount;
        Check(pan.AddRenderedFat(renderedFatL,10,145,new(0,.1f,0))==0f&&pan.renderedFatAmount==fullPrevious,
            "near-full floating-point depth residue cannot consume even trace fat");

        Init(step);FoodState.All.Clear();
        pan=NewPan(oilL,.03f,180);
        float tallowAdded=pan.AddRenderedFat(renderedFatL,15,145,new(0,.1f,0));
        float butterAdded=pan.AddLiquid(butterL,30,30,new(0,.1f,0));
        Check(tallowAdded==15&&butterAdded==30&&pan.renderedFatAmount==15&&pan.butterAmount==30&&Math.Abs(pan.oilAmount-300)<.01f,
            "rendered beef fat mixes with oil and butter without losing mass");
        Check(Math.Abs(pan.FatDepth-.0345f)<.00001f&&pan.HasBastingButter,
            "mixed fat depth and butter basting remain correct");
        float waterAdded=pan.AddLiquid(waterL,40,20,new(0,.1f,0));
        Check(waterAdded==40&&pan.MixedWaterAndFat&&pan.WaterDepth>0&&pan.FatDepth>0,
            "rendered fat does not merge with water phase");
        while(t<25)Tick(false);
        Check(Math.Abs(pan.renderedFatAmount-15)<.01f&&Math.Abs(pan.butterAmount-30)<.01f&&Math.Abs(pan.oilAmount-300)<.1f,
            "water evaporation never consumes the rendered or other fats");
        Check(Math.Abs(pan.waterAmount+pan.EvaporatedWater-waterAdded)<.2f,
            "water still has independent conserved evaporation");
    }

    static void GrayBandTests(float step)
    {
        Init(step);
        Check(steak.GrayBandDepth(0)==0 && steak.GrayBandDepth(1)==0,"raw steak has no gray band");
        Check(steak.VisualOilFilm(0)==0 && steak.VisualOilFilm(1)==0,"raw steak has no phantom oil coating");
        while(t<70f)Tick(false);
        float depth=steak.GrayBandDepth(1), upper=steak.GrayBandDepth(0);
        Console.WriteLine($"GRAY BAND first sear: {depth*1000:F2}mm | opposite {upper*1000:F2}mm | core {steak.core:F1}");
        Check(depth>.0015f && depth<.006f && depth>upper+.001f,
            "a fast sear creates a narrow gray band on the hot face, not the opposite face");
        while(t<140f)Tick(false);
        float longer=steak.GrayBandDepth(1);
        Check(longer>depth+.0005f && longer<.010f,"prolonged hot contact thickens the gray band");
        steak.transform.position=new(1,.1f,0);float restStart=t;
        while(t<restStart+60f)Tick(false);
        Check(steak.GrayBandDepth(1)>=longer,"gray band persists through carryover and cooling");
        var slice=Food(steakD,steak.amount*.5f,new(.125f,.08f,.15f),2);
        slice.InheritFatSlice(steak,0,-.5f,0f);
        Check(Math.Abs(slice.GrayBandDepth(1)-steak.GrayBandDepth(1))<.00001f &&
            slice.GrayBandDepth(3)<.00001f,"cross cut preserves the cooked broad surfaces, not phantom crust on new face");
        // A slice parallel to and just inside the original browned face
        // exposes denatured flesh if it intersects the historical band.
        var thin=Food(steakD,steak.amount*.95f,new(.25f,.076f,.15f),3);
        float retainedDistance=steak.transform.localScale.y*.02f;
        thin.InheritFatSlice(steak,1,-.48f,.5f);
        Check(Math.Abs(thin.GrayBandDepth(1)-Math.Max(0,steak.GrayBandDepth(1)-retainedDistance))<.00001f,
            "cut plane offsets inherited penetration in physical meters");
        var potato=Food(new IngredientData{starch=.2f,water=.75f},100,new(.12f,.12f,.12f),4);
        potato.surfaceTemp[0]=170;Time.deltaTime=step;Time.frameCount++;
        potato.TryBeginCooking();foodLate.Invoke(potato,null);
        Check(potato.GrayBandDepth(0)==0,"potato does not use meat denaturation band");
        Init(step);FoodState.All.Clear();
        pan=NewPan(oilL,.18f,180);
        steak=Food(steakD,350,new(.25f,.08f,.15f),0);
        while(t<5)Tick(false);
        Check(steak.VisualOilFilm(0)>.95f&&steak.VisualOilFilm(1)>.95f,"actual immersed fat contact leaves a glossy oil film");
        var coated=Food(steakD,steak.amount*.5f,new(.125f,.08f,.15f),2);
        coated.InheritDoneness(steak,3);
        Check(coated.VisualOilFilm(1)>.95f && coated.VisualOilFilm(3)==0f,"cut preserves coating on exterior without oil on fresh face");
        steak.transform.position=new(2,.1f,0);float wait=t;
        while(t<wait+20)Tick(false);
        Check(steak.VisualOilFilm(1)>.65f&&steak.VisualOilFilm(1)<.95f,"oil film fades gradually after removal");
        steak.UpdateVisualOilFilm(1,false,true,4);
        Check(steak.VisualOilFilm(1)<.01f,"water contact removes visual oil film");
    }

    static void FluidFieldTests(float step)
    {
        var field=new LiquidSurfaceField();
        field.SetUniform(0);
        field.Deposit(.0005f,-.21f,.14f);
        float initialCoverage=field.Coverage(.00015f);
        float initialLocal=field.Sample(-.21f,.14f);
        Check(initialCoverage>0f && initialCoverage<.20f && initialLocal>.0005f &&
            field.Sample(.22f,-.14f)<.000001f,"a small melt starts locally instead of covering the entire pan");
        for(float t=0;t<3f;t+=step)field.Advance(step,11f);
        Check(Math.Abs(field.MeanDepth-.0005f)<.000002f &&
            field.Coverage(.00015f)>initialCoverage && field.Sample(-.21f,.14f)<initialLocal,
            "spreading conserves depth and grows wet coverage progressively");
        field.Deposit(.0003f,.23f,-.16f);
        Check(Math.Abs(field.MeanDepth-.0008f)<.000002f && field.Sample(.23f,-.16f)>.0005f,
            "a second pour creates a distinct spatial deposit without losing volume");
        for(float t=0;t<13f;t+=step)field.Advance(step,10f);
        Check(Math.Abs(field.MeanDepth-.0008f)<.000002f && field.Coverage(.00015f)>.99f,
            "larger liquid amount settles into an even shallow layer");
        field.MatchMean(.0004f);
        Check(Math.Abs(field.MeanDepth-.0004f)<.000002f,"mean matching conserves evaporation reduction");
        field.SetUniform(0);field.Deposit(.0001f,0,0);
        for(float t=0;t<14f;t+=step)field.Advance(step,7f);
        Check(field.Coverage(.00012f)>0f && field.Coverage(.00012f)<.95f &&
            Math.Abs(field.MeanDepth-.0001f)<.000002f,"trace butter remains a visible localized puddle");
        Init(step);FoodState.All.Clear();
        pan=NewPan(null,0,25);pan.on=false;
        Check(pan.AddLiquid(oilL,5,20,new(-.10f,.12f,.07f))==5f &&
            pan.FatCoverage<.2f && pan.LiquidImpactSequence==1,
            "cool bottle pour enters local fat layer and triggers impact");
        Check(pan.LocalLiquidSurfaceY(new(-.1f,.12f,.07f))>pan.LocalLiquidSurfaceY(new(.1f,.12f,-.07f)),
            "local surface rises at impact before spreading");
        pan=NewPan(waterL,.05f,20);pan.on=false;
        steak=Food(steakD,350,new(.25f,.08f,.15f),0);
        Tick(false);
        Check(pan.LiquidImpactSequence==1 && pan.LiquidImpactIntensity>0f,
            "cold water reacts to new food immersion");
        for(float t=0;t<.5f;t+=step)Tick(false);
        Check(pan.LiquidImpactSequence==1,"stationary submerged food does not repeatedly trigger splash");
        steak.transform.position=new(1,.1f,0);Tick(false);
        steak.transform.position=new(0,.13f,0);Tick(false);
        Check(pan.LiquidImpactSequence==2,"removed and returned food creates a fresh splash");
    }

    static void NativeScoopTests()
    {
        var field=new LiquidSurfaceField();
        field.SetUniform(.02f);
        float available=field.AvailableDepth(0,0,.23f);
        Check(available>.002f&&available<.02f,"local scoop footprint has only proportional available depth");
        float removed=field.Withdraw(.001f,0,0,.23f);
        Check(Math.Abs(removed-.001f)<.000001f&&Math.Abs(field.MeanDepth-.019f)<.000002f,
            "scoop withdraws exact mean-equivalent volume");
        Check(field.Sample(0,0)<.02f&&Math.Abs(field.Sample(.40f,0)-.02f)<.000001f,
            "scooping removes local volume, not remote liquid");
        field.SetUniform(0);field.Deposit(.001f,-.2f,0);
        Check(field.Withdraw(.0001f,.35f,0,.18f)==0f,"remote dry scoop cannot access puddle");
        float excess=field.Withdraw(.005f,-.2f,0,.35f);
        Check(Math.Abs(excess-.001f)<.000002f&&Math.Abs(field.MeanDepth)<.000002f,"overlarge scoop takes only available exact depth");

        Init();FoodState.All.Clear();
        pan=NewPan(oilL,.18f,180);
        pan.on=false;
        var point=new Vector3(0,.15f,0);
        var preview=pan.PreviewNativeLiquid(32f,point);
        float old=pan.TotalLiquidAmount;
        Check(Math.Abs(preview.Mass-32)<.001f&&Math.Abs(preview.Oil-32)<.001f&&preview.Temperature>150f,
            "native oil preview returns actual hot mass");
        Check(Math.Abs(pan.TotalLiquidAmount-old)<.0001f,"preview cannot debit native mass");
        var scooped=pan.ExtractNativeLiquid(32f,point);
        Check(Math.Abs(scooped.Mass-preview.Mass)<.001f&&Math.Abs(pan.TotalLiquidAmount+scooped.Mass-old)<.001f,
            "native scoop debits exact grams and preserves temperature");
        var receiver=NewPan(null,0f,20);
        receiver.on=false;
        float accepted=receiver.AddLiquid(oilL,scooped.Oil,scooped.Temperature,point);
        Check(Math.Abs(accepted-scooped.Mass)<.001f&&Math.Abs(receiver.TotalLiquidAmount+pan.TotalLiquidAmount-old)<.001f,
            "pan-to-pan native transfer conserves material");

        pan=NewPan(null,0f,20);pan.on=false;
        float water=pan.AddLiquid(waterL,100f,20,new(-.10f,.12f,0));
        Check(Math.Abs(water-100f)<.001f&&pan.PreviewNativeLiquid(50,new(.15f,.12f,0)).Mass<=.001f,
            "dry side of a localized water pour rejects scoop");
        var local=pan.ExtractNativeLiquid(50,new(-.10f,.12f,0));
        Check(local.Water>0&&Math.Abs(pan.waterAmount+local.Water-water)<.001f,
            "water scoop from actual puddle preserves finite grams");
        pan=NewPan(waterL,.025f,20);pan.on=false;
        pan.AddLiquid(oilL,100f,20,new(0,.12f,0));
        pan.AddLiquid(butterL,50f,20,new(0,.12f,0));
        var fat=pan.ExtractNativeLiquid(40,point);
        Check(fat.Water==0&&fat.Oil>0&&fat.Butter>0&&Math.Abs(fat.Butter/fat.Oil-.5f)<.001f,
            "top mixed fat scoop exhibits real oil/butter composition without scooping water");
        var under=pan.ExtractNativePhase(25f,point,false);
        Check(under.Water>0&&under.Oil==0&&under.Butter==0,"intentional stir can draw actual water phase");
        pan=NewPan(oilL,.18f,20);pan.on=false;
        pan.MixtureReservedDepth=.03f;
        accepted=pan.AddLiquid(oilL,500f,20,point);
        Check(Math.Abs(accepted-100f)<.02f&&pan.AddLiquid(oilL,1f,20,point)==0,
            "native pour respects shared native/compositional capacity");
    }

    static void NewMeatRecipe(string name,IngredientData data,float grams,Vector3 size,float target,float step)
    {
        Init(step);FoodState.All.Clear();
        steak=Food(data,grams,size,-.03f);
        pan.AddLiquid(oilL,25,20,new(0,.1f,0));pan.temperature=180;
        while(t<150&&steak.browning[1]<.50f)Tick(false);
        Flip();
        while(t<250&&steak.browning[0]<.50f)Tick(false);
        AddButter();
        float nextFlip=t+8;
        while(t<400&&steak.core<target)
        {
            Tick(true);
            if(t>=nextFlip){Flip();nextFlip=t+8;}
        }
        Console.WriteLine($"NEW MEAT {name} t={t:F1}s | core={steak.core:F2} | crust={steak.browning[0]:F2}/{steak.browning[1]:F2}");
        Check(steak.core>=target && steak.core<target+1 && steak.browning[0]>=.45f &&
            steak.browning[1]>=.45f && steak.browning.Max()<1.45f,
            name+" can reach intended game doneness with shallow sear and active butter finishing without burning");
        Check(!steak.HasRenderableFat && pan.renderedFatAmount==0f,name+" does not produce beef fat");
    }

    static void NewSupplyTests(float step)
    {
        // Composition mirrors the scene-authored data, but uses the actual
        // production cooking rules, no dedicated recipe shortcut.
        NewMeatRecipe("Chicken",new IngredientData{water=.74f,fat=.04f,protein=.22f,starch=0,sugar=0,midTemp=54,doneTemp=74},220,new(.23f,.065f,.14f),74f,step);
        NewMeatRecipe("Salmon",new IngredientData{water=.66f,fat=.13f,protein=.21f,starch=0,sugar=0,midTemp=46,doneTemp=63},180,new(.22f,.05f,.14f),63f,step);
    }

    static void Main(string[] args){
        if(args.Length>0&&args[0]=="supplies"){NewSupplyTests(1f/60);return;}
        if(args.Length>0&&args[0]=="fluid"){FluidFieldTests(1f/60);return;}
        if(args.Length>0&&args[0]=="oven-food"){foreach(float step in new[]{1f/30f,1f/60f,1f/120f})OvenFoodTests(step);return;}
        if(args.Length>0&&args[0]=="sauce-pan"){SaucePanTests();return;}
        if(args.Length>0&&args[0]=="ingredient-assets"){AuthoredProduceThermalTests();return;}
        if(args.Length>0&&args[0]=="ingredient-profile"){foreach(float step in new[]{1f/30f,1f/60f,1f/120f})PhysicalProfileTests(step);return;}
        if(args.Length>0&&args[0]=="liquid-thermal"){foreach(float step in new[]{1f/30f,1f/60f,1f/120f})LiquidThermalTests(step);return;}
        if(args.Length>0&&args[0]=="native-scoop"){NativeScoopTests();return;}
        if(args.Length>0&&args[0]=="gray-band"){GrayBandTests(1f/60);return;}
        if(args.Length>0&&args[0]=="rest-trace"){RestTrace();return;}
        ServiceTests();
        CombinedMealTest();
        var mediumWell=Run("oil then butter",1f/60,68,76);
        Check(mediumWell.pass,"medium-well ticket attainable with shallow oil, searing then butter baste");
        float[] steps=args.Length>0?new[]{float.Parse(args[0])}:new[]{1f/30,1f/60,1f/120};
        float previous=0;
        foreach(float step in steps){
            var good=Run("sear then butter",step);var oilGood=Run("oil then butter",step);var dry=Run("dry only",step);var early=Run("early butter",step);var passive=Run("butter no B",step);var dryB=Run("dry B",step);
            Check(good.pass&&good.time>=120&&good.time<=210,"sear then active baste reaches the order in 2–3.5 minutes");
            Check(oilGood.pass&&oilGood.time>100&&oilGood.time<175,"shallow oil then butter is a valid alternate recipe");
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
            HeatAndMixing(step);
            LiquidThermalTests(step);
            RestTrace(step,true);
            RestingSkill(step);
            FatRendering(step);
            FatEdgeRecipe(step);
            GrayBandTests(step);
            FluidFieldTests(step);
            NewSupplyTests(step);
        }
    }
}
