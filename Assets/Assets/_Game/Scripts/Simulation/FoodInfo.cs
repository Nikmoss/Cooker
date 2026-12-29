using UnityEngine;

public class FoodInfo : MonoBehaviour
{
    void OnGUI()
    {
        int y = 35;
        foreach (var f in FoodState.All)
        {
            int s = f.DownSide();
            GUI.Label(new Rect(10, y, 600, 22),
                $"{f.name}: {f.temperature:0}°C  πυρήνας {f.core:0}°C  " +
                $"υγρασία {f.moisture[s]:0.00}  ρόδισμα {f.browning[s]:0.00}");
            y += 20;

            foreach (var d in f.seasonings)
            {
                GUI.Label(new Rect(30, y, 300, 22),
                    $"{d.type.name}: πάνω {d.sides[0]:0.00}  κάτω {d.sides[1]:0.00}");
                y += 20;
            }
        }
    }
}