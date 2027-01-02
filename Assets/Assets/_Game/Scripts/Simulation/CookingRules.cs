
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
        float thick = Mathf.Max(0.02f, Mathf.Min(s.x, s.y, s.z));

        float totalTemp = 0f;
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

                f.surfaceTemp[i] +=
                    (target - f.surfaceTemp[i]) *
                    Mathf.Min(1f, 0.03f * k * dt);
            }
            else
            {
                f.surfaceTemp[i] +=
                    (f.core - f.surfaceTemp[i]) *
                    Mathf.Min(1f, 0.005f / thick * dt);
            }

            totalTemp += f.surfaceTemp[i];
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
        float coreTarget = Mathf.Min(f.temperature, coreLimit);

        f.core += (coreTarget - f.core) *
                  Mathf.Min(1f, coreTransfer * dt);
    }
}

public class EvaporationRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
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
}

public class SurfaceRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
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
                FatMaskGeometry.FaceCoverage(f.FatMaskMin, f.FatMaskSize, i);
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
        f.amount -= accepted;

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
