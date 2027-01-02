using System;
using UnityEngine;

// Positive receipts are energy delivered by actual hot air / tray; negative
// receipts are cooling into a colder reservoir. Latent evaporation comes
// out of the actual heated shell, never a free target-temperature shortcut.
public readonly struct OvenHeatReceipt
{
    public readonly float AirJoules,TrayJoules;
    public OvenHeatReceipt(float air,float tray){AirJoules=air;TrayJoules=tray;}
    public float TotalJoules=>AirJoules+TrayJoules;
}

// Dry-air and conductive tray cooking. The oven owns geometry, actual air
// and tray temperatures, presence/door state, and finite drip receiver.
// The same FoodState, MixBatch, water, taste and six-face history own food.
public static class OvenFoodRules
{
    const float LatentHeat=850f; // game-compressed sensible-equivalent J/g
    const float MinSurfaceForEvaporation=70f;
    static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    public static bool IsEligible(FoodState food)=>food&&food.data&&!food.customCooking&&food.amount>.001f;
    public static bool CanLiftBakedBatch(MixBatch batch)=>batch!=null&&batch.Mass>.001f&&batch.BakedEdible;
    public static float SpecificHeat(IngredientData d)
    {
        if(!d)return 3.6f;if(d.PhysicalProfile!=null)return d.PhysicalProfile.specificHeat;
        float sum=Mathf.Max(0,d.water)+Mathf.Max(0,d.fat)+Mathf.Max(0,d.protein)+Mathf.Max(0,d.starch)+Mathf.Max(0,d.sugar);
        float heat=d.water*4.18f+d.fat*2f+d.protein*1.7f+d.starch*1.55f+d.sugar*1.25f+
            Mathf.Max(0,1-sum)*1.8f;
        return Mathf.Clamp(heat/Mathf.Max(1f,sum),1f,4.2f);
    }
    static float ExchangeWithSource(ref float value,float target,float capacity,float conductance,float dt)
    {
        if(capacity<=.000001f||conductance<=0)return 0;
        float old=value;value=IngredientPhysicalPolicy.Approach(value,target,conductance/capacity,dt);
        return (value-old)*capacity;
    }

    // One authorized stationary supported food step. No menu/recipe ID is
    // consulted. Never double-step an item already owned by a pan this frame.
    public static OvenHeatReceipt Advance(FoodState food,float dt,float airTemperature,float trayTemperature,
        bool trayContact,Func<MixBatch,float,float> acceptDrip=null)
    {
        if(!IsEligible(food)||!Finite(dt)||!Finite(airTemperature)||!Finite(trayTemperature)||dt<=0||!food.TryBeginCooking())return default;
        dt=Mathf.Min(dt,.25f);
        airTemperature=Mathf.Clamp(airTemperature,-5f,260f);trayTemperature=Mathf.Clamp(trayTemperature,-5f,260f);
        var appearance=food.GetComponent<MixPortionAppearance>();
        MixBatch batch=appearance?appearance.Batch:null;
        bool composite=batch!=null&&batch.Mass>.001f;
        var profile=food.PhysicalProfile;
        if(composite)batch.BeginBaking();
        float capacity=composite?batch.HeatCapacity:food.amount*SpecificHeat(food.data);
        food.InitializeOvenThermal(capacity/Mathf.Max(.001f,food.amount),composite);
        Vector3 size=food.transform.lossyScale;
        float area=IngredientPhysicalPolicy.TotalArea(size),thick=IngredientPhysicalPolicy.Thickness(size);
        float profileDiff=profile!=null?Mathf.Clamp(IngredientPhysicalPolicy.Diffusion(profile),.35f,2.5f):1f;
        float airFactor=profile!=null?profile.OvenAirFactor:1f,trayFactor=profile!=null?profile.OvenTrayFactor:1f;
        int down=food.DownSide();
        float airHeat=0,trayHeat=0;
        for(int i=0;i<6;i++)
        {
            float face=IngredientPhysicalPolicy.Area(size,i);
            float faceCapacity=capacity*food.ProfileFaceHeatFraction(i);
            airHeat+=ExchangeWithSource(ref food.surfaceTemp[i],airTemperature,faceCapacity,
                220f*face*profileDiff*airFactor*(trayContact&&i==down?.35f:1f),dt);
            if(trayContact&&i==down)
                trayHeat+=ExchangeWithSource(ref food.surfaceTemp[i],trayTemperature,faceCapacity,
                    480f*face*profileDiff*trayFactor,dt);
        }
        // Finite simultaneous interior exchange. Positive flux reaching a
        // moist core is capped by its actual remaining heat capacity; heat
        // above that bound remains at the surface for real evaporation.
        float coreCapacity=capacity*food.ProfileCoreHeatFraction;
        float shellCapacity=Mathf.Max(.001f,capacity-coreCapacity);
        float coreRate=.011f*Mathf.Clamp(.08f/thick,.4f,5f)*(profile!=null?IngredientPhysicalPolicy.CoreFactor(profile):1f);
        float oldCore=food.core,positive=0,negative=0;
        Span<float> flux=stackalloc float[6];flux.Clear();
        for(int i=0;i<6;i++)
        {
            float c=capacity*food.ProfileFaceHeatFraction(i);
            if(c<=.000001f)continue;
            float equilibrium=c*coreCapacity/Mathf.Max(.001f,c+coreCapacity);
            float g=coreCapacity*coreRate*c/shellCapacity;
            float q=(food.surfaceTemp[i]-oldCore)*equilibrium*(1f-Mathf.Exp(-g*dt/Mathf.Max(.001f,equilibrium)));
            flux[i]=q;if(q>0)positive+=q;else negative+=q;
        }
        bool moist=composite?batch.BakeRemainingWater>batch.Mass*.05f:
            (profile==null||profile.moistCoreLimit)&&food.RemainingWaterGrams>food.amount*.05f;
        float allowedPositive=moist&&oldCore<=100?
            Mathf.Max(0,Mathf.Min(positive,(100-oldCore)*coreCapacity-negative)):positive;
        float gain=0;
        for(int i=0;i<6;i++)
        {
            float q=flux[i];
            if(q>0&&positive>0)q*=allowedPositive/positive;
            float c=capacity*food.ProfileFaceHeatFraction(i);
            if(c>.000001f)food.surfaceTemp[i]-=q/c;
            gain+=q;
        }
        if(coreCapacity>.000001f)food.core+=gain/coreCapacity;

        float maximumSurface=0,avgSurface=0,evapRequest=0,heatAvailable=0;
        float referenceArea=profile!=null?Mathf.Max(.000001f,IngredientPhysicalPolicy.TotalArea(profile.referenceDimensions)):.035f;
        for(int i=0;i<6;i++)
        {
            float temp=food.surfaceTemp[i],face=IngredientPhysicalPolicy.Area(size,i);
            maximumSurface=Mathf.Max(maximumSurface,temp);avgSurface+=temp/6f;
            float exposure=IngredientPhysicalPolicy.Exposure(temp,75f,145f);
            float drying=profile!=null?profile.surfaceDryingRate*1.5f:.18f;
            food.moisture[i]=Mathf.Max(0,food.moisture[i]-drying*exposure*dt);
            if(!composite)
            {
                float rate=profile!=null?profile.evaporationGramsPerSecond:.55f;
                float diffusion=profile!=null?Mathf.Max(.12f,IngredientPhysicalPolicy.EvaporationSurfaceFactor(profile,food.moisture[i])):.12f+.88f*Mathf.Clamp01(food.moisture[i]/.3f);
                evapRequest+=rate*(face/referenceArea)*exposure*diffusion*dt*(profile!=null?profile.OvenEvaporationFactor:1f);
            }
            heatAvailable+=Mathf.Max(0,temp-MinSurfaceForEvaporation)*capacity*food.ProfileFaceHeatFraction(i);
        }
        if(composite)evapRequest=batch.BakingWaterRequest(dt,avgSurface,area/.035f);
        float payable=Mathf.Min(evapRequest,heatAvailable/LatentHeat);
        float evaporated=composite?batch.EvaporateBakingWater(payable):food.RemoveProfileWater(payable,false);
        if(evaporated>0&&heatAvailable>.0001f)
        {
            float ratio=Mathf.Clamp01(evaporated*LatentHeat/heatAvailable);
            for(int i=0;i<6;i++)food.surfaceTemp[i]-=Mathf.Max(0,food.surfaceTemp[i]-MinSurfaceForEvaporation)*ratio;
        }
        if(composite)food.AdjustOvenPortionMass(batch.Mass);

        maximumSurface=0;avgSurface=0;
        for(int i=0;i<6;i++){maximumSurface=Mathf.Max(maximumSurface,food.surfaceTemp[i]);avgSurface+=food.surfaceTemp[i]/6f;}
        food.temperature=avgSurface;
        if(composite)
        {
            batch.AdvanceBakingState(dt,food.core,maximumSurface);
            food.SetOvenProgress(batch.BakeProgress);food.ApplyOvenExpansion(batch.BakedExpansion);
            if(batch.BakedEdible)food.edible=true;
            for(int i=0;i<6;i++)
            {
                float expose=Mathf.InverseLerp(95f,Mathf.Max(96f,maximumSurface),food.surfaceTemp[i]);
                food.surface[i]=Mathf.Max(food.surface[i],batch.BakeProgress);
                food.browning[i]=Mathf.Max(food.browning[i],Mathf.Max(batch.BakeBrown*expose,batch.BakeBurn>0?(1f+.6f*batch.BakeBurn)*expose:0));
                if(batch.BakeBurn>food.Burn(i)&&expose>.5f)food.AddOvenBurn(i,batch.BakeBurn-food.Burn(i));
            }
        }
        else
        {
            AdvanceSolidSurface(food,profile,dt);
            float set=IngredientPhysicalPolicy.Exposure(food.core,profile!=null?profile.softeningStartTemperature:55f,
                profile!=null?profile.softeningFullTemperature:Mathf.Max(75f,food.data.doneTemp));
            food.SetOvenProgress(set);
            if(trayContact&&acceptDrip!=null)ReleaseRealDrips(food,profile,dt,acceptDrip);
        }
        return new OvenHeatReceipt(airHeat,trayHeat);
    }

    static void AdvanceSolidSurface(FoodState food,IngredientPhysicalProfile profile,float dt)
    {
        float speed=.7f+1.5f*food.data.protein+10f*food.data.sugar;
        for(int i=0;i<6;i++)
        {
            float temp=food.surfaceTemp[i];
            float setStart=profile!=null?profile.surfaceSetStartTemperature:65f;
            float setFull=profile!=null?profile.surfaceSetFullTemperature:100f;
            food.surface[i]=IngredientPhysicalPolicy.Progress(food.surface[i],profile!=null?profile.surfaceSetRate:.045f,
                IngredientPhysicalPolicy.Exposure(temp,setStart,setFull),dt);
            if(food.moisture[i]>.02f)continue;
            float brown=profile!=null?IngredientPhysicalPolicy.BrowningIncrement(profile,temp,food.moisture[i],speed,dt)*profile.OvenBrowningFactor:
                .06f*IngredientPhysicalPolicy.Exposure(temp,125f,190f)*speed*dt;
            food.browning[i]=Mathf.Max(food.browning[i],Mathf.Min(1.15f,food.browning[i]+brown));
            float burn=profile!=null?IngredientPhysicalPolicy.BurnIncrement(profile,temp,food.moisture[i],food.browning[i],dt):
                food.browning[i]>.8f?.055f*IngredientPhysicalPolicy.Exposure(temp,180f,225f)*dt:0f;
            food.AddOvenBurn(i,burn);
            if(food.Burn(i)>0)food.browning[i]=Mathf.Max(food.browning[i],1f+food.Burn(i));
        }
    }

    static float Accept(Func<MixBatch,float,float> receiver,MixIngredient ingredient,float grams,float temperature)
    {
        if(receiver==null||grams<=.000001f)return 0;
        var offered=new MixBatch(grams+.01f);offered.Add(ingredient,grams,temperature);
        float accepted=receiver(offered,grams);
        return Finite(accepted)?Mathf.Clamp(accepted,0f,grams):0f;
    }
    static void ReleaseRealDrips(FoodState food,IngredientPhysicalProfile profile,float dt,Func<MixBatch,float,float> receiver)
    {
        if(food.data.canMelt&&food.data.meltedLiquid)
        {
            // Generic reusable liquid role derived from authored composition,
            // not a named food. Unknown solid melts stay in the source.
            MixIngredient role;
            if(food.data.fat>.5f)role=food.data.water>.05f?MixIngredient.Butter:MixIngredient.Oil;
            else if(food.data.water>.5f)role=MixIngredient.Water;else return;
            float rate=food.data.meltingRate*IngredientPhysicalPolicy.Exposure(food.temperature,
                food.data.meltingTemperature,food.data.meltingTemperature+25f);
            float meltRequested=food.QueueOvenDrip(2,rate*dt,food.amount);
            if(meltRequested<=.000001f)return;
            // Do not destroy a measurable spice dose on the final melted
            // solid. Tray receives actual seasoning mass before melting,
            // just as ordinary pan melting does.
            float seasoning=food.TasteSeasoning.TotalMass;
            if(seasoning>.001f)
            {
                var spice=food.TasteSeasoning.AsBatch(food.temperature);
                float received=receiver(spice,spice.Mass);
                if(Finite(received)&&received>0)food.TasteSeasoning=food.TasteSeasoning.Fraction(1f-Mathf.Clamp01(received/seasoning));
                if(food.TasteSeasoning.TotalMass>.001f)return;
            }
            var offered=new MixBatch(meltRequested+.01f);offered.Add(role,meltRequested,food.temperature);
            var infusion=food.GetComponent<FoodInfusion>();
            if(infusion)
            {
                var flavor=new FlavorLedger();infusion.AppendTo(flavor);
                offered.ExtraFlavor.Receive(flavor.Preview(meltRequested/food.amount));
            }
            float accepted=receiver(offered,meltRequested);
            float melted=Finite(accepted)?Mathf.Clamp(accepted,0f,meltRequested):0;
            if(melted>0)
            {
                if(infusion)infusion.TakeFractionTo(new FlavorLedger(),melted/food.amount);
                food.DebitOvenDrip(2,melted);food.RemoveOvenMelted(melted);
            }
            if(food.amount<=.000001f)UnityEngine.Object.Destroy(food.gameObject);
            return;
        }
        float releaseRate=profile!=null?profile.waterReleaseGramsPerSecond:.12f*food.data.water;
        float releaseStart=profile!=null?profile.waterReleaseStartTemperature:58f;
        float release=releaseRate*IngredientPhysicalPolicy.Exposure(food.temperature,releaseStart,releaseStart+35f)*dt;
        float water=Accept(receiver,MixIngredient.Water,food.QueueOvenDrip(0,release,food.AvailableWaterGrams),food.temperature);
        if(water>0){food.DebitOvenDrip(0,water);food.RemoveProfileWater(water,true);}
        if(!food.HasRenderableFat)return;
        float available=food.RemainingFatGrams-food.InitialFatGrams*Mathf.Clamp01(food.data.retainedFatFraction);
        if(available<=0)return;
        float exposure=0,tempWeighted=0;
        Vector3 size=food.transform.lossyScale;
        for(int i=0;i<6;i++)
        {
            float temp=food.surfaceTemp[i];
            float heat=IngredientPhysicalPolicy.Exposure(temp,food.data.fatRenderStartTemperature,food.data.fatRenderFullTemperature);
            float mask=profile!=null&&profile.uniformRenderFat?1f:FatMaskGeometry.FaceCoverage(food.FatMaskMin,food.FatMaskSize,i);
            float w=heat*IngredientPhysicalPolicy.Area(size,i)/.0375f*mask;
            exposure+=w;tempWeighted+=w*temp;
        }
        if(exposure<=0)return;
        float requested=food.QueueOvenDrip(1,food.data.fatRenderGramsPerSecond*.45f*exposure*food.RemainingFatFraction*dt,available);
        float fat=Accept(receiver,MixIngredient.RenderedFat,requested,tempWeighted/exposure);
        if(fat>0){food.DebitOvenDrip(1,fat);food.RemoveRenderedFat(fat);}
    }

    // Direct real tray contents: one owned MixBatch, never a simultaneous
    // proxy FoodState. A structural mixture can set; fluid soluble sauces
    // stay actual scoopable mass. Externally delivered heat is receipted.
    public static OvenHeatReceipt AdvanceBatch(MixBatch batch,float dt,float airTemp,float trayTemp)
    {
        if(batch==null||batch.Mass<=.001f||dt<=0||!Finite(dt)||!Finite(airTemp)||!Finite(trayTemp))return default;
        dt=Mathf.Min(dt,.25f);batch.BeginBaking();
        float capacity=batch.HeatCapacity,shell=capacity*.24f,coreCap=capacity-shell;
        float area=Mathf.Clamp(.025f*Mathf.Pow(batch.Mass/100f,.666667f),.004f,.09f);
        float surface=batch.BakeSurfaceTemperature,core=batch.Temperature;
        float airHeat=ExchangeWithSource(ref surface,Mathf.Clamp(airTemp,-5,260),shell,220f*area,dt);
        float trayHeat=ExchangeWithSource(ref surface,Mathf.Clamp(trayTemp,-5,260),shell,340f*area,dt);
        NativeLiquidThermalState.Exchange(ref surface,ref core,shell,coreCap,coreCap*.08f,dt,260f,
            batch.BakeRemainingWater>batch.Mass*.05f&&core<=100f?100f:220f);
        float available=Mathf.Max(0,surface-MinSurfaceForEvaporation)*shell;
        float requested=batch.BakingWaterRequest(dt,surface,area/.025f);
        float removed=batch.EvaporateBakingWater(Mathf.Min(requested,available/LatentHeat));
        if(shell>.001f)surface-=removed*LatentHeat/shell;
        batch.AdvanceBakingState(dt,core,surface);
        return new OvenHeatReceipt(airHeat,trayHeat);
    }
}
