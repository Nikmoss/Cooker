using System;

// Three lumped heat reservoirs, in grams, J/(g*C), and degrees C. The native
// depth fields remain the authority for spatial coverage, not temperature.
// Exchange is bounded by the two-body equilibrium and conserves sensible heat.
// Burner power and evaporation are intentionally game-compressed.
public sealed class NativeLiquidThermalState
{
    const float WaterHeat=4.18f, LatentWater=2256f;
    public const float Ambient=20f;
    public float Water { get; private set; }=Ambient;
    public float Fat { get; private set; }=Ambient;
    public static float Mix(float current,float capacity,float incoming,float incomingCapacity)
    {
        float total=capacity+incomingCapacity;
        return total>0?(current*capacity+incoming*incomingCapacity)/total:Ambient;
    }
    public void Initialize(float temperature,float waterMass,float fatMass,float waterMaximum,float fatMaximum)
    {
        Water=waterMass>0?Math.Min(temperature,waterMaximum):Ambient;
        Fat=fatMass>0?Math.Min(temperature,fatMaximum):Ambient;
    }
    public void AddWater(float previousGrams,float accepted,float source)
    {
        if(accepted>0)Water=Mix(Water,Math.Max(0,previousGrams)*WaterHeat,source,accepted*WaterHeat);
    }
    public void AddFat(float previousCapacity,float acceptedCapacity,float source)
    {
        if(acceptedCapacity>0)Fat=Mix(Fat,Math.Max(0,previousCapacity),source,acceptedCapacity);
    }
    public void ClearEmpty(float waterMass,float fatCapacity)
    {
        if(waterMass<=.000001f)Water=Ambient;
        if(fatCapacity<=.000001f)Fat=Ambient;
    }
    static float MoveTowards(float current,float target,float amount)
        =>current<target?Math.Min(current+amount,target):Math.Max(current-amount,target);
    // Exact exponential two-body equilibration for a constant conductance.
    // Upper bounds are enforced by transferring only heat the receiver can
    // actually hold, not by silently discarding heat after the exchange.
    public static void Exchange(ref float a,ref float b,float ca,float cb,float g,float dt,float maxA,float maxB)
    {
        if(ca<=0||cb<=0||g<=0||dt<=0)return;
        float equilibriumCapacity=ca*cb/(ca+cb);
        float q=(a-b)*equilibriumCapacity*(1f-(float)Math.Exp(-g*dt/equilibriumCapacity));
        if(q>0)q=Math.Min(q,Math.Max(0,maxB-b)*cb);
        else q=-Math.Min(-q,Math.Max(0,maxA-a)*ca);
        a-=q/ca;b+=q/cb;
    }
    public void Advance(ref float pan,float panCapacity,float waterMass,float fatCapacity,
                        float waterMax,float fatMax,float target,float speed,bool on,float dt,float mixtureCapacity=0)
    {
        if(dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
        float wc=Math.Max(0,waterMass)*WaterHeat,fc=Math.Max(0,fatCapacity);
        ClearEmpty(waterMass,fc);
        panCapacity=Math.Max(1f,panCapacity);
        // Keep the familiar dry burner rate. A filled vessel has a stronger
        // regulated heater (game time compression), but the fluid must still
        // wait on finite conductive exchange with the pan.
        float powerRate=on?speed*(1f+.68f*(wc+fc+Math.Max(0,mixtureCapacity))/panCapacity):speed;
        float w=Water,f=Fat;
        int n=Math.Max(1,(int)Math.Ceiling(Math.Min(dt,2f)/.016667f));
        float step=Math.Min(dt,2f)/n;
        for(int i=0;i<n;i++)
        {
            pan=MoveTowards(pan,target,(on&&pan>target?12f:powerRate)*step);
            if(wc>0)
                Exchange(ref pan,ref w,panCapacity,wc,wc/(1.45f+.0013f*waterMass),step,240f,waterMax);
            if(fc>0)
                Exchange(ref pan,ref f,panCapacity,fc,fc/(1.15f+.0008f*fc),step,240f,fatMax);
            if(wc>0&&fc>0)
                Exchange(ref f,ref w,fc,wc,.22f*Math.Min(wc,fc),step,fatMax,waterMax);
        }
        Water=w;Fat=f;
    }

    // Latent heat is paid by hot water and, for water/fat interaction, the
    // actual hotter fat. Evaporated grams carry their sensible heat out.
    // Only the remaining liquid loses latent energy from its temperature.
    public float Evaporate(float waterMass,float fatCapacity,float requested,bool steam)
    {
        if(waterMass<=0||requested<=0)return 0;
        float waterDelta=Math.Max(0,Water-74f);
        float energyPerRemainingGram=WaterHeat*waterDelta;
        float fatEnergy=steam?Math.Max(0,Fat-100f)*Math.Max(0,fatCapacity):0;
        float maxEvap=(waterMass*energyPerRemainingGram+fatEnergy)/(LatentWater+energyPerRemainingGram);
        float mass=Math.Min(waterMass,Math.Min(requested,maxEvap));
        if(mass<=0)return 0;
        float energy=mass*LatentWater;
        float fromFat=Math.Min(energy,fatEnergy);
        if(fatCapacity>0)Fat-=fromFat/fatCapacity;
        float remainingCapacity=(waterMass-mass)*WaterHeat;
        if(remainingCapacity>0)Water-=Math.Max(0,energy-fromFat)/remainingCapacity;
        else Water=Ambient;
        return mass;
    }

    // Generic mixtures exchange with the actual contacting phase rather
    // than silently cooling the pan at the moment they enter.
    public float TakeHeat(bool water,float capacity,float joules,float maximum)
    {
        if(capacity<=0)return 0;
        float t=water?Water:Fat;
        float actual=joules>=0?Math.Min(joules,Math.Max(0,t+5f)*capacity):
            -Math.Min(-joules,Math.Max(0,maximum-t)*capacity);
        if(water)Water-=actual/capacity;else Fat-=actual/capacity;
        return actual;
    }
}
