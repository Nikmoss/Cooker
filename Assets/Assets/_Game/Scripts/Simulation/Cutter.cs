using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(GrabController))]
public class Cutter : MonoBehaviour
{
    GrabController grab;
    void Awake() => grab = GetComponent<GrabController>();

    void Update()
    {
        if (!Keyboard.current.cKey.wasPressedThisFrame || grab.Holding) return;
        Ray ray = Camera.main.ScreenPointToRay(grab.Pointer);
        if (!Physics.Raycast(ray, out RaycastHit hit) ||
            !hit.collider.TryGetComponent(out FoodState food)) return;

        Transform t = food.transform;
        Vector3 size = t.localScale;
        int a = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
        float c = t.InverseTransformPoint(hit.point)[a];
        if (Mathf.Abs(c) > 0.4f || size[a] < 0.04f) return;

        int plus = a == 0 ? 3 : a == 1 ? 0 : 4;
        int minus = a == 0 ? 2 : a == 1 ? 1 : 5;
        Piece(food, a, -0.5f, c, plus, -0.004f);
        Piece(food, a, c, 0.5f, minus, 0.004f);
        Destroy(food.gameObject);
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
    }
}