using System.Collections.Generic;
using System.Linq;
using Cooker.Demo;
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
    bool retryHeld=true,tasteHeld=true;
    float noticeUntil;
    public DemoTutorialCoach Tutorial {get;private set;}
    bool transitioning;
    string notice = "";
    CustomerPresentation presentation;
    const float ContactTolerance = 0.025f;

    public ServiceSession Session => service;
    public DemoSession Demo=>CookerGameFlow.Demo;
    public string DemoNotice=>notice;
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
        if(Demo!=null)
        {
            DemoKitchenGate.Apply();
            foreach(string path in new[] {"CookerArt/DemoOrders/IntroSteak","CookerArt/TasteOrders/SpicySteak","CookerArt/TasteOrders/SweetSourFries"})
            {
                var demoOrder=Resources.Load<Order>(path);
                if(demoOrder)tickets.Add(demoOrder);
                else Debug.LogError("Missing authored demo order: "+path);
            }
            if(tickets.Count!=Demo.StageCount)return;
        }
        else if(CookerGameFlow.IsTasteChallenge)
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
            service = Demo!=null?RestoreDemoService():new ServiceSession(tickets.Count, enableCampaign: !CookerGameFlow.IsTasteChallenge);
        if(Demo!=null&&service.OrderIndex!=Demo.StageIndex)service=RestoreDemoService();

        // The carried ServiceSession retains the story on clean-station reloads.
        var active = ActiveOrder;
        service.BeginCampaignTicket(active.customerName,
            string.IsNullOrWhiteSpace(active.dishName) ? active.request : active.dishName);

        ClearContinuation();
        ServiceSession.PresentedSession = service;
        arrivalDuration = Demo!=null ? (Demo.StageIndex==0?4f:5f) : service.CampaignArrival?.IsReveal == true ? 7f : 3f;
        arrivalUntil = Time.unscaledTime + arrivalDuration;
        if(Demo!=null){Tutorial=gameObject.AddComponent<DemoTutorialCoach>();Tutorial.Initialize(this);}
    }

    void Start()
    {
        if(Demo!=null&&CookerGameFlow.DemoUnlockCuePending)
        {
            CookerGameFlow.DemoUnlockCuePending=false;
            KitchenSfx.PlayUi(KitchenSound.ServeTap,.26f);
        }
    }

    ServiceSession RestoreDemoService()
    {
        var restored=new ServiceSession(tickets.Count,false);
        // Fallback for an unexpected reload: rebuild solely from finalized
        // immutable actual results, never from synthetic score or taste.
        foreach(var prior in Demo.CompletedResults)
        {
            restored.Arrive();
            var ticket=tickets[restored.OrderIndex];
            restored.Submit(new PlateResult(ticket.dishName,prior.Score,prior.Feedback,prior.HasFood,prior.Evidence,prior.Taste));
            restored.Advance();
        }
        if(Demo.Phase!=DemoPhase.Arriving&&Demo.Phase!=DemoPhase.Complete)
            Demo.TryRetry(false,out _);
        return restored;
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
        bool retry=keyboard!=null&&keyboard.rKey.isPressed;
        bool retryEdge=retry&&!retryHeld;retryHeld=retry;
        bool taste=keyboard!=null&&keyboard.tKey.isPressed;
        bool tasteEdge=taste&&!tasteHeld;tasteHeld=taste;
        if(Demo!=null)
        {
            if(retryEdge&&service.Phase==ServicePhase.Judged){RetryDemo();return;}
            if(tasteEdge&&service.Phase==ServicePhase.Cooking){PreviewDemoTaste();return;}
            if(!string.IsNullOrEmpty(notice)&&Time.unscaledTime>=noticeUntil&&service.Phase==ServicePhase.Cooking)notice="";
        }
        if (service.Phase == ServicePhase.Arriving)
        {
            if (Time.unscaledTime >= arrivalUntil || (edge && !keyboard.backspaceKey.isPressed))
            {
                if(Demo==null||Demo.BeginCooking())service.Arrive();
            }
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
                if(Demo!=null)RestartDemo();else ReloadKitchen(false);
                break;
        }
    }

    public bool Serve()
    {
        if (service == null || service.Phase != ServicePhase.Cooking || transitioning) return false;
        if(Demo!=null&&DemoKitchenGate.TransitionBlocked)
        {DemoTell("Put down your tools and let food settle before serving.");return false;}
        if(FoodState.All.Any(f=>FoodDropPhysics.Moving(f)&&WithinPlateFootprint(f)))
        { notice="Let the ingredients settle before serving."; return false; }
        Physics.SyncTransforms();
        var plated = FoodState.All.Where(OnPlate).ToList();
        var result = PlateJudge.Evaluate(ActiveOrder, plated);
        if(Demo!=null&&!Demo.Submit(new DemoServeResult(Demo.Stage.OrderKey,result.HasFood,result.Score,result.Feedback,result.Taste,result.Evidence)))
        { DemoTell(result.HasFood?"This ticket still needs a valid tasting result.":result.Feedback);return false; }
        if (!service.Submit(result))
        {
            notice = result.Feedback;
            return false;
        }
        notice = "";
        if(Tutorial)Tutorial.MarkServed();
        return true;
    }

    public void NextCustomer()
    {
        if (service == null || service.Phase != ServicePhase.Judged || transitioning) return;
        if(Demo!=null)
        {
            if(!Demo.TryAdvance(DemoKitchenGate.TransitionBlocked,out var transition))
            {DemoTell("Put down your tools and let food settle before continuing.");return;}
            bool next=service.Advance();
            if(transition.Kind==DemoTransitionKind.ReloadStage&&next)
            {
                CookerGameFlow.DemoUnlockCuePending=transition.NewlyUnlocked!=DemoUnlock.None;
                ReloadKitchen(true);
            }
            return;
        }
        if (service.Advance())
        {
            // Each customer starts at a clean station. Carry only the score
            // and index into the next scene, never old ingredients or cookware.
            ReloadKitchen(true);
        }
        // Finished is rendered directly from the actual service.Results.
    }

    void DemoTell(string message){notice=message;noticeUntil=Time.unscaledTime+5f;}

    public bool RetryDemo()
    {
        if(transitioning||Demo==null||service==null)return false;
        if(!Demo.TryRetry(DemoKitchenGate.TransitionBlocked,out _))
        {DemoTell("Put down your tools and let food settle before retrying.");return false;}
        if(!service.RetryDemoCurrent())return false;
        ReloadKitchen(true);return true;
    }

    public bool RestartDemo()
    {
        if(transitioning||Demo==null)return false;
        if(!Demo.TryRestart(DemoKitchenGate.TransitionBlocked,out _))
        {DemoTell("Put down your tools and let food settle before restarting.");return false;}
        CookerGameFlow.DemoUnlockCuePending=false;
        ReloadKitchen(false);return true;
    }

    public bool PreviewDemoTaste()
    {
        if(Demo==null||service==null||service.Phase!=ServicePhase.Cooking||!ActiveOrder.HasTasteBrief)return false;
        Physics.SyncTransforms();
        var plated=FoodState.All.Where(OnPlate).ToList();
        if(plated.Count==0){DemoTell("Put the cooked food on the plate before tasting.");return false;}
        // Don't encourage tasting raw meat or missing required dishes. The
        // preview uses real plate portions but cannot change a score or order.
        foreach(var r in ActiveOrder.items)
            if(!plated.Any(f=>f.data==r.ingredient)||plated.Any(f=>f.data==r.ingredient&&f.DonenessCore<r.minCore))
            {DemoTell("Finish cooking the requested food before tasting.");return false;}
        if(!ActiveOrder.TryTasteTargets(out var targets))return false;
        var assessment=TasteModel.Assess(TastePlateSnapshot.Capture(plated),targets);
        if(!assessment.HasFood)return false;
        DemoTell("Taste: "+string.Join(" · ",assessment.Results.Select(TasteModel.Describe)));
        if(Tutorial)Tutorial.MarkTasted();
        return true;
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

    public bool SupportsFood(FoodState f)=>SupportedByPlate(f,new HashSet<FoodState>());

    bool OnPlate(FoodState f)
    {
        if (f == null || !f.edible) return false;
        return SupportsFood(f);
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
        if(Demo!=null&&DemoKitchenGate.TransitionBlocked)
        {DemoTell("Put down your tools and let food settle before leaving.");return;}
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
