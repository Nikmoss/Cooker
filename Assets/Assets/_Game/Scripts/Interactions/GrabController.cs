using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GrabController : MonoBehaviour
{
    [SerializeField] float lift = 0.2f;
    [SerializeField] float rotateSpeed = 0.4f;
    [SerializeField] float pointerSpeed = 1f;
    Grabbable held;
    Vector2 pointer;
    readonly List<(Transform t, Vector3 offset)> followers = new();

    public Vector2 Pointer => pointer;
    public bool Holding => held != null;

    void Start()
    {
        pointer = new Vector2(Screen.width, Screen.height) * 0.5f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        // μετά από Esc, ένα κλικ ξανακλειδώνει
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            return;
        }

        var cam = Camera.main;
        Vector2 delta = mouse.delta.ReadValue();

        if (held != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0)
                lift = Mathf.Clamp(lift + Mathf.Sign(scroll) * 0.03f, 0.05f, 0.6f);

            // στοίβα: 90 μοίρες οριζόντια ανά κλικ
            if (followers.Count > 0 && mouse.rightButton.wasPressedThisFrame)
                TurnStack();

            // ένα κομμάτι: ελεύθερη περιστροφή
            if (followers.Count == 0 && mouse.rightButton.isPressed)
            {
                Transform h = held.transform;
                Vector3 center = held.GetComponent<Renderer>().bounds.center;
                h.RotateAround(center, cam.transform.up, -delta.x * rotateSpeed);
                h.RotateAround(center, cam.transform.right, delta.y * rotateSpeed);
                return;
            }
        }

        pointer += delta * pointerSpeed;
        pointer.x = Mathf.Clamp(pointer.x, 0, Screen.width);
        pointer.y = Mathf.Clamp(pointer.y, 0, Screen.height);

        if (!Physics.Raycast(cam.ScreenPointToRay(pointer), out RaycastHit hit)) return;
        bool click = mouse.leftButton.wasPressedThisFrame;

        if (held == null)
        {
            if (click && hit.collider.TryGetComponent(out Grabbable g))
            {
                held = g;
                held.GetComponent<Collider>().enabled = false;
                if (Keyboard.current.leftShiftKey.isPressed) Gather(g);
            }
            return;
        }

        held.transform.position = hit.point + Vector3.up * lift;
        foreach (var f in followers) f.t.position = held.transform.position + f.offset;
        if (click) Drop(hit.point);
    }

    void OnGUI()
    {
        GUI.DrawTexture(new Rect(pointer.x - 4, Screen.height - pointer.y - 4, 8, 8),
                        Texture2D.whiteTexture);
    }

    void TurnStack()
    {
        Quaternion turn = Quaternion.Euler(0, 90, 0);
        held.transform.rotation = turn * held.transform.rotation;
        for (int i = 0; i < followers.Count; i++)
        {
            followers[i].t.rotation = turn * followers[i].t.rotation;
            followers[i] = (followers[i].t, turn * followers[i].offset);
        }
    }

    void Gather(Grabbable leader)
    {
        if (!leader.TryGetComponent(out FoodState first)) return;
        var queue = new Queue<FoodState>();
        queue.Enqueue(first);

        while (queue.Count > 0)
        {
            Bounds b = queue.Dequeue().GetComponent<Renderer>().bounds;
            b.Expand(0.05f);
            foreach (var other in FoodState.All)
            {
                var col = other.GetComponent<Collider>();
                if (!col.enabled || other.data != first.data ||
                    !b.Intersects(other.GetComponent<Renderer>().bounds)) continue;

                col.enabled = false;
                followers.Add((other.transform, other.transform.position - leader.transform.position));
                queue.Enqueue(other);
            }
        }
    }

    void Drop(Vector3 point)
    {
        bool single = followers.Count == 0;
        var all = new List<(Transform t, Vector3 offset)>(followers) { (held.transform, Vector3.zero) };
        all.Sort((a, b) => a.t.position.y.CompareTo(b.t.position.y)); // πρώτα τα χαμηλά

        foreach (var item in all)
        {
            if (single) Straighten(item.t);
            Rest(item.t, point + item.offset);
        }

        followers.Clear();
        held = null;
    }

    void Straighten(Transform t)
    {
        Vector3 e = t.eulerAngles;
        t.rotation = Quaternion.Euler(Mathf.Round(e.x / 90) * 90,
                                      Mathf.Round(e.y / 90) * 90,
                                      Mathf.Round(e.z / 90) * 90);
    }

    void Rest(Transform t, Vector3 target)
    {
        Renderer rend = t.GetComponent<Renderer>();
        Vector3 half = rend.bounds.extents;
        float bottom = t.position.y - rend.bounds.min.y;

        Vector3 from = new Vector3(target.x, 2f, target.z);
        Vector3 box = new Vector3(half.x * 0.98f, 0.001f, half.z * 0.98f);
        float ground = Physics.BoxCast(from, box, Vector3.down, out RaycastHit hit,
                                       Quaternion.identity, 5f)
            ? hit.point.y : 0.05f;

        t.position = new Vector3(target.x, ground + bottom, target.z);
        t.GetComponent<Collider>().enabled = true;
        Physics.SyncTransforms(); // για να το δει το επόμενο κομμάτι
    }
}