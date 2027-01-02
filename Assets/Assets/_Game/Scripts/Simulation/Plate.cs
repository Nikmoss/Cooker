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
    readonly List<Order> tickets = new();
    ServiceSession service;
    static ServiceSession pendingNext;
    static string pendingScene;
    float arrivalUntil;
    float arrivalDuration;
    bool enterHeld = true;
    bool transitioning;
    string notice = "";
    CustomerPresentation presentation;
    const float ContactTolerance = 0.025f;

    public ServiceSession Session => service;
    public Order ActiveOrder => service == null ? (CookerGameFlow.IsFreeCooking ? null : order) : tickets[service.OrderIndex];
    public CustomerPresentation Presentation => presentation;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ClearContinuation()
    {
        pendingNext = null;
        pendingScene = null;
    }

    void Awake()
    {
        ServiceSession.PresentedSession = null;
        presentation=new CustomerPresentation();
        // Sandbox owns no pending ticket, no score and no customer portrait.
        if (CookerGameFlow.IsFreeCooking)
        {
            ClearContinuation();
            return;
        }
        if(CookerGameFlow.IsTasteChallenge)
        {
            foreach(string path in new[] {"CookerArt/TasteOrders/SpicySteak","CookerArt/TasteOrders/SweetSourFries"})
            {
                var challenge=Resources.Load<Order>(path);
                if(challenge)tickets.Add(challenge);
                else Debug.LogError("Missing authored taste challenge: "+path);
            }
        }
        else
        {
            if (order != null) tickets.Add(order);
            if (followingOrders != null) tickets.AddRange(followingOrders.Where(o => o != null));
        }
        if (tickets.Count == 0) return;

        if (pendingNext != null && pendingScene == gameObject.scene.name &&
            pendingNext.OrderCount == tickets.Count)
            service = pendingNext;
        else
            service = new ServiceSession(tickets.Count, enableCampaign: !CookerGameFlow.IsTasteChallenge);

        // The carried ServiceSession retains the story on clean-station reloads.
        var active = ActiveOrder;
        service.BeginCampaignTicket(active.customerName,
            string.IsNullOrWhiteSpace(active.dishName) ? active.request : active.dishName);

        ClearContinuation();
        ServiceSession.PresentedSession = service;
        arrivalDuration = service.CampaignArrival?.IsReveal == true ? 7f : 3f;
        arrivalUntil = Time.unscaledTime + arrivalDuration;
    }

    void Update()
    {
        if (transitioning) return;
        // Handle the native Input System click explicitly; IMGUI button
        // handling is also retained for editor / event-system compatibility.
        var mouse=Mouse.current;
        if (Cursor.lockState!=CursorLockMode.Locked && mouse!=null &&
            mouse.leftButton.wasPressedThisFrame && CustomerPresentation.HitMainMenuButton(mouse.position.ReadValue()))
        {
            GoToMenu();
            return;
        }
        if (service == null) return;

        var keyboard = Keyboard.current;
        bool pressed = keyboard != null && (keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed);
        bool edge = pressed && !enterHeld;
        enterHeld = pressed;
        if (service.Phase == ServicePhase.Arriving)
        {
            if (Time.unscaledTime >= arrivalUntil || (edge && !keyboard.backspaceKey.isPressed))
                service.Arrive();
            return; // Accepting an order must never submit a plate in the same frame.
        }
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
        if(FoodState.All.Any(f=>FoodDropPhysics.Moving(f)&&WithinPlateFootprint(f)))
        { notice="Let the ingredients settle before serving."; return false; }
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
        // Finished is rendered directly from the actual service.Results.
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

    bool WithinPlateFootprint(FoodState f)
    {
        if(!f)return false;
        Vector3 d=f.transform.position-transform.position;
        return new Vector2(d.x,d.z).magnitude<transform.lossyScale.x*.5f;
    }

    bool OnPlate(FoodState f)
    {
        if (f == null || !f.edible) return false;
        return SupportedByPlate(f, new HashSet<FoodState>());
    }

    bool SupportedByPlate(FoodState f, HashSet<FoodState> visited)
    {
        if (f == null || !f.GetComponent<Collider>().enabled || !visited.Add(f)) return false;

        if (!WithinPlateFootprint(f)) return false;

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

    void OnGUI()
    {
        if (presentation == null) return;
        bool returnToMenu = CookerGameFlow.IsFreeCooking
            ? presentation.DrawFree()
            : service != null && presentation.DrawService(service,ActiveOrder,
                Mathf.Clamp01(1f-(arrivalUntil-Time.unscaledTime)/arrivalDuration),notice,tickets);
        if (returnToMenu) GoToMenu();
    }

    void GoToMenu()
    {
        if(transitioning)return;
        transitioning=true;
        ClearContinuation();
        CookerGameFlow.ReturnToMenu();
    }

    void OnDestroy()
    {
        if (ReferenceEquals(ServiceSession.PresentedSession, service))
            ServiceSession.PresentedSession = null;
        presentation?.Dispose();
    }
}
