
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
            if (touching || basted)
            {
                float transfer = basted ? 0.65f * p.FatHeatTransfer : p.LiquidHeatTransfer(contact);

                float k = 0.08f / thick * transfer;
                float target = basted ? Mathf.Min(p.temperature, 160f) : p.LiquidTemperature(contact);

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
            coreRate = p.oilAmount > 0.001f && !p.HasWater
                ? Mathf.Lerp(p.dryCoreRate, p.liquidCoreRate, submergedFaces / 6f)
                : p.liquidCoreRate;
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

        if (f.data.fat > 0 && f.temperature > 60)
        {
            f.fatLeft = Mathf.Max(
                0.4f,
                f.fatLeft - (f.temperature - 60) * 0.0001f * dt
            );
        }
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
