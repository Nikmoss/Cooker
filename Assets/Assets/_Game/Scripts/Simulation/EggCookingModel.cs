using UnityEngine;

public enum EggForm { Shell, Peeled, Fried, Poached, Beaten, Omelette, Scrambled, BoiledHalf }
public enum EggHeatMode { Rest, Boil, Fry, Poach, DryShell, Bake }
public readonly struct EggBakeHeatReceipt
{
    public readonly float AirJoules,TrayJoules;
    public EggBakeHeatReceipt(float air,float tray){AirJoules=air;TrayJoules=tray;}
    public float TotalJoules=>AirJoules+TrayJoules;
}

// Egg mass and denaturation are deliberately separate from meat/starch
// chemistry. Times are compressed gameplay targets, not dietary safety advice.
[System.Serializable]
public sealed class EggCookingModel
{
    public EggForm Form { get; private set; }
    public float WhiteGrams { get; private set; }
    public float YolkGrams { get; private set; }
    public float ShellGrams { get; private set; }
    public float DiscardedShellGrams { get; private set; }
    public float EdibleGrams => WhiteGrams+YolkGrams;
    public float TotalGrams => EdibleGrams+ShellGrams;

    public float TopTemperature { get; private set; } = 20f;
    public float BottomTemperature { get; private set; } = 20f;
    public float YolkTemperature { get; private set; } = 20f;
    public float TopSet { get; private set; }
    public float BottomSet { get; private set; }
    public float YolkSet { get; private set; }
    public float WhiteSet => Mathf.Min(TopSet,BottomSet);
    public float MixedSet => .67f*WhiteSet+.33f*YolkSet;
    public float Temperature => .67f*(TopTemperature+BottomTemperature)*.5f+.33f*YolkTemperature;
    public float TopBrown { get; private set; }
    public float BottomBrown { get; private set; }
    public float BoilExposure { get; private set; }
    public float BakeExposure { get; private set; }
    public float BakeWhiteWaterLoss {get;private set;}
    public float BakeYolkWaterLoss {get;private set;}
    public float BakeEvaporatedWater=>BakeWhiteWaterLoss+BakeYolkWaterLoss;
    public float StirSeconds { get; private set; }
    public float Spread { get; private set; }
    public float ShellScorch { get; private set; }
    public bool Flipped { get; private set; }
    public bool Burnt => Mathf.Max(TopBrown,BottomBrown)>1.05f || ShellScorch>.7f;
    public bool HasShell => Form==EggForm.Shell && ShellGrams>.001f;
    public bool CanCrack => HasShell && WhiteSet<.25f && YolkSet<.20f && !Burnt;
    public bool CanPeel => HasShell && (BoilExposure>=8f||BakeExposure>=15f) && WhiteSet>=.91f && !Burnt;
    public bool CanPickup => Form==EggForm.Shell || Form==EggForm.Peeled || Form==EggForm.BoiledHalf ||
        (Form==EggForm.Beaten ? MixedSet>=.63f : WhiteSet>=.66f);

    public static EggCookingModel NewShell(float totalGrams=60f) => new EggCookingModel
    {
        Form=EggForm.Shell, WhiteGrams=totalGrams*.60f, YolkGrams=totalGrams*.30f,
        ShellGrams=totalGrams*.10f
    };

    public static EggCookingModel NewBeaten(float white,float yolk,float discardedShell,float temperature=20f) =>
        new EggCookingModel
        {
            Form=EggForm.Beaten, WhiteGrams=white, YolkGrams=yolk,
            DiscardedShellGrams=discardedShell,
            TopTemperature=temperature, BottomTemperature=temperature, YolkTemperature=temperature
        };

    void RemoveShell()
    {
        DiscardedShellGrams += ShellGrams;
        ShellGrams=0f;
    }

    public bool Crack(EggForm destination)
    {
        if (!CanCrack || (destination!=EggForm.Fried && destination!=EggForm.Poached &&
                          destination!=EggForm.Beaten)) return false;
        RemoveShell();
        Form=destination;
        Spread=0f;
        return true;
    }

    public bool Peel()
    {
        if (!CanPeel) return false;
        RemoveShell();
        Form=EggForm.Peeled;
        return true;
    }

    // Two actual edible portions, each retains the cooked state and half of
    // the attributed shell waste; no visible or scoring mass is duplicated.
    public EggCookingModel Half()
    {
        if (Form!=EggForm.Peeled) return null;
        return new EggCookingModel
        {
            Form=EggForm.BoiledHalf, WhiteGrams=WhiteGrams*.5f, YolkGrams=YolkGrams*.5f,
            DiscardedShellGrams=DiscardedShellGrams*.5f,
            TopTemperature=TopTemperature,BottomTemperature=BottomTemperature,
            YolkTemperature=YolkTemperature,TopSet=TopSet,BottomSet=BottomSet,YolkSet=YolkSet,
            BoilExposure=BoilExposure,BakeExposure=BakeExposure,BakeWhiteWaterLoss=BakeWhiteWaterLoss*.5f,
            BakeYolkWaterLoss=BakeYolkWaterLoss*.5f,Spread=1f,ShellScorch=ShellScorch
        };
    }

    static float Approach(float value,float target,float rate,float dt) =>
        target+(value-target)*Mathf.Exp(-rate*dt);
    static float Set(float value,float temperature,float start,float full,float rate,float dt) =>
        1f-(1f-value)*Mathf.Exp(-rate*Mathf.InverseLerp(start,full,temperature)*dt);

    public void Advance(EggHeatMode mode,float heat,float contact,bool topDown,bool stir,float dt)
    {
        if (dt<=0f) return;
        if(mode==EggHeatMode.Bake){AdvanceBake(heat,heat,contact>0,topDown,dt);return;}
        contact=Mathf.Clamp01(contact);
        bool heating=mode!=EggHeatMode.Rest && contact>0f;
        if (!heating)
        {
            // Carry-over: the hotter set white continues transferring heat to
            // the yolk as the whole egg cools. Doneness never reverses.
            float shellTemperature=(TopTemperature+BottomTemperature)*.5f;
            YolkTemperature=Approach(YolkTemperature,shellTemperature,.020f,dt);
            TopTemperature=Approach(TopTemperature,20f,.032f,dt);
            BottomTemperature=Approach(BottomTemperature,20f,.032f,dt);
            YolkTemperature=Approach(YolkTemperature,20f,.009f,dt);
        }
        else if (Form==EggForm.Shell)
        {
            if (mode==EggHeatMode.Boil)
            {
                float target=Mathf.Min(100f,heat);
                TopTemperature=Approach(TopTemperature,target,.095f*contact,dt);
                BottomTemperature=Approach(BottomTemperature,target,.095f*contact,dt);
                YolkTemperature=Approach(YolkTemperature,(TopTemperature+BottomTemperature)*.5f,.043f*contact,dt);
                if (heat>=65f) BoilExposure+=dt*contact;
            }
            else
            {
                // Intact egg in a dry/fat pan is not a boil method.
                ShellScorch=Mathf.Min(1f,ShellScorch+.035f*Mathf.InverseLerp(95f,180f,heat)*contact*dt);
                TopTemperature=Approach(TopTemperature,20f,.015f,dt);
                BottomTemperature=Approach(BottomTemperature,Mathf.Min(100f,heat),.027f*contact,dt);
                YolkTemperature=Approach(YolkTemperature,(TopTemperature+BottomTemperature)*.5f,.016f,dt);
            }
        }
        else if (mode==EggHeatMode.Poach || mode==EggHeatMode.Boil)
        {
            float target=Mathf.Min(100f,heat);
            TopTemperature=Approach(TopTemperature,target,.16f*contact,dt);
            BottomTemperature=Approach(BottomTemperature,target,.18f*contact,dt);
            YolkTemperature=Approach(YolkTemperature,(TopTemperature+BottomTemperature)*.5f,.043f*contact,dt);
        }
        else if (Form==EggForm.Fried || Form==EggForm.Poached || Form==EggForm.Beaten || Form==EggForm.Omelette || Form==EggForm.Scrambled ||
                 Form==EggForm.Peeled || Form==EggForm.BoiledHalf)
        {
            float target=Mathf.Min(105f,heat);
            if (Form==EggForm.Fried && topDown) Flipped=true;
            bool mixed=Form==EggForm.Beaten || Form==EggForm.Omelette || Form==EggForm.Scrambled;
            if (mixed && stir && MixedSet<.82f && heat>=70f)
            {
                StirSeconds+=dt*contact;
                if (StirSeconds>=2.0f && MixedSet<.82f) Form=EggForm.Scrambled;
            }

            float strong=mixed ? .21f : .25f, weak=mixed ? (stir?.22f:.11f) : .084f;
            if (topDown)
            {
                TopTemperature=Approach(TopTemperature,target,strong*contact,dt);
                BottomTemperature=Approach(BottomTemperature,TopTemperature,weak,dt);
            }
            else
            {
                BottomTemperature=Approach(BottomTemperature,target,strong*contact,dt);
                TopTemperature=Approach(TopTemperature,BottomTemperature,weak,dt);
            }
            float yolkTarget=(TopTemperature+BottomTemperature)*.5f,
                  yolkRate=mixed ? (stir?.19f:.12f) : topDown?.085f:.031f;
            YolkTemperature=Approach(YolkTemperature,yolkTarget,yolkRate,dt);
            float browned=.032f*Mathf.InverseLerp(135f,205f,heat)*contact*dt;
            // A stirred mixture exposes wet curds, delaying localized burn,
            // but an unattended hot pan can still brown and overcook it.
            if (mixed && stir) browned*=.30f;
            if (topDown && TopSet>.70f) TopBrown=Mathf.Min(1.6f,TopBrown+browned);
            if (!topDown && BottomSet>.70f) BottomBrown=Mathf.Min(1.6f,BottomBrown+browned);
        }

        TopSet=Set(TopSet,TopTemperature,56f,74f,.135f,dt);
        BottomSet=Set(BottomSet,BottomTemperature,56f,74f,.135f,dt);
        YolkSet=Set(YolkSet,YolkTemperature,61f,79f,.081f,dt);
        if (Form==EggForm.Fried || Form==EggForm.Beaten || Form==EggForm.Poached)
            Spread=Mathf.Min(1f,Spread+dt*(Form==EggForm.Poached?.7f:1.05f));
        if (Form==EggForm.Beaten && MixedSet>=.79f) Form=EggForm.Omelette;
    }

    public float BakeSensibleHeatJoules
    {
        get
        {
            float whiteCapacity=(WhiteGrams*3.65f+ShellGrams*.9f)*.5f;
            return whiteCapacity*(TopTemperature+BottomTemperature)+YolkGrams*3f*YolkTemperature;
        }
    }
    static void ExchangeBakeLayers(ref float outer,ref float inner,float outerCapacity,float innerCapacity,float conductance,float dt)
    {
        if(outerCapacity<=0||innerCapacity<=0)return;
        float equilibrium=outerCapacity*innerCapacity/(outerCapacity+innerCapacity);
        float q=(outer-inner)*equilibrium*(1f-Mathf.Exp(-conductance*dt/equilibrium));
        if(q>0)q=Mathf.Min(q,Mathf.Max(0,100f-inner)*innerCapacity);
        outer-=q/outerCapacity;inner+=q/innerCapacity;
    }
    public EggBakeHeatReceipt AdvanceBake(float air,float tray,bool trayContact,bool topDown,float dt)
    {
        if(dt<=0||float.IsNaN(air)||float.IsNaN(tray)||float.IsInfinity(air)||float.IsInfinity(tray))return default;
        dt=Mathf.Min(dt,.25f);
        float topTarget=Mathf.Min(HasShell?105f:190f,air);
        float bottomTarget=trayContact?Mathf.Min(HasShell?105f:200f,tray):topTarget;
        float airRate=HasShell?.052f:.085f,trayRate=trayContact?(HasShell?.074f:.15f):airRate;
        float cap=(WhiteGrams*3.65f+ShellGrams*.9f)*.5f,innerCap=YolkGrams*3f;
        float oldTop=TopTemperature,oldBottom=BottomTemperature;
        float top=Approach(oldTop,topDown?bottomTarget:topTarget,topDown?trayRate:airRate,dt);
        float bottom=Approach(oldBottom,topDown?topTarget:bottomTarget,topDown?airRate:trayRate,dt);
        float airHeat=trayContact?(topDown?(bottom-oldBottom):(top-oldTop))*cap:
            (top-oldTop+bottom-oldBottom)*cap;
        float trayHeat=trayContact?(topDown?(top-oldTop):(bottom-oldBottom))*cap:0f;
        float yolk=YolkTemperature;
        float conductance=innerCap*(HasShell?.033f:.058f)*.5f;
        ExchangeBakeLayers(ref top,ref yolk,cap,innerCap,conductance,dt);
        ExchangeBakeLayers(ref bottom,ref yolk,cap,innerCap,conductance,dt);
        TopTemperature=top;BottomTemperature=bottom;YolkTemperature=yolk;
        if(air>60||trayContact&&tray>60)BakeExposure+=dt;
        if(HasShell)
        {
            // An intact egg retains actual water. Dry prolonged overheating
            // can scorch it instead of pretending it was water-boiled.
            ShellScorch=Mathf.Min(1f,ShellScorch+.008f*Mathf.InverseLerp(155f,230f,Mathf.Max(air,trayContact?tray:air))*dt);
        }
        else
        {
            float hot=Mathf.InverseLerp(85f,145f,(TopTemperature+BottomTemperature)*.5f);
            float available=Mathf.Max(0,(WhiteGrams+BakeWhiteWaterLoss)*.87f*.40f-BakeWhiteWaterLoss);
            float heatCapacity=Mathf.Max(.001f,WhiteGrams*3.65f);
            float energyAvailable=(Mathf.Max(0,TopTemperature-75f)+Mathf.Max(0,BottomTemperature-75f))*heatCapacity*.5f;
            float requested=Mathf.Min(available,Mathf.Min(.12f*hot*dt,energyAvailable/850f));
            float before=WhiteGrams;WhiteGrams=Mathf.Max(0,before-requested);
            float loss=before-WhiteGrams;BakeWhiteWaterLoss+=loss;
            if(energyAvailable>.001f)
            {
                float paid=Mathf.Clamp01(loss*850f/energyAvailable);
                TopTemperature-=Mathf.Max(0,TopTemperature-75f)*paid;
                BottomTemperature-=Mathf.Max(0,BottomTemperature-75f)*paid;
            }
            if(TopSet>.70f)TopBrown=Mathf.Min(1.6f,TopBrown+.034f*Mathf.InverseLerp(130f,195f,TopTemperature)*dt);
            if(BottomSet>.70f)BottomBrown=Mathf.Min(1.6f,BottomBrown+.034f*Mathf.InverseLerp(130f,195f,BottomTemperature)*dt);
        }
        TopSet=Set(TopSet,TopTemperature,56f,74f,.135f,dt);
        BottomSet=Set(BottomSet,BottomTemperature,56f,74f,.135f,dt);
        YolkSet=Set(YolkSet,YolkTemperature,61f,79f,.081f,dt);
        if(Form==EggForm.Beaten&&MixedSet>=.79f)Form=EggForm.Omelette;
        if(Form==EggForm.Fried||Form==EggForm.Beaten||Form==EggForm.Poached)Spread=Mathf.Min(1f,Spread+dt*.7f);
        return new EggBakeHeatReceipt(airHeat,trayHeat);
    }

    public string Stage
    {
        get
        {
            if (Burnt) return HasShell ? "Scorched shell" : "Over-browned";
            if (Form==EggForm.Shell || Form==EggForm.Peeled || Form==EggForm.BoiledHalf)
            {
                if(BakeExposure>0&&BoilExposure<=0)
                    return WhiteSet<.91f?"Baking shell egg":YolkSet<.4f?"Soft baked egg":YolkSet<.86f?"Medium baked egg":"Firm baked egg";
                if (WhiteSet<.91f) return "Raw / under-set white";
                if (YolkSet<.40f) return "Soft-boiled";
                if (YolkSet<.86f) return "Medium-boiled";
                return "Hard-boiled";
            }
            if(BakeExposure>0&&Form!=EggForm.Shell)return WhiteSet<.80f?"Setting baked egg":"Baked egg";
            if (Form==EggForm.Fried)
            {
                if (WhiteSet<.88f) return "Setting white";
                if (!Flipped) return YolkSet<.43f?"Sunny-side up":"Firm sunny-side";
                return YolkSet<.43f?"Over-easy":YolkSet<.86f?"Over-medium":"Over-hard";
            }
            if (Form==EggForm.Poached)
                return WhiteSet<.88f?"Poaching":YolkSet<.43f?"Runny poached":YolkSet<.86f?"Medium poached":"Firm poached";
            if (Form==EggForm.Beaten) return "Liquid beaten egg";
            if (Form==EggForm.Scrambled) return MixedSet<.78f?"Scrambling":"Scrambled";
            return MixedSet<.91f?"Setting omelette":"Omelette";
        }
    }
}
