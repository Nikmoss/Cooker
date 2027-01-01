using System.Collections.Generic;
using UnityEngine;

public class FoodState : MonoBehaviour
{
    public static readonly List<FoodState> All = new();
    public static readonly Vector3[] Sides =
        { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };


    [Header("Quantity")]
    public float amount = 100f; // γραμμάρια
    [HideInInspector] public bool meltInitialized;
    [HideInInspector] public float initialMeltAmount;
    [HideInInspector] public Vector3 initialMeltScale;
    public IngredientData data;
    public float temperature = 20;
    public float core = 20;
    public float[] surface = new float[6];
    public bool[] isCut = new bool[6];
    public float[] moisture = new float[6];
    public float[] browning = new float[6];
    public float juice = 1, fatLeft = 1;
    public float[] surfaceTemp = new float[6];
    [SerializeField, Min(0)] float ambientCoolingRate = 0.05f;
    [SerializeField, Min(0)] float coreCoolingRate = 0.025f;
    const float AmbientTemperature = 20f;
    int lastCookingFrame = -1;

    // Το τηγάνι ενημερώνει την θερμοκρασία πριν το LateUpdate.
    public bool TryBeginCooking()
    {
        if (lastCookingFrame == Time.frameCount) return false;
        lastCookingFrame = Time.frameCount;
        return true;
    }

    void LateUpdate()
    {
        if (lastCookingFrame == Time.frameCount) return;

        float dt = Time.deltaTime;
        float cooling = 1f - Mathf.Exp(-ambientCoolingRate * dt);
        float total = 0f;
        for (int i = 0; i < surfaceTemp.Length; i++)
        {
            surfaceTemp[i] = Mathf.Lerp(surfaceTemp[i], AmbientTemperature, cooling);
            total += surfaceTemp[i];
        }
        temperature = total / surfaceTemp.Length;
        core = Mathf.Lerp(core, temperature, 1f - Mathf.Exp(-coreCoolingRate * dt));
    }


    void Awake()
    {
        for (int i = 0; i < 6; i++)
        {
            moisture[i] = 0.3f;
            surfaceTemp[i] = temperature;
        }
    }
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public int DownSide()
    {
        int best = 0;
        float score = -2;
        for (int i = 0; i < 6; i++)
        {
            float s = Vector3.Dot(transform.TransformDirection(Sides[i]), Vector3.down);
            if (s > score) { score = s; best = i; }
        }
        return best;
    }

    [System.Serializable]
    public class Dose { public SeasoningData type; public float[] sides = new float[6]; }

    public System.Collections.Generic.List<Dose> seasonings = new();

    public float Level(SeasoningData s, int side) =>
        seasonings.Find(d => d.type == s)?.sides[side] ?? 0;

    public void AddSeasoning(SeasoningData s, float amount, int side)
    {
        var dose = seasonings.Find(d => d.type == s);
        if (dose == null) seasonings.Add(dose = new Dose { type = s });
        dose.sides[side] += amount;
    }
}