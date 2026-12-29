using UnityEngine;
using UnityEngine.InputSystem;

public class GrabController : MonoBehaviour
{
    [SerializeField] float lift = 0.2f;
    [SerializeField] float rotateSpeed = 0.4f;
    [SerializeField] float pointerSpeed = 1f;
    Grabbable held;
    Vector2 pointer;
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

            if (mouse.rightButton.isPressed)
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
            }
            return;
        }

        held.transform.position = hit.point + Vector3.up * lift;
        if (click) Drop(hit.point);
    }

    void OnGUI()
    {
        GUI.DrawTexture(new Rect(pointer.x - 4, Screen.height - pointer.y - 4, 8, 8),
                        Texture2D.whiteTexture);
    }

    void Drop(Vector3 point)
    {
        Transform t = held.transform;
        Vector3 best = Vector3.down;
        float score = -2f;
        foreach (var axis in new[] { t.right, -t.right, t.up, -t.up, t.forward, -t.forward })
        {
            float s = Vector3.Dot(axis, Vector3.down);
            if (s > score) { score = s; best = axis; }
        }
        t.rotation = Quaternion.FromToRotation(best, Vector3.down) * t.rotation;

        float bottom = t.position.y - held.GetComponent<Renderer>().bounds.min.y;
        t.position = new Vector3(point.x, point.y + bottom, point.z);
        held.GetComponent<Collider>().enabled = true;
        held = null;
    }
}