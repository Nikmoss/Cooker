using UnityEngine;
using UnityEngine.InputSystem;

public class FoodInfo : MonoBehaviour
{
    bool visible = true;
    bool f1Held;

    void Awake() => visible = !CookerGameFlow.IsDemo;

    void Update()
    {
        bool pressed = Keyboard.current != null && Keyboard.current.f1Key.isPressed;
        if (pressed && !f1Held) visible = !visible;
        f1Held = pressed;
    }

    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible || (CookerGameFlow.IsDemo&&!visible)) return;
        GUI.Label(new Rect(10, 55, 190, 22), visible ? "F1: Hide food debug" : "F1: Show food debug");
        if (!visible) return;
        int y = 78;
        foreach (var f in FoodState.All)
        {
            if (y > Screen.height - 100)
            {
                GUI.Label(new Rect(10, y, 300, 22), "Additional pieces hidden • F1: hide debug");
                break;
            }
            int s = f.DownSide();
            GUI.Label(new Rect(10, y, 600, 22),
                $"{f.name}: {f.temperature:0}°C  πυρήνας {f.core:0}°C  (max {f.DonenessCore:0}°C)  " +
                $"υγρασία {f.moisture[s]:0.00}  ρόδισμα {f.browning[s]:0.00}");
            y += 20;
            if (f.HasRenderableFat)
            {
                GUI.Label(new Rect(30, y, 340, 22),
                    $"Λίπος: {f.RemainingFatGrams:0.0}/{f.InitialFatGrams:0.0} g ({f.RemainingFatFraction:P0})");
                y += 20;
            }

            if(f.TryGetComponent(out FoodInfusion infusion))
            {
                string flavor=infusion.Describe();
                if(!string.IsNullOrEmpty(flavor)){GUI.Label(new Rect(30,y,570,22),flavor);y+=20;}
            }
            foreach (var d in f.seasonings)
            {
                GUI.Label(new Rect(30, y, 300, 22),
                    $"{d.type.name}: πάνω {d.sides[0]:0.00}  κάτω {d.sides[1]:0.00}");
                y += 20;
            }
        }
    }
}