using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(GrabController))]
public class Cutter : MonoBehaviour
{
    GrabController grab;
    void Awake() => grab = GetComponent<GrabController>();
    [SerializeField] float bladeLength = 0.35f;
    bool across;          // false: κάθετη γραμμή, true: 90 μοίρες
    Transform preview;

    void Start()
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().material.color = Color.red;
        preview = g.transform;
    }

    void Update()
    {
        preview.gameObject.SetActive(false);
        if (Keyboard.current.rKey.wasPressedThisFrame) across = !across;
        if (grab.Holding) return;

        Ray ray = Camera.main.ScreenPointToRay(grab.Pointer);
        if (!Physics.Raycast(ray, out RaycastHit hit)) return;

        Vector3 p = hit.point;
        preview.gameObject.SetActive(true);
        preview.position = p + Vector3.up * 0.01f;
        preview.rotation = Quaternion.identity;
        preview.localScale = across ? new Vector3(bladeLength, 0.004f, 0.004f)
                                    : new Vector3(0.004f, 0.004f, bladeLength);

        if (!Keyboard.current.cKey.wasPressedThisFrame) return;

        Vector3 normal = across ? Vector3.forward : Vector3.right;
        int blade = across ? 0 : 2;   // ο άξονας πάνω στον οποίο απλώνεται η λάμα

        foreach (var food in FoodState.All.ToArray())
        {
            if (!food.GetComponent<Collider>().enabled) continue;

            // ακουμπάει η λάμα το αντικείμενο;
            Bounds b = food.GetComponent<Renderer>().bounds;
            if (b.max[blade] < p[blade] - bladeLength / 2 ||
                b.min[blade] > p[blade] + bladeLength / 2) continue;

            Transform t = food.transform;
            int a = 0;
            float best = -1;
            for (int i = 0; i < 3; i++)
            {
                Vector3 axis = Vector3.zero;
                axis[i] = 1;
                float d = Mathf.Abs(Vector3.Dot(t.TransformDirection(axis), normal));
                if (d > best) { best = d; a = i; }
            }

            float c = t.InverseTransformPoint(new Vector3(p.x, t.position.y, p.z))[a];
            if (Mathf.Abs(c) > 0.4f || t.localScale[a] < 0.04f) continue;

            int plus = a == 0 ? 3 : a == 1 ? 0 : 4;
            int minus = a == 0 ? 2 : a == 1 ? 1 : 5;
            Piece(food, a, -0.5f, c, plus, -0.004f);
            Piece(food, a, c, 0.5f, minus, 0.004f);
            Destroy(food.gameObject);
        }
    }

    void Piece(FoodState src, int a, float from, float to, int cutSide, float gap)
    {
        Transform t = src.transform;
        Vector3 local = Vector3.zero;
        local[a] = (from + to) * 0.5f;
        Vector3 pos = t.TransformPoint(local);
        Vector3 dir = Vector3.zero;
        dir[a] = 1;
        pos += t.TransformDirection(dir) * gap;

        var copy = Instantiate(src.gameObject, t.parent).GetComponent<FoodState>();
        foreach (Transform child in copy.transform) Destroy(child.gameObject);
        copy.name = src.name;
        Vector3 s = t.localScale;
        s[a] *= to - from;
        copy.transform.localScale = s;
        copy.transform.position = pos;
        copy.moisture = (float[])src.moisture.Clone();
        copy.browning = (float[])src.browning.Clone();
        copy.moisture[cutSide] = 0.3f; // η νέα επιφάνεια είναι υγρή και άψητη
        copy.browning[cutSide] = 0;
        copy.isCut[cutSide] = true;
        copy.surface = (float[])src.surface.Clone();
        copy.surface[cutSide] = 0;
        foreach (var d in copy.seasonings) d.sides[cutSide] = 0;

        copy.amount = src.amount * (to - from);
        copy.meltInitialized = false;
    }
}