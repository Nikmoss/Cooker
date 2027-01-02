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
        var stock = Resources.Load<LiquidData>("CookerArt/Stock");
        if (stock != null)
        {
            foreach (var pan in Pan.All)
                if (pan != null && pan.key == UnityEngine.InputSystem.Key.H) pan.stockLiquid = stock;
            CreateBottle(stock, new Vector3(.59f,.12f,-.42f));
            var plate = FindAnyObjectByType<Plate>();
            if (plate != null)
            {
                var garnish = plate.gameObject.AddComponent<SaucePlate>();
                garnish.material = stock.material;
                var spoon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spoon.name = "Sauce Spoon";
                spoon.transform.position = new Vector3(-.47f,.064f,-.56f);
                spoon.transform.localScale = new Vector3(.27f,.024f,.067f);
                spoon.AddComponent<Grabbable>();
                var tool = spoon.AddComponent<SauceSpoon>();
                tool.Configure(stock.material,garnish);
                var decoration = GameObject.Find("Decorative Spoon");
                if (decoration != null) decoration.SetActive(false);
            }
        }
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

