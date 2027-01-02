using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class GrabController : MonoBehaviour
{
    [SerializeField] float lift = 0.2f;
    [SerializeField] float rotateSpeed = 0.4f;
    [SerializeField] float pointerSpeed = 1f;
    const float DefaultSensitivity=2.2f, MinSensitivity=.65f, MaxSensitivity=4f;
    static float sessionSensitivity=DefaultSensitivity;
    public float CursorSensitivity=>sessionSensitivity;
    [SerializeField, Min(0)] float gatherGap = 0.025f;

    Grabbable held;
    Vector2 pointer;
    float dragPlaneY;
    Vector3 pickupOffset;
    bool leftHeld = true, rightHeld = true, qHeld = true, eHeld = true, fHeld = true;
    bool slowerHeld=true,fasterHeld=true,spaceHeld=true;
    float basketTipUntil;
    Quaternion basketUpright;
    string basketStatus="";
    float basketStatusUntil;
    readonly List<(Transform t, Vector3 offset)> followers = new();
    readonly List<(Transform t, Vector3 offset)> ordered = new();
    // Real pieces resting in a held bowl travel with the vessel, not as a
    // homogenized ingredient or a second mass ledger.
    readonly List<(FoodState food,Vector3 offset,Quaternion rotation)> vesselCargo=new();
    public int VesselCargoCount=>vesselCargo.Count;
    readonly List<Placement> placements = new();
    readonly List<LineRenderer> markers = new();
    Material validMarker, invalidMarker;
    Camera cam;
    FoodDropPhysics dropPhysics;
    bool canDrop;
    int screenWidth, screenHeight;

    struct Placement
    {
        public Transform t;
        public Vector3 position, center, half;
        public Quaternion rotation;
        public float ground;
        public bool valid;
    }

    static readonly Vector3[] Axes =
        { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };

    public Vector2 Pointer => pointer;
    public bool Holding => held != null;
    public int HeldCount => held == null ? 0 : followers.Count + 1;
    public Grabbable HeldItem => held;
    public bool HoldsSingle(Grabbable item) => item && held == item && followers.Count == 0;
    public int PreviewCount => placements.Count;
    public bool CanDrop => Holding && canDrop;
    public bool InputActive => (Cursor.lockState == CursorLockMode.Locked || Application.isBatchMode) && (!CookerGameFlow.IsDemo || ServiceSession.KitchenHudVisible);

    public bool TryGetPreviewPosition(int index, out Vector3 position)
    {
        if (index >= 0 && index < placements.Count)
        {
            position = placements[index].position;
            return placements[index].valid;
        }
        position = Vector3.zero;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSensitivity()=>sessionSensitivity=DefaultSensitivity;

    void Awake()=>dropPhysics=gameObject.AddComponent<FoodDropPhysics>();

    void Start()
    {
        cam = Camera.main;
        screenWidth = Mathf.Max(1, Screen.width);
        screenHeight = Mathf.Max(1, Screen.height);
        pointer = new Vector2(screenWidth, screenHeight) * 0.5f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    static bool Edge(bool pressed, ref bool heldLatch)
    {
        bool edge = pressed && !heldLatch;
        heldLatch = pressed;
        return edge;
    }

    void Update()
    {
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (mouse == null) return;
        bool click = Edge(mouse.leftButton.isPressed, ref leftHeld);
        bool turnStack = Edge(mouse.rightButton.isPressed, ref rightHeld);
        bool q = Edge(keyboard != null && keyboard.qKey.isPressed, ref qHeld);
        bool e = Edge(keyboard != null && keyboard.eKey.isPressed, ref eHeld);
        bool flip = Edge(keyboard != null && keyboard.fKey.isPressed, ref fHeld);
        bool space=Edge(keyboard!=null&&keyboard.spaceKey.isPressed,ref spaceHeld);

        // Escape opens the cursor so the service overlay can offer a
        // main-menu button. A menu click must not become a pickup/relock.
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            HideMarkers();
            return;
        }
        bool overMenu=Cursor.lockState!=CursorLockMode.Locked &&
            CustomerPresentation.HitMainMenuButton(mouse.position.ReadValue());
        if (click && overMenu){HideMarkers();return;}
        // A re-lock click only recaptures input. It never picks up or drops food.
        if (!InputActive)
        {
            HideMarkers();
            if (click && !overMenu)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            return;
        }

        if (!cam) cam = Camera.main;
        if (!cam) return;
        if (screenWidth != Screen.width || screenHeight != Screen.height)
        {
            pointer.x *= Screen.width / (float)screenWidth;
            pointer.y *= Screen.height / (float)screenHeight;
            screenWidth = Mathf.Max(1, Screen.width);
            screenHeight = Mathf.Max(1, Screen.height);
        }
        // Change only gameplay pointer speed, not knife preview, camera,
        // physical rotation, or menus. Retain the setting across kitchen resets.
        bool slower=Edge(keyboard!=null&&(keyboard.minusKey.isPressed||keyboard.numpadMinusKey.isPressed),ref slowerHeld);
        bool faster=Edge(keyboard!=null&&(keyboard.equalsKey.isPressed||keyboard.numpadPlusKey.isPressed),ref fasterHeld);
        if(slower)sessionSensitivity=Mathf.Max(MinSensitivity,sessionSensitivity-.25f);
        if(faster)sessionSensitivity=Mathf.Min(MaxSensitivity,sessionSensitivity+.25f);
        Vector2 delta = mouse.delta.ReadValue();

        bool basketHeld=Holding&&held.GetComponent<FryerBasket>();
        bool freeRotate = Holding && !basketHeld && followers.Count == 0 && mouse.rightButton.isPressed;
        if (!freeRotate)
        {
            // Resolution-independent sensitivity; avoid placing the virtual
            // pointer one pixel outside the usable view.
            pointer += delta * pointerSpeed * sessionSensitivity * (screenHeight / 1080f);
            pointer.x = Mathf.Clamp(pointer.x, 0, screenWidth - 1);
            pointer.y = Mathf.Clamp(pointer.y, 0, screenHeight - 1);
        }
        Ray ray = cam.ScreenPointToRay(pointer);

        if (!Holding)
        {
            if(click&&Physics.Raycast(ray,out RaycastHit hit))
            {
                bool group=keyboard!=null&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed);
                if(hit.collider.GetComponentInParent<Grabbable>() is Grabbable item)TryPickup(item,group);
                else if(hit.collider.GetComponentInParent<KitchenOven>() is KitchenOven oven&&oven.IsDoorHandle(hit.collider))
                    oven.TryToggleDoor();
                else if(hit.collider.GetComponentInParent<OvenTray>() is OvenTray tray)
                {
                    var set=tray.TryLiftSetPortion(hit.point);
                    if(set)TryPickup(set.GetComponent<Grabbable>(),false);
                }
                else if(hit.collider.TryGetComponent(out Pan pan)&&pan.TryGetComponent(out PanMixture content))
                {
                    var set=content.TryLiftSetPortion(hit.point);
                    if(set)TryPickup(set.GetComponent<Grabbable>(),false);
                }
            }
            return;
        }

        float scroll = mouse.scroll.ReadValue().y;
        if (scroll != 0)
            lift = Mathf.Clamp(lift + Mathf.Sign(scroll) * .03f, .05f, .6f);

        if (followers.Count > 0 && turnStack) TurnStack();
        if (q&&!basketHeld) TurnHeld(-90f);
        if (e&&!basketHeld) TurnHeld(90f);
        if (flip && !basketHeld && followers.Count == 0)
            held.transform.rotation = Quaternion.AngleAxis(180f, Vector3.right) *
                                      NearestOrthogonal(held.transform.rotation);
        if (freeRotate && delta.sqrMagnitude > 0)
        {
            Transform h = held.transform;
            // Rotate the root around its existing pivot, so rotation does not
            // move the drag anchor on the counter.
            h.rotation = Quaternion.AngleAxis(-delta.x * rotateSpeed, cam.transform.up) * h.rotation;
            h.rotation = Quaternion.AngleAxis(delta.y * rotateSpeed, cam.transform.right) * h.rotation;
        }

        if (!PointOnPlane(ray, dragPlaneY, out Vector3 point))
        {
            canDrop = false;
            HideMarkers();
            return;
        }
        point += pickupOffset;
        point=SnapMixerTarget(point);
        if(basketHeld)
        {
            // Tip only during a deliberate unload; manually flipping a full
            // basket must not move its hidden cargo through the counter.
            if(Time.unscaledTime>=basketTipUntil)held.transform.rotation=Quaternion.identity;
            if(held.GetComponent<FryerBasket>().TryDock(point,out Vector3 dock))point=dock;
        }
        BuildPlan(point);
        MoveHeldAbovePlan(point);
        if(basketHeld&&space)TryTipBasket();
        if(basketHeld&&Time.unscaledTime<basketTipUntil)
        {
            HideMarkers();return;
        }
        ShowMarkers();
        if (click && canDrop && !freeRotate) CommitPlacement(true);
        else if(click&&basketHeld&&!canDrop)
            BasketTell(held.GetComponent<FryerBasket>().WithinDock(point)?
                "Fryer blocked - keep holding":"Basket can only lower into its fryer");
    }

    // Same pickup path used by the mouse and the playtest harness.
    public bool TryPickup(Grabbable item, bool group)
    {
        if (held || !item) return false;
        if(item.TryGetComponent(out FoodState enclosed)&&KitchenOven.BlocksPickup(enclosed))return false;
        if (item.TryGetComponent(out EggState egg) && !egg.CanPickup) return false;
        Collider col = item.GetComponent<Collider>();
        Renderer rend = item.GetComponent<Renderer>();
        if (!col || !col.enabled || !rend) return false;
        var basket=item.GetComponent<FryerBasket>();
        if(basket)
        {
            // Do not catch a baton mid-flight, which would otherwise preserve
            // a floating pose in the basket. Normal cooking is much longer.
            foreach(var food in FoodState.All)
            {
                if(basket.LooseFoodBlocksLift(food))
                {BasketTell("Clear loose food from fryer before lifting");return false;}
                if(basket.Contains(food)&&FoodDropPhysics.Moving(food))
                {BasketTell("Wait for basket contents to settle");return false;}
            }
        }
        held = item;
        followers.Clear();
        placements.Clear();
        canDrop = false;
        dragPlaneY = rend.bounds.min.y;
        pickupOffset = Vector3.zero;
        if (!cam) cam = Camera.main;
        if (cam && PointOnPlane(cam.ScreenPointToRay(pointer), dragPlaneY, out Vector3 p))
        {
            pickupOffset = item.transform.position - p;
            pickupOffset.y = 0;
        }
        dropPhysics?.RememberSupport(item.transform);
        dropPhysics?.Take(item.transform);
        CaptureVesselCargo(item,col);
        if(basket)
        {
            pickupOffset=Vector3.zero;
            basket.SetHeld(true);
            basketTipUntil=0;
        }
        col.enabled = false;
        if (group&&DemoKitchenGate.Allows(Cooker.Demo.DemoUnlock.PotatoSupply)) Gather(item);
        Physics.SyncTransforms();
        dropPhysics?.WakeStack();
        return true;
    }

    static bool PointOnPlane(Ray ray, float height, out Vector3 point)
    {
        var plane = new Plane(Vector3.up, new Vector3(0, height, 0));
        if (plane.Raycast(ray, out float distance))
        {
            point = ray.GetPoint(distance);
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    void Gather(Grabbable leader)
    {
        if (!leader.TryGetComponent(out FoodState first) || first.GetComponent<EggState>()) return;
        var queue = new Queue<FoodState>();
        queue.Enqueue(first);
        while (queue.Count > 0)
        {
            Bounds b = queue.Dequeue().GetComponent<Renderer>().bounds;
            b.Expand(gatherGap * 2f);
            foreach (var other in FoodState.All)
            {
                if (!other || other.data != first.data || other.GetComponent<EggState>()) continue;
                var col = other.GetComponent<Collider>();
                var rend = other.GetComponent<Renderer>();
                if (!col || !col.enabled || !rend || !b.Intersects(rend.bounds)) continue;
                dropPhysics?.RememberSupport(other.transform);
                dropPhysics?.Take(other.transform);
                col.enabled = false;
                followers.Add((other.transform, other.transform.position - leader.transform.position));
                queue.Enqueue(other);
            }
        }
    }

    void TurnStack() => TurnHeld(90f);

    void TurnHeld(float degrees)
    {
        Quaternion turn = Quaternion.AngleAxis(degrees, Vector3.up);
        held.transform.rotation = turn * NearestOrthogonal(held.transform.rotation);
        for (int i = 0; i < followers.Count; i++)
        {
            followers[i].t.rotation = turn * NearestOrthogonal(followers[i].t.rotation);
            followers[i] = (followers[i].t, turn * followers[i].offset);
        }
    }

    // Euler-angle rounding is not equivalent to the closest cube orientation.
    // Choose among the 24 orthogonal orientations instead.
    public static Quaternion NearestOrthogonal(Quaternion rotation)
    {
        Quaternion best = Quaternion.identity;
        float score = -1;
        foreach (Vector3 forward in Axes)
        foreach (Vector3 up in Axes)
        {
            if (Mathf.Abs(Vector3.Dot(forward, up)) > .1f) continue;
            Quaternion candidate = Quaternion.LookRotation(forward, up);
            float similarity = Mathf.Abs(Quaternion.Dot(candidate, rotation));
            if (similarity > score)
            {
                score = similarity;
                best = candidate;
            }
        }
        return best;
    }

    void BuildPlan(Vector3 target)
    {
        placements.Clear();
        ordered.Clear();
        if (!Holding) { canDrop = false; return; }
        ordered.Add((held.transform, Vector3.zero));
        ordered.AddRange(followers);
        // Stable low-to-high order. When heights match, sort by footprint
        // position rather than creation order.
        ordered.Sort((a, b) =>
        {
            int order = a.offset.y.CompareTo(b.offset.y);
            if (order != 0) return order;
            order = a.offset.x.CompareTo(b.offset.x);
            if (order != 0) return order;
            order = a.offset.z.CompareTo(b.offset.z);
            return order != 0 ? order : a.t.GetInstanceID().CompareTo(b.t.GetInstanceID());
        });

        Physics.SyncTransforms();
        canDrop = true;
        if(held.TryGetComponent(out FryerBasket basket))
        {
            if(basket.TryDock(target,out Vector3 dock))
            {
                placements.Add(new Placement{t=held.transform,position=dock,center=dock,
                    half=new Vector3(basket.Radius,.0015f,basket.Radius),rotation=Quaternion.identity,
                    valid=true,ground=dock.y});return;
            }
            // Outside the original dock a generic support is only a hover
            // reference: keep the basket lifted and red, never park it.
            // SPACE tipping uses the independent real plate path.
            Placement hover=PlanSingle(held.transform,target,Quaternion.identity,null);
            hover.valid=false;
            canDrop=false;placements.Add(hover);return;
        }
        foreach (var item in ordered)
        {
            Placement p = PlanSingle(item.t, target + item.offset, NearestOrthogonal(item.t.rotation), placements);
            placements.Add(p);
            canDrop &= p.valid;
        }
    }

    static Vector3 Abs(Vector3 v) =>
        new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    Placement PlanSingle(Transform t, Vector3 target, Quaternion rotation, List<Placement> prior)
    {
        // Root mesh is the unchanged simulation proxy. Compute the footprint
        // at the exact snapped orientation without temporarily moving it.
        Renderer rend = t.GetComponent<Renderer>();
        Bounds local = rend.localBounds;
        Vector3 scale = Abs(t.lossyScale);
        Vector3 extent = Vector3.Scale(local.extents, scale);
        Vector3 half = Abs(rotation * new Vector3(extent.x, 0, 0)) +
                       Abs(rotation * new Vector3(0, extent.y, 0)) +
                       Abs(rotation * new Vector3(0, 0, extent.z));
        Vector3 offset = rotation * Vector3.Scale(local.center, scale);
        Vector3 center = new Vector3(target.x + offset.x, 2.5f, target.z + offset.z);
        Vector3 box = new Vector3(Mathf.Max(.001f, half.x * .98f), .001f,
                                  Mathf.Max(.001f, half.z * .98f));

        // A centered support ray rejects entirely off-counter drops; the box
        // cast catches a real overlapping stack or vessel underneath the footprint.
        bool middle = Physics.Raycast(center, Vector3.down, out RaycastHit middleHit, 5f, ~0,
                                      QueryTriggerInteraction.Ignore);
        bool support = Physics.BoxCast(center, box, Vector3.down, out RaycastHit hit,
                                       Quaternion.identity, 5f, ~0, QueryTriggerInteraction.Ignore);
        bool valid = middle && support;
        float ground = valid ? Mathf.Max(middleHit.point.y, hit.point.y) : dragPlaneY;

        if (valid && prior != null)
        {
            // Physics cannot see held followers (their colliders are disabled).
            // Include previously planned group members as virtual supports.
            foreach (var other in prior)
            {
                if (!other.valid) continue;
                bool overlaps = Mathf.Abs(center.x - other.center.x) < (half.x + other.half.x) * .98f &&
                                Mathf.Abs(center.z - other.center.z) < (half.z + other.half.z) * .98f;
                if (overlaps) ground = Mathf.Max(ground, other.center.y + other.half.y);
            }
        }

        Vector3 position = new Vector3(target.x, ground + half.y - offset.y, target.z);
        if(valid&&KitchenOven.BlocksPlacement(position+offset,half))valid=false;
        return new Placement { t = t, position = position, center = position + offset,
            half = half, rotation = rotation, ground = ground, valid = valid };
    }

    void MoveHeldAbovePlan(Vector3 point)
    {
        float y = dragPlaneY;
        for (int i = 0; i < placements.Count; i++)
            y = Mathf.Max(y, placements[i].position.y - ordered[i].offset.y);
        held.transform.position = new Vector3(point.x, y + lift, point.z);
        foreach (var f in followers)
            if (f.t) f.t.position = held.transform.position + f.offset;
        MoveVesselCargo();
    }

    void CaptureVesselCargo(Grabbable item,Collider support)
    {
        vesselCargo.Clear();
        var basket=item.GetComponent<FryerBasket>();
        if(!(basket||item.GetComponent<MixBowl>()||item.GetComponent<EggBowl>()||item.GetComponent<VesselCup>()))return;
        var inverse=Quaternion.Inverse(item.transform.rotation);
        // Snapshot all directly supported pieces before disabling any.
        foreach(var food in FoodState.All)
        {
            if(!food||!food.GetComponent<Grabbable>()||
                !(basket?basket.Contains(food):BreadingCoating.TouchesSupport(food,support)))continue;
            vesselCargo.Add((food,inverse*(food.transform.position-item.transform.position),
                inverse*food.transform.rotation));
        }
        // Collect a connected stack, so lifting the bowl does not leave
        // unsupported upper pieces floating on the counter.
        for(int i=0;!basket&&i<vesselCargo.Count;i++)
        {
            var lower=vesselCargo[i].food;
            var lowerCollider=lower.GetComponent<Collider>();
            foreach(var food in FoodState.All)
            {
                if(!food||food==lower||!food.GetComponent<Grabbable>()||
                    vesselCargo.Exists(c=>c.food==food)||!BreadingCoating.TouchesSupport(food,lowerCollider))continue;
                vesselCargo.Add((food,inverse*(food.transform.position-item.transform.position),
                    inverse*food.transform.rotation));
            }
        }
        foreach(var cargo in vesselCargo)
        {
            dropPhysics?.Take(cargo.food.transform);
            cargo.food.GetComponent<Collider>().enabled=false;
        }
    }

    void MoveVesselCargo()
    {
        if(!held)return;
        foreach(var cargo in vesselCargo)
            if(cargo.food)cargo.food.transform.SetPositionAndRotation(
                held.transform.position+held.transform.rotation*cargo.offset,
                held.transform.rotation*cargo.rotation);
    }

    // SPACE pours solid pieces as themselves (not as fabricated liquid).
    // Physical footprint and the existing placement planner still apply.
    public int PourVesselCargo(VesselReceiver receiver)
    {
        if(!held||receiver==null||vesselCargo.Count==0)return 0;
        if(!receiver.AcceptsSolid)return 0;
        int count=0;
        for(int i=vesselCargo.Count-1;i>=0;i--)
        {
            var entry=vesselCargo[i];
            if(!entry.food){vesselCargo.RemoveAt(i);continue;}
            Vector3 desired=held.transform.position;
            desired.x=entry.food.transform.position.x;desired.z=entry.food.transform.position.z;
            Physics.SyncTransforms();
            Placement plan=PlanSingle(entry.food.transform,desired,NearestOrthogonal(entry.food.transform.rotation),null);
            if(!plan.valid||!receiver.FitsSolid(plan.center,plan.half,desired.y))
            {
                desired.x=receiver.Center.x;desired.z=receiver.Center.z;
                plan=PlanSingle(entry.food.transform,desired,NearestOrthogonal(entry.food.transform.rotation),null);
            }
            if(!plan.valid||!receiver.FitsSolid(plan.center,plan.half,desired.y))continue;
            // Do not mistake unrelated high supports for the open vessel.
            if(plan.ground>receiver.SurfaceY(desired)+.24f)continue;
            if(!(dropPhysics&&dropPhysics.TryDrop(entry.food.transform,plan.position,plan.rotation)))
            {
                entry.food.transform.SetPositionAndRotation(plan.position,plan.rotation);
                entry.food.GetComponent<Collider>().enabled=true;
            }
            vesselCargo.RemoveAt(i);count++;
            Physics.SyncTransforms();
        }
        return count;
    }

    void BasketTell(string text){basketStatus=text;basketStatusUntil=Time.unscaledTime+2.6f;}

    public bool TryTipBasket()
    {
        if(!held||!held.TryGetComponent(out FryerBasket basket)||Time.unscaledTime<basketTipUntil)return false;
        if(vesselCargo.Count==0){BasketTell("Basket empty");return false;}
        Plate plate=null;
        foreach(var candidate in FindObjectsByType<Plate>(FindObjectsSortMode.None))
        {
            Vector3 delta=held.transform.position-candidate.transform.position;delta.y=0;
            if(delta.magnitude<candidate.GetComponent<Collider>().bounds.extents.x){plate=candidate;break;}
        }
        if(!plate){BasketTell("Aim basket over the plate");return false;}
        var support=plate.GetComponent<Collider>();
        Physics.SyncTransforms();
        if(!Physics.Raycast(held.transform.position,Vector3.down,out RaycastHit aimHit,1.3f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
            (aimHit.collider!=support&&!(aimHit.collider.TryGetComponent(out FoodState actual)&&plate.SupportsFood(actual))))
        {BasketTell("Plate obstructed - keep contents");return false;}
        Vector3 aim=plate.transform.position;
        // Real gravity, collision and angular movement, distributed around
        // the intended landing point; a staggered footprint keeps launches
        // from starting inside each other.
        var plans=new List<(FoodState food,Vector3 start,Vector3 fallback,Quaternion rotation)>();
        for(int i=0;i<vesselCargo.Count;i++)
        {
            var cargo=vesselCargo[i];if(!cargo.food)continue;
            var food=cargo.food;
            if(!FoodDropPhysics.CanSimulate(food)||food.GetComponent<Rigidbody>())continue;
            Quaternion rotation=food.transform.rotation;
            bool slender=FoodDropPhysics.IsSlenderPotato(food);
            if(slender)rotation=FoodDropPhysics.FlatRotation(food,rotation,137.5f*i,(i%3-1)*8f);
            var extent=Vector3.Scale(food.GetComponent<Renderer>().localBounds.extents,Abs(food.transform.lossyScale));
            Vector3 half=Abs(rotation*new Vector3(extent.x,0,0))+Abs(rotation*new Vector3(0,extent.y,0))+
                Abs(rotation*new Vector3(0,0,extent.z));
            float safe=FoodDropPolicy.SafeLandingRadius(support.bounds.extents.x,new Vector2(half.x,half.z).magnitude);
            if(safe<=.002f){BasketTell("Piece too large for this plate");return false;}
            Vector3 d=food.transform.position-aim;d.y=0;
            // Keep each release near the visible cargo but bias inward and
            // add deterministic golden-angle scatter for a natural pile.
            float angle=i*2.39996323f;
            float radius=Mathf.Min(safe*.85f,.026f*Mathf.Sqrt(i));
            Vector3 scatter=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
            Vector3 target=aim+Vector3.ClampMagnitude(d*.40f+scatter,safe*.90f);
            // Do not accidentally pour on a bowl, shaker or other tool
            // that happens to be covering the proposed plate location.
            if(!Physics.Raycast(new Vector3(target.x,2.5f,target.z),Vector3.down,out RaycastHit landingHit,5f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                (landingHit.collider!=support&&!(landingHit.collider.TryGetComponent(out FoodState existing)&&plate.SupportsFood(existing))))
            {BasketTell("Plate obstructed - keep contents");return false;}
            Placement plan=PlanSingle(food.transform,target,rotation,null);
            if(!plan.valid||plan.ground<support.bounds.max.y-.018f){BasketTell("Plate obstructed - keep contents");return false;}
            Vector3 start=plan.position+Vector3.up*Mathf.Max(.065f,food.transform.position.y-plan.position.y);
            // Avoid overlapping simultaneous bodies; exact per-piece volume
            // is unaffected by staggered physical release height.
            foreach(var old in plans)
                if(Vector2.Distance(new Vector2(old.start.x,old.start.z),new Vector2(start.x,start.z))<
                    Mathf.Max(half.x,half.z)*1.8f&&Mathf.Abs(start.y-old.start.y)<half.y*2f+.018f)
                    start.y=old.start.y+half.y*2f+.022f;
            plans.Add((food,start,plan.position,rotation));
        }
        if(plans.Count==0)return false;
        basketUpright=held.transform.rotation;
        held.transform.rotation=Quaternion.AngleAxis(-68f,Vector3.right)*basketUpright;
        basketTipUntil=Time.unscaledTime+.36f;
        int released=0;
        foreach(var plan in plans)
        {
            if(!dropPhysics.TryBasketDrop(plan.food,plan.start,plan.fallback,plan.rotation,plate))continue;
            vesselCargo.RemoveAll(c=>c.food==plan.food);released++;
        }
        Physics.SyncTransforms();BasketTell($"{released} pieces tipped onto plate");
        return released>0;
    }

    void PlaceVesselCargo()
    {
        MoveVesselCargo();
        if(held&&held.GetComponent<FryerBasket>())
        {
            // The collected, settled pile remains inside the basket on
            // lowering. Replanning each piece would snap it upright.
            foreach(var cargo in vesselCargo)
                if(cargo.food)cargo.food.GetComponent<Collider>().enabled=true;
            vesselCargo.Clear();Physics.SyncTransforms();return;
        }
        vesselCargo.RemoveAll(c=>!c.food);
        vesselCargo.Sort((a,b)=>a.food.transform.position.y.CompareTo(b.food.transform.position.y));
        Physics.SyncTransforms();
        foreach(var cargo in vesselCargo)
        {
            if(!cargo.food)continue;
            var t=cargo.food.transform;
            // The placed vessel and previous cargo pieces are now actual
            // support, so find their true contact instead of keeping floaters.
            Placement plan=PlanSingle(t,t.position,NearestOrthogonal(t.rotation),null);
            if(plan.valid)t.SetPositionAndRotation(plan.position,plan.rotation);
            t.GetComponent<Collider>().enabled=true;Physics.SyncTransforms();
        }
        vesselCargo.Clear();
    }

    Vector3 SnapMixerTarget(Vector3 point)
    {
        if(held&&followers.Count==0&&held.TryGetComponent(out MixBowl bowl)&&
            StandMixer.TrySnapTarget(bowl,point,out Vector3 target))return target;
        return point;
    }

    // Programmatic placement uses the same planner as the rendered marker.
    public bool TryPlaceAt(Vector3 point)
    {
        if (!Holding) return false;
        BuildPlan(SnapMixerTarget(point));
        if (!canDrop)
        {
            if(held.GetComponent<FryerBasket>())BasketTell("Basket can only lower into its fryer");
            ShowMarkers();return false;
        }
        CommitPlacement();
        return true;
    }

    // A held ingredient may become a different shape without creating an
    // invalid drop. Check the same placement planner at its proposed shape,
    // commit only if its specialized support validation agrees, otherwise
    // restore the exact held transform and preserve ownership.
    public bool TryDropResizedHeld(Grabbable item, Vector3 target, Vector3 scale,
                                   Quaternion rotation, System.Func<Vector3,bool> validate)
    {
        if (!HoldsSingle(item) || validate==null) return false;
        Transform t=item.transform;
        Vector3 previousScale=t.localScale;
        Quaternion previousRotation=t.rotation;
        Vector3 previousPosition=t.position;
        t.localScale=scale;
        t.rotation=rotation;
        BuildPlan(target);
        if (!canDrop || placements.Count!=1 || !validate(placements[0].position))
        {
            t.localScale=previousScale;
            t.SetPositionAndRotation(previousPosition,previousRotation);
            placements.Clear(); ordered.Clear(); canDrop=false;
            HideMarkers();
            Physics.SyncTransforms();
            return false;
        }
        CommitPlacement();
        return true;
    }

    // Used only when another validated gameplay container accepts ownership
    // of the held ingredient's mass. No hidden enabled collider remains.
    public bool TryConsumeHeldSingle(Grabbable item)
    {
        if (!HoldsSingle(item)) return false;
        held=null;
        followers.Clear(); ordered.Clear(); placements.Clear();
        canDrop=false; HideMarkers();
        return true;
    }

    void CommitPlacement(bool physical=false)
    {
        // Commit the exact poses already approved and previewed this frame.
        foreach (var p in placements)
        {
            if (physical && dropPhysics && dropPhysics.TryDrop(p.t,p.position,p.rotation)) continue;
            p.t.SetPositionAndRotation(p.position, p.rotation);
            p.t.GetComponent<Collider>().enabled = true;
            if(p.t.TryGetComponent(out FryerBasket basket))basket.SetHeld(false);
        }
        Physics.SyncTransforms();
        PlaceVesselCargo();
        held = null;
        followers.Clear();
        ordered.Clear();
        placements.Clear();
        canDrop = false;
        HideMarkers();
    }

    // Single-item placement entry retained for testing/interactions which
    // already use Rest. It shares the same support and rotated footprint rules.
    void Rest(Transform t, Vector3 target)
    {
        Collider col = t.GetComponent<Collider>();
        bool previous = col.enabled;
        col.enabled = false;
        Physics.SyncTransforms();
        Placement p = PlanSingle(t, target, NearestOrthogonal(t.rotation), null);
        if (p.valid)
        {
            t.SetPositionAndRotation(p.position, p.rotation);
            col.enabled = true;
            Physics.SyncTransforms();
        }
        else col.enabled = previous;
    }

    void MakeMarkerMaterials()
    {
        if (validMarker) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (!shader) shader = Shader.Find("Sprites/Default");
        validMarker = new Material(shader);
        invalidMarker = new Material(shader);
        Color yes = new Color(.15f,.95f,.72f,1);
        Color no = new Color(1f,.26f,.22f,1);
        validMarker.color = yes;
        invalidMarker.color = no;
        if (validMarker.HasProperty("_BaseColor")) validMarker.SetColor("_BaseColor", yes);
        if (invalidMarker.HasProperty("_BaseColor")) invalidMarker.SetColor("_BaseColor", no);
    }

    void ShowMarkers()
    {
        if (placements.Count == 0) { HideMarkers(); return; }
        MakeMarkerMaterials();
        while (markers.Count < placements.Count)
        {
            var obj = new GameObject("Placement footprint");
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = 4;
            line.startWidth = line.endWidth = .004f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            markers.Add(line);
        }
        for (int i = 0; i < markers.Count; i++)
        {
            var line = markers[i];
            line.enabled = i < placements.Count;
            if (!line.enabled) continue;
            Placement p = placements[i];
            float height = p.ground + .005f;
            // Project onto the liquid surface when the actual landing floor
            // is submerged, so the exact X/Z footprint remains visible.
            foreach (var pan in Pan.All)
            {
                if (!pan) continue;
                Vector3 local = pan.transform.InverseTransformPoint(p.center);
                if (local.x * local.x + local.z * local.z < .25f &&
                    pan.LiquidSurfaceY > height)
                    height = pan.LiquidSurfaceY + .005f;
            }
            line.sharedMaterial = canDrop ? validMarker : invalidMarker;
            Vector3 c = new Vector3(p.center.x, height, p.center.z);
            line.SetPosition(0, c + new Vector3(-p.half.x, 0, -p.half.z));
            line.SetPosition(1, c + new Vector3(-p.half.x, 0, p.half.z));
            line.SetPosition(2, c + new Vector3(p.half.x, 0, p.half.z));
            line.SetPosition(3, c + new Vector3(p.half.x, 0, -p.half.z));
        }
    }

    void HideMarkers()
    {
        foreach (var marker in markers) if (marker) marker.enabled = false;
    }

    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        if (!InputActive) return;
        Color old = GUI.color;
        if (Holding) GUI.color = CanDrop ? new Color(.15f,.95f,.72f) : new Color(1f,.35f,.3f);
        GUI.DrawTexture(new Rect(pointer.x - 4, Screen.height - pointer.y - 4, 8, 8),
                        Texture2D.whiteTexture);
        GUI.color = old;
        string pickupHelp=DemoKitchenGate.Allows(Cooker.Demo.DemoUnlock.PotatoSupply)
            ? "LMB pick up  ·  Shift+LMB gather  ·  C cut  ·  R change cut direction"
            : "LMB pick up";
        if(Holding&&held.TryGetComponent(out FryerBasket basket))
        {
            string note=Time.unscaledTime<basketStatusUntil?"  |  "+basketStatus:"";
            GUI.Label(new Rect(10,Screen.height-30,Screen.width-20,25),
                $"Basket {vesselCargo.Count} pieces  ·  LMB lower at fryer  ·  SPACE tip over plate  ·  Wheel height{note}");
            return;
        }
        if(!Holding&&FryerBasket.All.Count>0)
        {
            pickupHelp+="  ·  LMB basket handle to lift";
            if(Time.unscaledTime<basketStatusUntil)pickupHelp="Basket: "+basketStatus;
        }
        GUI.Label(new Rect(10, Screen.height - 30, Screen.width-20, 25), Holding
            ? $"Holding {HeldCount} | LMB drop  ·  RMB rotate  ·  Q/E turn  ·  F flip  ·  Wheel height{(CanDrop ? "" : "  |  Move over a support")}"
            : $"{pickupHelp}  ·  Cursor {sessionSensitivity:0.00}x (- / +)");
    }

    void OnDisable()
    {
        HideMarkers();
        if (held)
        {
            var col = held.GetComponent<Collider>();
            if (col) col.enabled = true;
            if(held.TryGetComponent(out FryerBasket basket))basket.SetHeld(false);
            foreach (var f in followers)
                if (f.t && f.t.TryGetComponent<Collider>(out var c)) c.enabled = true;
        }
        foreach(var cargo in vesselCargo)
            if(cargo.food&&cargo.food.TryGetComponent<Collider>(out var c))c.enabled=true;
        vesselCargo.Clear();
        held = null;
        followers.Clear();
        placements.Clear();
        canDrop = false;
    }

    void OnDestroy()
    {
        if (validMarker) Destroy(validMarker);
        if (invalidMarker) Destroy(invalidMarker);
    }
}
