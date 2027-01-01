using UnityEngine;

public interface ICookingRule { void Apply(FoodState food, Pan pan, float dt); }

public class HeatRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        Vector3 s = f.transform.lossyScale;
        float thick = Mathf.Max(0.02f, Mathf.Min(s.x, s.y, s.z));

        float transfer = 1f;

        if (p.liquid != null && p.Submerged(f, f.DownSide()))
            transfer = p.liquid.heatTransfer;

        float k = 0.08f / thick * transfer;

        if (!p.Submerged(f, f.DownSide()) && !p.OnBottom(f)) k *= 0.15f;

        float targetTemp = Mathf.Min(p.temperature, 200f);

        f.temperature += (targetTemp - f.temperature) *
                         Mathf.Min(1, 0.03f * k * dt);

        f.core += (f.temperature - f.core) *
                  Mathf.Min(1, 0.04f * k * dt);
    }
}

public class EvaporationRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        for (int i = 0; i < 6; i++)
        {
            if (p.Submerged(f, i) && p.liquid.keepsWet) f.moisture[i] = 1;
            else if (p.Touches(f, i) && p.temperature > 100)
                f.moisture[i] = Mathf.Max(0, f.moisture[i] - (p.temperature - 100) / 600 * dt);
        }
    }
}

public class SurfaceRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        if (p.temperature <= 70) return;
        for (int i = 0; i < 6; i++)
            if (p.Touches(f, i))
                f.surface[i] = Mathf.Min(1, f.surface[i] + (p.temperature - 70) / 800 * dt);
    }
}

public class BrowningRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        if (p.temperature < 140) return;
        float speed = 0.7f + 1.5f * f.data.protein + 10 * f.data.sugar;
        for (int i = 0; i < 6; i++)
            if (p.Touches(f, i) && f.moisture[i] <= 0)
                f.browning[i] = Mathf.Min(2, f.browning[i] + (p.temperature - 140) / 60 * 0.06f * speed * dt);
    }
}

public class ShrinkRule : ICookingRule
{
    public void Apply(FoodState f, Pan p, float dt)
    {
        if (f.data.protein > 0.1f && f.core > 55)
        {
            float old = f.juice;
            f.juice = Mathf.Max(0.75f, old - (f.core - 55) * 0.00015f * dt);
            f.transform.localScale *= Mathf.Pow(f.juice / old, 1f / 3);
        }
        if (f.data.fat > 0 && f.temperature > 60)
            f.fatLeft = Mathf.Max(0.4f, f.fatLeft - (f.temperature - 60) * 0.0001f * dt);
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

        // Αποθήκευση αρχικού μεγέθους και ποσότητας.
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

        // Αφαιρούμε μόνο ποσότητα που δέχτηκε πραγματικά το σκεύος.
        if (!p.TryAddMeltedIngredient(melted, f.data)) return;
        f.amount -= melted;

        // Μίκρυνση του κύβου.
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

        // Όταν λιώσει ολόκληρος ο κύβος.
        if (f.amount <= 0.001f)
            Object.Destroy(f.gameObject);
    }
}