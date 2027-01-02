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
        KitchenThermometer.InstallOriginalCounter();
        if(CookerGameFlow.IsDemo)
        {
            // Steak needs the real native oil/heat path. Water and mixing
            // supplies only exist once their stage mask is unlocked.
            CreateBottle(oil,oilPosition);
            if(DemoKitchenGate.Allows(Cooker.Demo.DemoUnlock.SweetSourInputs))CreateBottle(water,waterPosition);
            KitchenPropsArt.Install();
            if(DemoKitchenGate.Allows(Cooker.Demo.DemoUnlock.Chili))
                AdvancedPrepStation.SpawnChili(new Vector3(1.73f,.115f,.37f));
            if(DemoKitchenGate.Allows(Cooker.Demo.DemoUnlock.MixingCounter))AdvancedPrepStation.InstallDemo();
            return; // Never create eggs or the unrelated advanced catalog in this demo.
        }
        CreateBottle(oil, oilPosition);
        CreateBottle(water, waterPosition);
        KitchenPropsArt.Install();
        // Eggs are finite supplies for this clean station, placed only on
        // the actual supported right prep counter in this branch.
        var counter = GameObject.Find("Right prep counter");
        if (counter && counter.TryGetComponent(out Collider support) && support.enabled)
        {
            float top = support.bounds.max.y;
            for (int i=0;i<4;i++)
                EggSupply.Spawn(new Vector3(1.11f+i*.105f, top+EggSupply.WholeSize.y*.5f, .60f));
            EggSupply.SpawnBowl(new Vector3(1.68f, top+EggSupply.BowlSize.y*.5f, .60f));
        }
        AdvancedPrepStation.Install();
        GenericIngredientSupplies.Install();
        OvenStation.Install();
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

