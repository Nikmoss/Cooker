
using UnityEngine;
using UnityEngine.InputSystem;

public class Pan : MonoBehaviour
{
    [Header("Pan")]
    public float temperature = 20;
    public bool on;
    public Key key = Key.H;
    public LiquidData liquid;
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
    public float liquidCoreRate = 0.0015f;
    [Min(0f)] public float bastingCoreRate = 0.004f;

    [Range(0f, 1f)]
    public float bastingCrustMultiplier = 0.15f;

    [Range(0f, 1f)]
    public float bastingSurfaceMultiplier = 0.35f;

    public bool IsBasting => butterAmount > 0.01f;

    readonly ICookingRule[] rules =
    {
        new HeatRule(),
        new EvaporationRule(),
        new SurfaceRule(),
        new BrowningRule(),
        new ShrinkRule(),
        new MeltRule()
    };

    float Bottom => transform.position.y + transform.lossyScale.y;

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
        if (Keyboard.current[key].wasPressedThisFrame)
            on = !on;

        float target = on
            ? (liquid ? liquid.maxTemp : 200f)
            : 20f;

        temperature = Mathf.MoveTowards(
            temperature,
            target,
            30f * Time.deltaTime
        );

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

            if (Contains(food))
            {
                foreach (var rule in rules)
                    rule.Apply(food, this, Time.deltaTime);
            }
        }
    }

    public void AddMeltedIngredient(float grams, IngredientData ingredient)
    {
        if (ingredient.meltedLiquid == null) return;

        LiquidData melted = ingredient.meltedLiquid;

        if (melted == butterLiquid)
            butterAmount += grams;
        else if (melted == oilLiquid)
            oilAmount += grams;
        else if (melted == waterLiquid)
            waterAmount += grams;
        else
            return;

        level += grams / 100f * ingredient.liquidLevelPer100g;

        if (liquid == null)
        {
            liquid = melted;

            GameObject go = GameObject.CreatePrimitive(
                PrimitiveType.Cylinder
            );

            go.name = melted.liquidName + " Visual";

            Destroy(go.GetComponent<Collider>());

            visual = go.transform;
            visual.SetParent(transform, false);

            if (melted.material != null)
            {
                visual.GetComponent<Renderer>().sharedMaterial =
                    melted.material;
            }
        }
    }

    public bool Submerged(FoodState f, int side)
    {
        if (liquid == null)
            return false;

        Vector3 point = f.transform.TransformPoint(
            FoodState.Sides[side] * 0.5f
        );

        Vector3 localPoint = transform.InverseTransformPoint(point);

        bool insideHorizontal =
            Mathf.Abs(localPoint.x) < 0.48f &&
            Mathf.Abs(localPoint.z) < 0.48f;

        float oilSurfaceY = transform.InverseTransformPoint(
            new Vector3(
                transform.position.x,
                Bottom + level,
                transform.position.z
            )
        ).y;

        bool belowOilSurface = localPoint.y < oilSurfaceY;

        return insideHorizontal && belowOilSurface;
    }

    public bool OnBottom(FoodState f) =>
        f.GetComponent<Renderer>().bounds.min.y < Bottom + 0.015f;

    public bool Touches(FoodState f, int side) =>
        Submerged(f, side) ||
        (side == f.DownSide() && OnBottom(f));

    public bool Contains(FoodState f)
    {
        Vector3 d = f.transform.position - transform.position;

        return f.GetComponent<Collider>().enabled &&
               Mathf.Abs(d.y) < 0.25f &&
               new Vector2(d.x, d.z).magnitude <
               transform.lossyScale.x * 0.5f;
    }

    void OnGUI()
    {
        GUI.Label(
            new Rect(
                10 + (int)(key == Key.H ? 0 : key == Key.J ? 220 : 440),
                10,
                220,
                25
            ),
            $"{name} {temperature:0}°C ({key}: {(on ? "on" : "off")})"
        );
    }
}
