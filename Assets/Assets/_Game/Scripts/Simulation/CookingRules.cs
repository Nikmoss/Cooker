
using UnityEngine;

public interface ICookingRule
{
    void Apply(FoodState food, Pan pan, float dt);
}

public class HeatRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        Vector3 s = f.transform.lossyScale;
        var profile=f.PhysicalProfile;
        if(profile!=null)f.InitializePhysical();
        float thick=profile!=null?IngredientPhysicalPolicy.Thickness(s):Mathf.Max(0.02f,Mathf.Min(s.x,s.y,s.z));

        float totalTemp = 0f,weightedTemp=0f,totalArea=profile!=null?1f-f.ProfileCoreHeatFraction:0f;
        float coreLimit = float.PositiveInfinity;
        int submergedFaces = 0;

        for (int i = 0; i < 6; i++)
        {
            LiquidData contact = p.LiquidAtSide(f, i);
            if (contact != null)
            {
                submergedFaces++;
                coreLimit = Mathf.Min(coreLimit, p.ContactCoreTemperatureLimit(contact));
            }

            bool touching = contact != null || p.Touches(f, i);
            bool basted = !touching && p.BastesSide(f, i);
            f.UpdateVisualOilFilm(i,basted || (contact != null && !contact.keepsWet),
                contact != null && contact.keepsWet,dt);
            if (touching || basted)
            {
                float transfer = basted ? 0.65f * p.FatHeatTransfer : p.LiquidHeatTransfer(contact);

                float k = 0.08f / thick * transfer;
                float target = basted ? Mathf.Min(p.FatTemperature, 160f) : p.LiquidTemperature(contact);

                if(profile!=null)
                {
                    bool wet=contact!=null||basted;
                    float rate=.03f*k*IngredientPhysicalPolicy.SurfaceFactor(profile,wet);
                    f.surfaceTemp[i]=IngredientPhysicalPolicy.Approach(f.surfaceTemp[i],target,rate,dt);
                }
                else f.surfaceTemp[i]+=(target-f.surfaceTemp[i])*Mathf.Min(1f,.03f*k*dt);
            }
            else
            {
                if(profile!=null)f.surfaceTemp[i]=IngredientPhysicalPolicy.Approach(f.surfaceTemp[i],f.core,.005f/thick*IngredientPhysicalPolicy.CoreFactor(profile),dt);
                else f.surfaceTemp[i]+=(f.core-f.surfaceTemp[i])*Mathf.Min(1f,.005f/thick*dt);
            }

            totalTemp += f.surfaceTemp[i];
            if(profile!=null)weightedTemp+=f.surfaceTemp[i]*f.ProfileFaceHeatFraction(i);
        }

        f.temperature = totalTemp / 6f;

        float coreRate;

        if (p.IsBastingFood(f))
            coreRate = p.bastingCoreRate;
        else if (submergedFaces > 0)
        {
            // A shallow oil film should not transfer heat to the core like a
            // fully submerged fry. Complete immersion retains the fryer rate.
            if (p.oilAmount > .001f && !p.HasWater)
                coreRate = Mathf.Lerp(p.dryCoreRate, p.liquidCoreRate, submergedFaces / 6f);
            else if (p.renderedFatAmount > .001f && p.butterAmount <= .001f && !p.HasWater)
            {
                // A few grams of rendered fat are a thin cooking film, not
                // the same as immersing food in a full fryer.
                float film = Mathf.Clamp01(p.renderedFatAmount / 35f);
                coreRate = Mathf.Lerp(p.dryCoreRate, p.liquidCoreRate, film * submergedFaces / 6f);
            }
            else coreRate = p.liquidCoreRate;
        }
        else
            coreRate = p.dryCoreRate;

        float coreTransfer = coreRate / thick;

        // A wet core approaches its liquid's limit, instead of heating toward
        // hot oil and then being abruptly clamped to 100°C.
        float coreTarget = Mathf.Min(profile!=null&&totalArea>.000001f?weightedTemp/totalArea:f.temperature,coreLimit);
        if(profile!=null)
        {
            if(profile.moistCoreLimit&&f.RemainingWaterGrams>f.amount*.05f)coreTarget=Mathf.Min(coreTarget,100f);
            f.core=IngredientPhysicalPolicy.Approach(f.core,coreTarget,coreTransfer*IngredientPhysicalPolicy.CoreFactor(profile),dt);
        }
        else f.core+=(coreTarget-f.core)*Mathf.Min(1f,coreTransfer*dt);
    }
}

public class EvaporationRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        var profile=f.PhysicalProfile;
        if(profile!=null){ApplyProfile(f,p,dt,profile);return;}
        for (int i = 0; i < 6; i++)
        {
            LiquidData contact = p.LiquidAtSide(f, i);
            if (contact != null && contact.keepsWet)
            {
                f.moisture[i] = 1f;
            }
            else if (p.Touches(f, i) && f.surfaceTemp[i] > 100f)
            {
                float evaporation =
                    (f.surfaceTemp[i] - 100f) / 900f;

                f.moisture[i] = Mathf.Max(
                    0f,
                    f.moisture[i] - evaporation * dt
                );
            }
        }
    }
    static void ApplyProfile(FoodState f,Pan p,float dt,IngredientPhysicalProfile profile)
    {
        if(dt<=0)return;
        Vector3 size=f.transform.lossyScale;
        float referenceArea=Mathf.Max(.000001f,IngredientPhysicalPolicy.TotalArea(profile.referenceDimensions));
        float evaporate=0f,release=0f,releaseTemp=0f;int evaporatingFaces=0;
        const float latent=600f; // game-compressed sensible-equivalent heat cost
        float totalCapacity=f.amount*profile.specificHeat;
        Vector3 point=Vector3.zero;
        for(int i=0;i<6;i++)
        {
            var contact=p.LiquidAtSide(f,i);
            bool wet=contact!=null&&contact.keepsWet;
            bool touching=contact!=null||p.Touches(f,i);
            float area=IngredientPhysicalPolicy.Area(size,i)/referenceArea;
            float temp=f.surfaceTemp[i];
            if(wet){if(profile.retainSurfaceWater)f.moisture[i]=1f;}
            else if(touching||temp>profile.evaporationStartTemperature)
            {
                float exposure=IngredientPhysicalPolicy.Exposure(temp,profile.evaporationStartTemperature,profile.evaporationFullTemperature);
                f.moisture[i]=Mathf.Max(0,f.moisture[i]-profile.surfaceDryingRate*exposure*dt);
                evaporatingFaces|=1<<i;
                float faceCapacity=totalCapacity*f.ProfileFaceHeatFraction(i);
                evaporate+=Mathf.Min(IngredientPhysicalPolicy.WaterEvaporation(profile,temp,area,dt)*IngredientPhysicalPolicy.EvaporationSurfaceFactor(profile,f.moisture[i]),
                    Mathf.Max(0,temp-profile.evaporationStartTemperature)*faceCapacity/latent);
            }
            // Bulk water release models sauté exudate, not boiling-away
            // submerged tissue into its surrounding water bath. Phase 2
            // may separately transfer real soluble flavor into wet carrier.
            if(touching&&!wet&&profile.waterReleaseGramsPerSecond>0)
            {
                float grams=IngredientPhysicalPolicy.WaterRelease(profile,temp,area,dt);
                release+=grams;releaseTemp+=temp*grams;
                point+=f.transform.TransformPoint(FoodState.Sides[i]*.5f)*grams;
            }
        }
        // Real exudate enters the native water phase only when that vessel
        // has capacity. Rejected grams stay in the solid, not phantom steam.
        float offered=release;release=Mathf.Min(release,f.AvailableWaterGrams);
        if(release>0&&p.waterLiquid)
        {
            // Contact average is weighted by the original offer.
            if(offered>.000001f)
            {
                float accepted=p.AddProfileReleasedWater(release,releaseTemp/offered,point*(1f/offered));
                f.RemoveProfileWater(accepted,true);
            }
        }
        float evaporated=f.RemoveProfileWater(evaporate,false);
        // Debited latent cost is apportioned only among the surfaces that
        // offered evaporation. The available shell heat already bounded it.
        if(evaporated>0&&evaporate>.000001f)
        {
            float fraction=evaporated/evaporate,total=0;
            for(int i=0;i<6;i++)
            {
                // Use pre-loss geometry and the same exact pre-loss exposure.
                float faceCapacity=totalCapacity*f.ProfileFaceHeatFraction(i);
                if((evaporatingFaces&(1<<i))!=0&&f.surfaceTemp[i]>profile.evaporationStartTemperature&&faceCapacity>.000001f)
                {
                    float offer=Mathf.Min(IngredientPhysicalPolicy.WaterEvaporation(profile,f.surfaceTemp[i],
                        IngredientPhysicalPolicy.Area(size,i)/referenceArea,dt)*IngredientPhysicalPolicy.EvaporationSurfaceFactor(profile,f.moisture[i]),
                        Mathf.Max(0,f.surfaceTemp[i]-profile.evaporationStartTemperature)*faceCapacity/latent);
                    f.surfaceTemp[i]=Mathf.Max(profile.evaporationStartTemperature,
                        f.surfaceTemp[i]-offer*fraction*latent/faceCapacity);
                }
                total+=f.surfaceTemp[i];
            }
            f.temperature=total/6f;
        }
    }

}

public class SurfaceRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        var profile=f.PhysicalProfile;
        if(profile!=null)
        {
            for(int i=0;i<6;i++)if(p.Touches(f,i))
                f.surface[i]=IngredientPhysicalPolicy.Progress(f.surface[i],profile.surfaceSetRate,
                    IngredientPhysicalPolicy.Exposure(f.surfaceTemp[i],profile.surfaceSetStartTemperature,profile.surfaceSetFullTemperature),dt);
            return;
        }
        for (int i = 0; i < 6; i++)
        {
            if (!p.Touches(f, i)) continue;

            float temp = f.surfaceTemp[i];

            if (temp <= 70f) continue;

            float multiplier = p.IsBastingFood(f)
                ? p.bastingSurfaceMultiplier
                : 1f;

            float speed = (temp - 70f) / 1200f;

            f.surface[i] = Mathf.Min(
                1f,
                f.surface[i] + speed * multiplier * dt
            );
        }
    }
}

public class BrowningRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        float speed = 0.7f +
                      1.5f * f.data.protein +
                      10f * f.data.sugar;

        float multiplier = p.IsBastingFood(f)
            ? p.bastingCrustMultiplier
            : 1f;

        var profile=f.PhysicalProfile;
        if(profile!=null)
        {
            for(int i=0;i<6;i++)
            {
                if(!p.Touches(f,i))continue;
                float temp=f.surfaceTemp[i];
                float brown=IngredientPhysicalPolicy.BrowningIncrement(profile,temp,f.moisture[i],speed,dt)*multiplier;
                f.browning[i]=Mathf.Max(f.browning[i],Mathf.Min(1.15f,f.browning[i]+brown));
                f.AddProfileBurn(i,IngredientPhysicalPolicy.BurnIncrement(profile,temp,f.moisture[i],f.browning[i],dt));
                if(f.Burn(i)>0)f.browning[i]=Mathf.Max(f.browning[i],1f+f.Burn(i));
            }
            return;
        }
        for (int i = 0; i < 6; i++)
        {
            if (!p.Touches(f, i)) continue;

            float temp = f.surfaceTemp[i];

            if (temp < 140f || f.moisture[i] > 0f)
                continue;

            float browningSpeed =
                (temp - 140f) / 60f * 0.06f * speed;

            f.browning[i] = Mathf.Min(
                2f,
                f.browning[i] + browningSpeed * multiplier * dt
            );
        }
    }
}

public class ShrinkRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        if(f.PhysicalProfile!=null)return;
        if (f.data.protein > 0.1f && f.core > 55)
        {
            float old = f.juice;

            f.juice = Mathf.Max(
                0.75f,
                old - (f.core - 55) * 0.00015f * dt
            );

            f.transform.localScale *= Mathf.Pow(f.juice / old, 1f / 3);
        }

        if (!f.HasRenderableFat && f.data.fat > 0 && f.temperature > 60)
        {
            f.fatLeft = Mathf.Max(
                0.4f,
                f.fatLeft - (f.temperature - 60) * 0.0001f * dt
            );
        }
    }
}

// Lipid-rich faces render faster when they actually contact the hot
// cooking surface. A deliberately seared fat cap yields more than lean sides.
public class RenderFatRule : ICookingRule
{
    const float ReferenceFaceArea = .0375f; // original steak broad face

    public void Apply(FoodState f, Pan p, float dt)
    {
        if (!f.HasRenderableFat || dt <= 0f || f.amount <= .001f) return;
        float remaining = f.RemainingFatGrams;
        float initial = f.InitialFatGrams;
        float available = remaining - initial * Mathf.Clamp01(f.data.retainedFatFraction);
        if (available <= .0001f || initial <= .0001f) return;

        Vector3 s = f.transform.lossyScale;
        float xy = Mathf.Abs(s.x*s.y), xz = Mathf.Abs(s.x*s.z), yz = Mathf.Abs(s.y*s.z);
        float exposure = 0f, tempWeighted = 0f;
        Vector3 contactWeighted = Vector3.zero;
        for (int i = 0; i < 6; i++)
        {
            if (!p.Touches(f, i)) continue;
            float temp = f.surfaceTemp[i];
            float heat = Mathf.InverseLerp(f.data.fatRenderStartTemperature,
                Mathf.Max(f.data.fatRenderStartTemperature + 1f, f.data.fatRenderFullTemperature), temp);
            if (heat <= 0f) continue;
            float area = i < 2 ? xz : i < 4 ? yz : xy;
            float weight = heat * area / ReferenceFaceArea *
                (f.PhysicalProfile!=null&&f.PhysicalProfile.uniformRenderFat?1f:FatMaskGeometry.FaceCoverage(f.FatMaskMin,f.FatMaskSize,i));
            exposure += weight;
            tempWeighted += temp * weight;
            contactWeighted += f.transform.TransformPoint(FoodState.Sides[i] * .5f) * weight;
        }
        if (exposure <= .00001f) return;

        float requested = Mathf.Min(available,
            f.data.fatRenderGramsPerSecond * exposure * f.RemainingFatFraction * dt);
        if (requested <= .000001f) return;
        requested = Mathf.Min(requested, f.amount);
        float accepted = p.AddRenderedFat(f.data.renderedFat, requested,
            tempWeighted / exposure, contactWeighted * (1f / exposure));
        if (accepted > 0f) f.RemoveRenderedFat(accepted);
    }
}

public class MeltRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        if (!f.data.canMelt || f.amount <= 0)
            return;

        if (f.temperature < f.data.meltingTemperature)
            return;

        if (!f.meltInitialized)
        {
            f.meltInitialized = true;
            f.initialMeltAmount = f.amount;
            f.initialMeltScale = f.transform.localScale;
        }

        float temperatureFactor = Mathf.InverseLerp(
            f.data.meltingTemperature,
            f.data.meltingTemperature + 25f,
            p.temperature
        );

        float melted = Mathf.Min(
            f.amount,
            f.data.meltingRate * temperatureFactor * dt
        );

        if (melted <= 0) return;

        // A seasoned butter piece releases its actual surface spice into the
        // pan as it starts melting, retaining anything the physical vessel
        // cannot accept. Native butter still melts into the original fat phase.
        // Do not destroy the ingredient with a measurable unreleased dose.
        float seasoningMass=f.TasteSeasoning.TotalMass;
        if(seasoningMass>.001f)
        {
            var spice=f.TasteSeasoning.AsBatch(f.temperature);
            var contents=PanMixture.FindOrAdd(p);
            float spiceAccepted=contents?contents.Accept(spice,spice.Mass,f.transform.position):0;
            if(spiceAccepted>0)
                f.TasteSeasoning=f.TasteSeasoning.Fraction(1f-Mathf.Clamp01(spiceAccepted/seasoningMass));
            if(f.TasteSeasoning.TotalMass>.001f)return;
        }

        // A full vessel only accepts the actual available capacity.
        float accepted = p.AddMeltedIngredient(melted, f.data, f.temperature, f.transform.position);
        if (accepted <= 0f) return;
        if(f.UsesConservedFlavorBasis)f.RemoveProfileMelted(accepted);else f.amount-=accepted;

        Renderer r = f.GetComponent<Renderer>();

        if (r != null)
        {
            float oldBottom = r.bounds.min.y;

            float ratio = Mathf.Clamp01(
                f.amount / f.initialMeltAmount
            );

            float scale = Mathf.Pow(ratio, 1f / 3f);

            f.transform.localScale = f.initialMeltScale * scale;

            float newBottom = r.bounds.min.y;

            f.transform.position += Vector3.up * (oldBottom - newBottom);
        }

        if (f.amount <= 0.001f)
            Object.Destroy(f.gameObject);
    }
}
