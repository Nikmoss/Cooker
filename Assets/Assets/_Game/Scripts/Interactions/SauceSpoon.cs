using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Grabbable), typeof(Collider))]
public class SauceSpoon : MonoBehaviour
{
    [Min(1)] public float capacity = 20f;
    [Min(1)] public float scoopRate = 36f;
    [Min(1)] public float pourRate = 22f;
    public SaucePortion Contents { get; private set; }
    public bool IsHeld => !GetComponent<Collider>().enabled;
    public Vector3 BowlPoint => transform.position+transform.right*.069f+transform.up*.010f;

    SaucePlate plate;
    Pan pan;
    Transform fill;
    LineRenderer stream;
    MaterialPropertyBlock properties;
    Material material;
    string action = "";

    public void Configure(Material sauceMaterial, SaucePlate target)
    {
        material = sauceMaterial; plate = target;
        properties = new MaterialPropertyBlock();
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Sauce in spoon";
        go.GetComponent<Collider>().enabled = false;
        Destroy(go.GetComponent<Collider>());
        fill = go.transform;
        fill.SetParent(transform,false);
        fill.localPosition = new Vector3(.069f/transform.localScale.x,.010f/transform.localScale.y,0);
        go.GetComponent<Renderer>().sharedMaterial = material;
        go.SetActive(false);

        var line = new GameObject("Sauce pour stream");
        line.transform.SetParent(transform,false);
        stream = line.AddComponent<LineRenderer>();
        stream.useWorldSpace = true;
        stream.positionCount = 2;
        stream.startWidth = .005f;
        stream.endWidth = .003f;
        stream.sharedMaterial = material;
        stream.enabled = false;
    }

    void Update()
    {
        if (stream) stream.enabled = false;
        if (!IsHeld) return;
        Vector3 point = BowlPoint;
        pan = null;
        foreach (var candidate in Pan.All)
            if (candidate != null && candidate.HasSauce && candidate.CanReceivePour(point) &&
                (pan == null || candidate.LiquidSurfaceY > pan.LiquidSurfaceY)) pan = candidate;
        bool plateTarget = plate != null && plate.CanReceive(point);
        bool space = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
        if (pan != null)
        {
            action = Contents.Grams >= capacity-.01f ? "Full • move to plate" : "Hold SPACE to scoop";
            if (space) ScoopFrom(pan,scoopRate*Time.deltaTime);
        }
        else if (plateTarget)
        {
            action = Contents.Grams > .01f ? "Hold SPACE and drag to plate" : "Empty • scoop sauce";
            if (space && PourTo(plate,point,pourRate*Time.deltaTime) > 0f && stream)
            {
                stream.enabled = true;
                stream.SetPosition(0,point);
                point.y = plate.GetComponent<Collider>().bounds.max.y+.005f;
                stream.SetPosition(1,point);
            }
        }
        else action = Contents.Grams > .01f ? "Move bowl over a bare plate spot" : "Move bowl over pan sauce";
    }

    public float ScoopFrom(Pan source, float requested)
    {
        if (source == null || requested <= 0f) return 0f;
        var taken = source.TakeSauce(Mathf.Min(requested,Mathf.Max(0f,capacity-Contents.Grams)));
        Contents = Contents.Plus(taken);
        RefreshFill();
        return taken.Grams;
    }

    public float PourTo(SaucePlate target, Vector3 point, float requested)
    {
        if (target == null || requested <= 0f || Contents.Grams <= .000001f) return 0f;
        var offered = Contents.Fraction(requested/Contents.Grams);
        float accepted = target.Deposit(offered,point);
        Contents = Contents.Fraction(1f-accepted/Contents.Grams);
        RefreshFill();
        return accepted;
    }

    void RefreshFill()
    {
        if (!fill) return;
        fill.gameObject.SetActive(Contents.Grams > .01f);
        float factor = Mathf.Lerp(.45f,1f,Contents.Grams/capacity);
        fill.localScale = new Vector3(.075f/transform.localScale.x*factor,
            .005f/transform.localScale.y,.043f/transform.localScale.z*factor);
        properties.SetColor("_BaseColor",Contents.Color);
        fill.GetComponent<Renderer>().SetPropertyBlock(properties);
    }

    void OnDisable()
    {
        if (stream) stream.enabled = false;
    }

    void OnGUI()
    {
        if (!IsHeld) return;
        GUI.Label(new Rect(Screen.width-370,10,360,24),
            $"Sauce spoon {Contents.Grams:0.0}/{capacity:0}g | {action}");
    }
}
