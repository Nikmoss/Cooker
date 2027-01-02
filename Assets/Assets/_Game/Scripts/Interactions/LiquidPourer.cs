using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Grabbable), typeof(Collider))]
public class LiquidPourer : MonoBehaviour
{
    public LiquidData contents;
    [Min(0f)] public float remainingGrams = 500f;
    [Min(1f)] public float gramsPerSecond = 80f;

    Collider bottleCollider;
    LineRenderer stream;
    Pan target;
    float lastAccepted;

    public bool IsHeld => bottleCollider != null && !bottleCollider.enabled;

    void Awake()
    {
        bottleCollider = GetComponent<Collider>();
        GameObject streamObject = new GameObject("Pour stream");
        streamObject.transform.SetParent(transform, false);
        stream = streamObject.AddComponent<LineRenderer>();
        stream.useWorldSpace = true;
        stream.positionCount = 2;
        stream.startWidth = 0.008f;
        stream.endWidth = 0.004f;
        stream.enabled = false;
    }

    public void Configure(LiquidData data, float grams)
    {
        contents = data;
        remainingGrams = grams;
        if (data != null && data.material != null)
        {
            GetComponent<Renderer>().sharedMaterial = data.material;
            stream.sharedMaterial = data.material;
        }
    }

    void Start()
    {
        if (contents != null && contents.material != null)
            stream.sharedMaterial = contents.material;
    }

    void Update()
    {
        lastAccepted = 0f;
        target = IsHeld ? FindTarget() : null;
        bool pouring = IsHeld && target != null && remainingGrams > 0.001f &&
                       contents != null && Keyboard.current != null &&
                       Keyboard.current.spaceKey.isPressed;

        if (pouring)
            lastAccepted = PourInto(target, gramsPerSecond * Time.deltaTime);

        stream.enabled = lastAccepted > 0f;
        if (stream.enabled)
        {
            Vector3 point = transform.position;
            Vector3 origin = point + Vector3.up * 0.02f;
            // Keep the prototype stream descending even when the player lowers
            // a bottle close to the liquid surface.
            origin.y = Mathf.Max(origin.y, target.LiquidSurfaceY + 0.015f);
            stream.SetPosition(0, origin);
            point.y = target.LiquidSurfaceY;
            stream.SetPosition(1, point);
        }
    }

    public float PourInto(Pan pan, float requestedGrams)
    {
        if (pan == null || contents == null || requestedGrams <= 0f) return 0f;
        float requested = Mathf.Min(remainingGrams, requestedGrams);
        float accepted = pan.AddLiquid(contents, requested, 20f, transform.position);
        remainingGrams = Mathf.Max(0f, remainingGrams - accepted);
        return accepted;
    }

    Pan FindTarget()
    {
        Pan best = null;
        float highest = float.NegativeInfinity;
        foreach (Pan pan in Pan.All)
        {
            if (pan == null || !pan.CanReceivePour(transform.position)) continue;
            if (contents != null && contents.liquidName == "Beef stock" && pan.stockLiquid != contents) continue;
            if (pan.LiquidSurfaceY > highest)
            {
                best = pan;
                highest = pan.LiquidSurfaceY;
            }
        }
        return best;
    }

    void OnDisable()
    {
        if (stream != null) stream.enabled = false;
    }

    void OnGUI()
    {
        if (!IsHeld || contents == null) return;
        string action = target == null ? (contents.liquidName == "Beef stock" ? "Move above skillet (H)" : "Move above a pan") :
            remainingGrams <= 0.001f ? "Empty" :
            target.level >= target.maxLiquidLevel - 0.00001f ? "Pan full" :
            lastAccepted > 0f ? $"Pouring into {target.name}" : $"Hold SPACE over {target.name}";
        GUI.Label(new Rect(Screen.width - 320, 10, 310, 26),
            $"{contents.liquidName}: {remainingGrams:0}g | {action}");
    }
}
