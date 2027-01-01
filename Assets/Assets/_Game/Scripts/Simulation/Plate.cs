using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class Plate : MonoBehaviour
{
    public Order order;
    string result = "";
    const float ContactTolerance = 0.025f;

    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.enterKey.wasPressedThisFrame) return;

        Physics.SyncTransforms();
        result = Evaluate();
    }

    string Evaluate()
    {
        if (order == null) return "Δεν υπάρχει παραγγελία.";

        var plated = FoodState.All.Where(f => OnPlate(f)).ToList();
        string feedback = "";

        foreach (var r in order.items)
        {
            var found = plated.Where(f => f.data == r.ingredient).ToList();
            string name = r.ingredient.name.Replace("Data", "");
            if (found.Count == 0) { feedback += $"{name}: λείπει\n"; continue; }

            int n = found.Count;
            float amount = found.Sum(f => f.amount);
            string quantity = amount < r.minAmount ? "λίγη" :
                              r.maxAmount > 0 && amount > r.maxAmount ? "πολλή" : "σωστή";

            var crusts = found.Select(f => r.bothSides ? MainCrust(f)
                : f.browning.OrderByDescending(x => x).Take(2).Average()).ToList();

            int raw = found.Count(f => f.core < r.minCore);
            int cor = found.Count(f => f.core >= r.minCore && f.core <= r.maxCore);
            int over = found.Count(f => f.core > r.maxCore);
            int pale = 0, golden = 0, tooDark = 0, burnt = 0;
            for (int i = 0; i < n; i++)
            {
                if (found[i].browning.Any(x => x > 1.5f)) burnt++;
                else if (crusts[i] < r.minCrust) pale++;
                else if (crusts[i] <= r.maxCrust) golden++;
                else tooDark++;
            }

            feedback += $"{name} ({n} κομμ., {amount:0}g): ποσότητα {quantity}\n" +
                $"  ωμά {raw}, σωστά {cor}, παραψημένα {over}\n" +
                $"  λίγη κρούστα {pale}, χρυσαφένια {golden}, υπερβολική κρούστα {tooDark}, καμένα {burnt}\n";

            foreach (var need in r.seasonings)
            {
                string Judge(float v) => v < need.min ? "λίγο" : v > need.max ? "πολύ" : "σωστό";
                var s = need.seasoning;
                if (r.bothSides)
                    feedback += $"   {s.name}: πλευρά 1 {Judge(WeightedAverage(found, f => f.Level(s, BestCrustPair(f))))}, " +
                                $"πλευρά 2 {Judge(WeightedAverage(found, f => f.Level(s, BestCrustPair(f) + 1)))}\n";
                else
                    feedback += $"   {s.name}: " +
                                $"{Judge(WeightedAverage(found, f => Enumerable.Range(0, 6).Sum(i => f.Level(s, i))))}\n";
            }
        }

        var extras = plated
            .Where(f => !order.items.Any(r => r.ingredient == f.data))
            .GroupBy(f => f.data);
        foreach (var extra in extras)
            feedback += $"{extra.Key.name.Replace("Data", "")}: εκτός παραγγελίας ({extra.Sum(f => f.amount):0}g)\n";

        return feedback;
    }

    static float WeightedAverage(List<FoodState> foods, System.Func<FoodState, float> value)
    {
        float total = foods.Sum(f => Mathf.Max(0, f.amount));
        return total > 0f ? foods.Sum(f => value(f) * Mathf.Max(0, f.amount)) / total : 0f;
    }

    // Δύο απέναντι πλευρές, όχι πάντα οι τοπικές πάνω/κάτω.
    static int BestCrustPair(FoodState f)
    {
        int best = 0;
        for (int i = 2; i < 6; i += 2)
            if (Mathf.Min(f.browning[i], f.browning[i + 1]) >
                Mathf.Min(f.browning[best], f.browning[best + 1]))
                best = i;
        return best;
    }

    static float MainCrust(FoodState f)
    {
        int pair = BestCrustPair(f);
        return Mathf.Min(f.browning[pair], f.browning[pair + 1]);
    }

    bool OnPlate(FoodState f)
    {
        return SupportedByPlate(f, new HashSet<FoodState>());
    }

    bool SupportedByPlate(FoodState f, HashSet<FoodState> visited)
    {
        if (f == null || !f.GetComponent<Collider>().enabled || !visited.Add(f)) return false;

        Vector3 d = f.transform.position - transform.position;
        if (new Vector2(d.x, d.z).magnitude >= transform.lossyScale.x * 0.5f) return false;

        Bounds plateBounds = GetComponent<Collider>().bounds;
        Bounds foodBounds = f.GetComponent<Renderer>().bounds;
        float bottom = foodBounds.min.y;

        // Μετράμε ό,τι ακουμπά πραγματικά στο πιάτο ή σε άλλη τροφή που στηρίζεται σε αυτό.
        if (Mathf.Abs(bottom - plateBounds.max.y) <= ContactTolerance) return true;
        if (bottom < plateBounds.max.y - ContactTolerance) return false;

        foreach (var other in FoodState.All)
        {
            if (other == null || other == f || visited.Contains(other) ||
                !other.GetComponent<Collider>().enabled) continue;
            Bounds ob = other.GetComponent<Renderer>().bounds;
            if (ob.center.y >= foodBounds.center.y ||
                Mathf.Abs(bottom - ob.max.y) > ContactTolerance) continue;
            bool overlaps = foodBounds.min.x < ob.max.x && foodBounds.max.x > ob.min.x &&
                            foodBounds.min.z < ob.max.z && foodBounds.max.z > ob.min.z;
            if (overlaps && SupportedByPlate(other, visited)) return true;
        }
        return false;
    }

    void OnGUI()
    {
        if (order == null) return;
        GUI.Label(new Rect(10, Screen.height - 310, 700, 45), order.request + "  (Enter: σερβίρισμα)");
        GUI.Label(new Rect(10, Screen.height - 270, 700, 265), result);
    }
}
