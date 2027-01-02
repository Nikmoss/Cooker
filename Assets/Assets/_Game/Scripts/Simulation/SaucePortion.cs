using UnityEngine;

// A scoop carries exactly the proportions taken from the pan. Dissolved stock
// solids and water remain separate so reduction, dilution and transfer conserve mass.
public readonly struct SaucePortion
{
    public readonly float Water, Solids, Butter, Oil, BeefFat, ScorchedSolids, Temperature;
    public SaucePortion(float water, float solids, float butter, float oil, float beefFat,
                        float scorchedSolids, float temperature)
    {
        Water = water; Solids = solids; Butter = butter; Oil = oil; BeefFat = beefFat;
        ScorchedSolids = scorchedSolids; Temperature = temperature;
    }

    public float Fat => Butter + Oil + BeefFat;
    public float Grams => Water + Solids + Fat;
    public float Concentration => Solids / Mathf.Max(.000001f, Water + Solids);
    public float Thickness => Mathf.InverseLerp(.08f, .32f, Concentration);
    public float Burnt => Solids > .000001f ? Mathf.Clamp01(ScorchedSolids / Solids) : 0f;
    public float Quality
    {
        get
        {
            if (Solids <= .000001f || Grams <= .000001f) return 0f;
            float body = Mathf.Min(Mathf.InverseLerp(.08f, .18f, Concentration),
                                  1f - Mathf.InverseLerp(.26f, .42f, Concentration));
            float grease = Mathf.InverseLerp(.40f, .70f, Fat / Grams);
            return Mathf.Clamp01(body * (1f - grease) * (1f - Burnt));
        }
    }

    public string Stage => Burnt >= .15f ? "Scorched" :
        Concentration < .18f ? "Thin" : Concentration <= .26f ? "Silky" :
        Concentration < .42f ? "Thick" : "Over-reduced";

    public Color Color => ColorFor(Thickness, Burnt);
    public static Color ColorFor(float thickness, float burnt) =>
        UnityEngine.Color.Lerp(UnityEngine.Color.Lerp(new Color(.54f,.29f,.12f, .86f),
            new Color(.21f,.075f,.024f, .98f), thickness), new Color(.036f,.022f,.015f,1f), burnt);

    public SaucePortion Fraction(float f)
    {
        f = Mathf.Clamp01(f);
        return new SaucePortion(Water*f, Solids*f, Butter*f, Oil*f, BeefFat*f,
                                ScorchedSolids*f, Temperature);
    }
    public SaucePortion Plus(SaucePortion other) =>
        new SaucePortion(Water+other.Water, Solids+other.Solids, Butter+other.Butter,
                         Oil+other.Oil, BeefFat+other.BeefFat, ScorchedSolids+other.ScorchedSolids,
                         (Temperature*Grams+other.Temperature*other.Grams)/Mathf.Max(.000001f, Grams+other.Grams));
}
