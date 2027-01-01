using UnityEngine;

// Prototype bottles: they use existing grabbable interaction, ready for art replacement.
public class KitchenLiquidSupplies : MonoBehaviour
{
    public LiquidData oil;
    public LiquidData water;
    public Vector3 oilPosition = new Vector3(0.75f, 0.12f, -0.42f);
    public Vector3 waterPosition = new Vector3(0.90f, 0.12f, -0.42f);
    [Min(1f)] public float supplyGrams = 500f;

    void Start()
    {
        CreateBottle(oil, oilPosition);
        CreateBottle(water, waterPosition);
        KitchenPropsArt.Install();
    }

    void CreateBottle(LiquidData data, Vector3 position)
    {
        if (data == null) return;
        GameObject bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bottle.name = data.liquidName + " Bottle";
        bottle.transform.position = position;
        bottle.transform.localScale = new Vector3(0.09f, 0.065f, 0.09f);
        bottle.AddComponent<Grabbable>();
        var pourer = bottle.AddComponent<LiquidPourer>();
        pourer.Configure(data, supplyGrams);
    }
}

