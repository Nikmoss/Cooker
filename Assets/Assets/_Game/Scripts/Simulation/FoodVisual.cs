using UnityEngine;

[RequireComponent(typeof(FoodState))]
public class FoodVisual : MonoBehaviour
{
    FoodState food;
    readonly Material[] sides = new Material[6];

    void Start()
    {
        food = GetComponent<FoodState>();
        for (int i = 0; i < 6; i++)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = FoodState.Sides[i] * 0.501f;
            q.transform.localRotation = Quaternion.LookRotation(-FoodState.Sides[i]);
            sides[i] = q.GetComponent<Renderer>().material;
        }
    }

    void Update()
    {
        var d = food.data;

        float k = food.core;
        Color inner = k < d.midTemp
    ? Color.Lerp(d.raw, d.mid, (k - 30) / (d.midTemp - 30))
    : Color.Lerp(d.mid, d.cooked, (k - d.midTemp) / (d.doneTemp - d.midTemp));

        for (int i = 0; i < 6; i++)
        {
            Color baseColor = Color.Lerp(d.raw, d.cooked, (food.surfaceTemp[i] - 40) / 40);
            float b = food.browning[i];
            Color start = food.isCut[i] ? inner : baseColor;
            start = Color.Lerp(start, d.cooked, food.surface[i]);
            Color c;
            if (b < 0.5f) c = Color.Lerp(start, d.golden, b / 0.5f);
            else if (b < 1) c = Color.Lerp(d.golden, d.browned, (b - 0.5f) / 0.5f);
            else c = Color.Lerp(d.browned, Color.black, b - 1);
            sides[i].color = c;
        }
    }
}