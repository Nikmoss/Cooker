using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class Plate : MonoBehaviour
{
    // First ticket retains the original scene reference.
    public Order order;
    [SerializeField] Order[] followingOrders;
    [SerializeField] bool teachFirstTicket = true;
    readonly List<Order> tickets = new();
    ServiceSession service;
    static ServiceSession pendingNext;
    static string pendingScene;
    float arrivalUntil;
    bool enterHeld = true;
    bool transitioning;
    string notice = "";
    string summary = "";
    const float ContactTolerance = 0.025f;

    public ServiceSession Session => service;
    public Order ActiveOrder => service == null ? order : tickets[service.OrderIndex];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ClearContinuation()
    {
        pendingNext = null;
        pendingScene = null;
    }

    void Awake()
    {
        if (order != null) tickets.Add(order);
        if (followingOrders != null) tickets.AddRange(followingOrders.Where(o => o != null));
        if (tickets.Count == 0) return;

        if (pendingNext != null && pendingScene == gameObject.scene.name &&
            pendingNext.OrderCount == tickets.Count)
            service = pendingNext;
        else
            service = new ServiceSession(tickets.Count);

        ClearContinuation();
        arrivalUntil = Time.unscaledTime + 1.5f;
        if (teachFirstTicket && service.OrderIndex == 0)
        {
            var coach = GetComponent<KitchenTutorial>();
            if (!coach) coach = gameObject.AddComponent<KitchenTutorial>();
            coach.Initialize(this);
        }
    }

    void Update()
    {
        if (service == null || transitioning) return;
        if (service.Phase == ServicePhase.Arriving && Time.unscaledTime >= arrivalUntil)
            service.Arrive();

        var keyboard = Keyboard.current;
        bool pressed = keyboard != null && (keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed);
        bool edge = pressed && !enterHeld;
        enterHeld = pressed;
        if (!edge || (keyboard != null && keyboard.backspaceKey.isPressed)) return;

        switch (service.Phase)
        {
            case ServicePhase.Cooking:
                Serve();
                break;
            case ServicePhase.Judged:
                NextCustomer();
                break;
            case ServicePhase.Finished:
                ReloadKitchen(false);
                break;
        }
    }

    public bool Serve()
    {
        if (service == null || service.Phase != ServicePhase.Cooking || transitioning) return false;
        Physics.SyncTransforms();
        var plated = FoodState.All.Where(OnPlate).ToList();
        var result = PlateJudge.Evaluate(ActiveOrder, plated);
        if (!service.Submit(result))
        {
            notice = result.Feedback;
            return false;
        }
        notice = "";
        return true;
    }

    public void NextCustomer()
    {
        if (service == null || service.Phase != ServicePhase.Judged || transitioning) return;
        if (service.Advance())
        {
            // Each customer starts at a clean station. Carry only the score
            // and index into the next scene, never old ingredients or cookware.
            ReloadKitchen(true);
        }
        else
        {
            summary = string.Join("\n", service.Results.Select((r, i) =>
                $"{i + 1}. {r.Dish}: {r.Score}/100"));
        }
    }

    void ReloadKitchen(bool continueShift)
    {
        transitioning = true;
        ClearContinuation();
        if (continueShift)
        {
            pendingNext = service;
            pendingScene = gameObject.scene.name;
        }
        SceneManager.LoadScene(gameObject.scene.name);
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
        visited.Remove(f);
        return false;
    }

    GUIStyle titleStyle, bodyStyle, detailStyle;
    void OnGUI()
    {
        if (service == null) return;
        var current = ActiveOrder;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, wordWrap = true };
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            detailStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        }

        // Scale the HUD down only on small Game views, keeping the ticket
        // clear of the pan readouts and the central workstation.
        float scale = Mathf.Min(1f, Screen.width / 1100f);
        var previousMatrix = GUI.matrix;
        int previousDepth = GUI.depth;
        GUI.depth = -10;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float w = Screen.width / scale;
        float h = Screen.height / scale;
        float x = w - 338;
        GUI.Box(new Rect(x, 58, 328, 166), "");
        GUI.Label(new Rect(x+12, 65, 304, 21),
            $"SERVICE   {service.OrderIndex + 1}/{service.OrderCount}    |    Average {service.AverageScore}/100", detailStyle);
        if (service.Phase == ServicePhase.Arriving)
        {
            GUI.Label(new Rect(x+12, 88, 304, 40), "A customer is arriving...", titleStyle);
            GUI.Label(new Rect(x+12, 135, 304, 58), "Your station is ready.", bodyStyle);
        }
        else
        {
            string customer = string.IsNullOrEmpty(current.customerName) ? "Customer" : current.customerName;
            GUI.Label(new Rect(x+12, 88, 304, 30), $"{customer.ToUpperInvariant()} • ORDER #{service.OrderIndex + 1}", detailStyle);
            GUI.Label(new Rect(x+12, 108, 304, 34), current.dishName, titleStyle);
            GUI.Label(new Rect(x+12, 145, 304, 56), current.request, bodyStyle);
            GUI.Label(new Rect(x+12, 200, 304, 22), "ENTER  Serve plate  |  BACKSPACE  Restart", detailStyle);
        }

        if (service.Phase == ServicePhase.Cooking && notice.Length > 0)
        {
            GUI.Box(new Rect(x, 232, 328, 50), "");
            GUI.Label(new Rect(x+10, 238, 308, 42), notice, bodyStyle);
        }
        if (service.Phase == ServicePhase.Judged || service.Phase == ServicePhase.Finished)
        {
            float panelW = Mathf.Min(560, w - 24);
            float panelH = Mathf.Min(395, h - 24);
            float px = (w-panelW)*.5f, py=(h-panelH)*.5f;
            // Opaque panel keeps judgement legible even over a bright plate.
            var oldColor = GUI.color;
            GUI.color = new Color(.07f,.09f,.10f,.97f);
            GUI.DrawTexture(new Rect(px,py,panelW,panelH), Texture2D.whiteTexture);
            GUI.color = oldColor;
            if (service.Phase == ServicePhase.Judged)
            {
                var result = service.LastResult;
                GUI.Label(new Rect(px+18,py+12,panelW-36,30),
                    $"ORDER SERVED  |  {result.Score}/100", titleStyle);
                GUI.Label(new Rect(px+18,py+45,panelW-36,34), result.Reaction, bodyStyle);
                GUI.Label(new Rect(px+18,py+83,panelW-36,panelH-130), result.Feedback, detailStyle);
                GUI.Label(new Rect(px+18,py+panelH-36,panelW-36,26),
                    service.OrderIndex+1 == service.OrderCount ? "ENTER  View shift results" : "ENTER  Next customer • fresh station", bodyStyle);
            }
            else
            {
                GUI.Label(new Rect(px+18,py+15,panelW-36,40), $"SHIFT COMPLETE   {service.AverageScore}/100", titleStyle);
                GUI.Label(new Rect(px+18,py+70,panelW-36,panelH-130), summary, bodyStyle);
                GUI.Label(new Rect(px+18,py+panelH-40,panelW-36,28), "ENTER  Start a new shift", bodyStyle);
            }
        }
        GUI.matrix = previousMatrix;
        GUI.depth = previousDepth;
    }
}
