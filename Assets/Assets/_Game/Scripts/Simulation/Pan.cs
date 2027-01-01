using UnityEngine;
using UnityEngine.InputSystem;

public class Pan : MonoBehaviour
{
    public float temperature = 20;
    public bool on;
    public Key key = Key.H;
    public LiquidData liquid;          // άδειο = στεγνό τηγάνι
    public float level = 0.05f;

    Transform visual;
    [Header("Liquids")]
    public LiquidData butterLiquid;
    public float butterAmount;

    public LiquidData oilLiquid;
    public float oilAmount;

    public LiquidData waterLiquid;
    public float waterAmount;

    [Header("Cooking Tuning")]
    [Min(0f)] public float dryCoreRate = 0.0008f;
    [Min(0f)] public float liquidCoreRate = 0.0025f;
    [Min(0f)] public float bastingCoreRate = 0.004f;
    [Range(0f, 1f)] public float bastingCrustMultiplier = 0.15f;
    [Range(0f, 1f)] public float bastingSurfaceMultiplier = 0.35f;
    [Min(0.01f)] public float minBastingButter = 5f;

    public bool HasBastingButter => liquid != null && liquid == butterLiquid &&
                                    butterAmount >= minBastingButter;

    // Το λιωμένο βούτυρο από μόνο του δεν είναι basting: κράτα B για να περιχύνεις.
    public bool IsBasting => HasBastingButter && temperature >= 100f &&
                             Keyboard.current != null && Keyboard.current.bKey.isPressed;

    public bool IsBastingFood(FoodState food) => IsBasting && !food.data.canMelt;

    public bool BastesSide(FoodState food, int side) =>
        IsBastingFood(food) && side == (food.DownSide() ^ 1);

    readonly ICookingRule[] rules =
        { new HeatRule(), new EvaporationRule(), new SurfaceRule(), new BrowningRule(), new ShrinkRule(), new MeltRule() };

    float Bottom => transform.position.y + transform.lossyScale.y;
    public float LiquidSurfaceY => Bottom + Mathf.Max(0f, level);

    void Start()
    {
        if (liquid == null) return;

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "PanLiquidVisual";
        Destroy(go.GetComponent<Collider>());

        go.GetComponent<Renderer>().sharedMaterial = liquid.material;
        visual = go.transform;
        visual.SetParent(transform, false);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame) on = !on;
        float target = on ? (liquid ? liquid.maxTemp : 200) : 20;
        temperature = Mathf.MoveTowards(temperature, target, 30 * Time.deltaTime);

        if (visual)
        {
            Vector3 s = transform.lossyScale;

            visual.localScale = new Vector3(
                0.96f,
                level / (2f * s.y),
                0.96f
            );

            visual.localPosition = new Vector3(
                0,
                (s.y + level / 2f) / s.y,
                0
            );
        }

        var foods = FoodState.All.ToArray();

        foreach (var food in foods)
        {
            if (food == null) continue;

            if (Contains(food) && food.TryBeginCooking())
            {
                foreach (var rule in rules)
                    rule.Apply(food, this, Time.deltaTime);
            }
        }
    }
    public bool TryAddMeltedIngredient(float grams, IngredientData ingredient)
    {
        if (grams <= 0f || ingredient == null || ingredient.meltedLiquid == null) return false;

        LiquidData melted = ingredient.meltedLiquid;

        // Μην αφαιρούμε στερεό όταν το σκεύος δεν μπορεί να δεχτεί το υγρό.
        // Προς το παρόν υποστηρίζεται ένα είδος υγρού ανά σκεύος.
        if (liquid != null && liquid != melted) return false;

        if (melted == butterLiquid)
            butterAmount += grams;
        else if (melted == oilLiquid)
            oilAmount += grams;
        else if (melted == waterLiquid)
            waterAmount += grams;
        else
            return false;

        // Κρατάμε την υπάρχουσα λογική για το συνολικό επίπεδο.
        level += grams / 100f * ingredient.liquidLevelPer100g;

        if (liquid == null)
        {
            liquid = melted;

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = melted.liquidName + " Visual";
            Destroy(go.GetComponent<Collider>());

            visual = go.transform;
            visual.SetParent(transform, false);

            if (melted.material != null)
                visual.GetComponent<Renderer>().sharedMaterial = melted.material;
        }
        return true;
    }

    const float ContactTolerance = 0.015f;

    public bool Submerged(FoodState f, int side)
    {
        if (liquid == null || level <= 0f || !Contains(f))
            return false;

        Vector3 point = f.transform.TransformPoint(FoodState.Sides[side] * 0.5f);
        Vector3 localPoint = transform.InverseTransformPoint(point);
        bool insideHorizontal = localPoint.x * localPoint.x + localPoint.z * localPoint.z < 0.48f * 0.48f;

        // Ελέγχουμε και τον πυθμένα, όχι μόνο την επιφάνεια του υγρού.
        return insideHorizontal &&
               point.y >= Bottom - ContactTolerance &&
               point.y <= Bottom + level;
    }

    public bool OnBottom(FoodState f) =>
        Contains(f) && Mathf.Abs(f.GetComponent<Renderer>().bounds.min.y - Bottom) <= ContactTolerance;

    public bool Touches(FoodState f, int side) =>
        Submerged(f, side) || (side == f.DownSide() && OnBottom(f));

    public bool Contains(FoodState f)
    {
        if (!f.GetComponent<Collider>().enabled) return false;

        Vector3 d = f.transform.position - transform.position;
        if (new Vector2(d.x, d.z).magnitude >= transform.lossyScale.x * 0.5f)
            return false;

        Bounds bounds = f.GetComponent<Renderer>().bounds;
        return bounds.min.y >= Bottom - ContactTolerance &&
               bounds.min.y <= Bottom + Mathf.Max(level, 0f) + ContactTolerance;
    }

    void OnGUI()
    {
        string basting = HasBastingButter ? (IsBasting ? " | BASTING" : " | Hold B") : "";
        GUI.Label(new Rect(10 + (int)(key == Key.H ? 0 : key == Key.J ? 220 : 440), 10, 220, 25),
            $"{name} {temperature:0}°C ({key}: {(on ? "on" : "off")}){basting}");
    }
}