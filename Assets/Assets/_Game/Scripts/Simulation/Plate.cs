using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class Plate : MonoBehaviour
{
    public Order order;
    string result = "";

    void Update()
    {
        if (!Keyboard.current.enterKey.wasPressedThisFrame) return;
        result = "";
        foreach (var r in order.items)
        {
            var found = FoodState.All.Where(f => f.data == r.ingredient && OnPlate(f)).ToList();
            string name = r.ingredient.name.Replace("Data", "");
            if (found.Count == 0) { result += $"{name}: λείπει\n"; continue; }

            int n = found.Count;
            var crusts = found.Select(f => r.bothSides ? MainCrust(f)
                : f.browning.OrderByDescending(x => x).Take(2).Average()).ToList();

            int raw = found.Count(f => f.core < r.minCore);
            int cor = found.Count(f => f.core >= r.minCore && f.core <= r.maxCore);
            int over = found.Count(f => f.core > r.maxCore);
            int pale = crusts.Count(x => x < r.minCrust);
            int golden = crusts.Count(x => x >= r.minCrust && x <= r.maxCrust);
            int burnt = found.Count(f => f.browning.Any(x => x > 1.5f));

            result += $"{name} ({n} κομμ.): ωμά {raw},σωστο {cor}, παραψημένα {over}, " +
           $"λίγη κρούστα {pale}, χρυσαφένια {golden}, καμένα {burnt}\n";

            foreach (var need in r.seasonings)
            {
                string Judge(float v) => v < need.min ? "λίγο" : v > need.max ? "πολύ" : "σωστό";
                var s = need.seasoning;
                if (r.bothSides)
                    result += $"   {s.name}: πάνω {Judge(found.Average(f => f.Level(s, 0)))}, " +
                              $"κάτω {Judge(found.Average(f => f.Level(s, 1)))}\n";
                else
                    result += $"   {s.name}: " +
                              $"{Judge(found.Average(f => Enumerable.Range(0, 6).Sum(i => f.Level(s, i))))}\n";
            }
        }
    }

    float MainCrust(FoodState f)
    {
        var b = f.browning;
        return Mathf.Max(Mathf.Min(b[0], b[1]),
                         Mathf.Min(b[2], b[3]),
                         Mathf.Min(b[4], b[5]));
    }

    bool OnPlate(FoodState f)
    {
        Vector3 d = f.transform.position - transform.position;
        return f.GetComponent<Collider>().enabled &&
               new Vector2(d.x, d.z).magnitude < transform.lossyScale.x * 0.5f;
    }

    void OnGUI()
    {
        GUI.Label(new Rect(10, Screen.height - 230, 500, 90), order.request + "  (Enter: σερβίρισμα)");
        GUI.Label(new Rect(10, Screen.height - 200, 500, 190), result);
    }
}