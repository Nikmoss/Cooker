using System.Collections.Generic;
using UnityEngine;

// A bounded drop/stack simulation for ordinary solid food only. Exact preview
// positions are still the approved landing targets; containers, egg forms,
// cookware and programmatic validated placement retain their original path.
[DefaultExecutionOrder(-50)]
public sealed class FoodDropPhysics : MonoBehaviour
{
    sealed class Flight
    {
        public FoodState food;
        public Rigidbody body;
        public Collider collider;
        public float contactOffset,elapsed,stable,floorY;
        public Vector3 fallback;
        public Quaternion rotation;
        public bool tumble;
        public Plate plate;
    }
    readonly List<Flight> flights=new();
    readonly List<Bounds> removedSupports=new();
    readonly List<FoodState> liftedStack=new();
    readonly RaycastHit[] supportHits=new RaycastHit[32];
    public int ActiveCount=>flights.Count;

    public static bool CanSimulate(FoodState food)
    {
        if(!food||food.customCooking||!food.data||food.amount<=.001f||
           food.GetComponent<EggState>()||!food.GetComponent<Renderer>())return false;
        var col=food.GetComponent<Collider>();
        return col&&!col.isTrigger&&(!(col is MeshCollider mesh)||mesh.convex);
    }

    public static bool Moving(FoodState food)
    {
        if(!food)return false;
        var rb=food.GetComponent<Rigidbody>();
        return rb&&!rb.isKinematic;
    }

    public static bool IsSlenderPotato(FoodState food)
    {
        if(!food||!food.data||(food.PhysicalProfile!=null?!food.PhysicalProfile.allowSlenderTumble:food.data.Appearance!=FoodAppearance.Potato))return false;
        Vector3 s=food.transform.lossyScale;
        return FoodDropPolicy.Slender(s.x,s.y,s.z);
    }

    // Start the baton near horizontal, retaining the actual object and its
    // local per-face cooking/seasoning state; subsequent contacts tumble it.
    public static Quaternion FlatRotation(FoodState food,Quaternion current,float yaw,float tilt=0)
    {
        Vector3 s=food.transform.lossyScale;
        Vector3 axis=Mathf.Abs(s.x)>=Mathf.Abs(s.y)&&Mathf.Abs(s.x)>=Mathf.Abs(s.z)?Vector3.right:
            Mathf.Abs(s.y)>=Mathf.Abs(s.z)?Vector3.up:Vector3.forward;
        Vector3 direction=current*axis;direction.y=0;
        if(direction.sqrMagnitude<.001f)direction=Vector3.forward;
        Quaternion flat=Quaternion.FromToRotation(current*axis,direction.normalized)*current;
        flat=Quaternion.AngleAxis(yaw,Vector3.up)*flat;
        return Quaternion.AngleAxis(tilt,flat*Vector3.right)*flat;
    }

    static bool OverPan(Vector3 point)
    {
        foreach(var pan in Pan.All)
            if(pan&&pan.CanReceivePour(point))return true;
        return false;
    }

    public bool TryDrop(Transform item,Vector3 approved,Quaternion rotation)
    {
        var food=item.GetComponent<FoodState>();
        if(!CanSimulate(food))return false;
        bool inBasket=false;
        foreach(var basket in FryerBasket.All)
            if(basket&&basket.Receives(approved)){inBasket=true;break;}
        if(!inBasket&&OverPan(approved))return false;
        // Preserve the actual last held pose. A group can sit higher
        // than the scroll lift because another member clears a taller support.
        // Restarting at a capped lift made maximum-height drops visibly jump.
        float height=FoodDropPolicy.Height(item.position.y-approved.y);
        if(height<=0)return false;
        var start=approved+Vector3.up*height;
        bool tumble=IsSlenderPotato(food);
        if(!Begin(food,start,approved,rotation,tumble))return false;
        return true;
    }

    // A basket release has a real planned support on a plate or board.
    // Avoid any launch impulse large enough to eject fries off the plate.
    public bool TryBasketDrop(FoodState food,Vector3 start,Vector3 approved,Quaternion rotation,Plate plate)
        =>Begin(food,start,approved,rotation,IsSlenderPotato(food),plate);

    bool Begin(FoodState food,Vector3 start,Vector3 fallback,Quaternion rotation,bool tumble=false,Plate plate=null)
    {
        if(!CanSimulate(food)||food.GetComponent<Rigidbody>())return false;
        var col=food.GetComponent<Collider>();
        food.transform.SetPositionAndRotation(start,rotation);
        col.enabled=true;
        var rb=food.gameObject.AddComponent<Rigidbody>();
        var f=new Flight{food=food,collider=col,body=rb,contactOffset=col.contactOffset,
            fallback=fallback,rotation=rotation,floorY=fallback.y,tumble=tumble,plate=plate};
        flights.Add(f);
        // Keep the player's chosen orientation and knife alignment. Translation
        // is genuinely simulated by the engine, including contact and sliding.
        col.contactOffset=Mathf.Min(col.contactOffset,.002f);
        rb.mass=FoodDropPolicy.MassKg(food.amount);
        rb.useGravity=true;
        rb.isKinematic=false;
        // Steak cuts and hand-aligned broad pieces keep their deterministic
        // orientation. Long potato batons are free to rotate and settle.
        rb.constraints=tumble?RigidbodyConstraints.None:RigidbodyConstraints.FreezeRotation;
        rb.linearDamping=1.5f;
        rb.angularDamping=tumble?2.8f:8f;
        rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation=RigidbodyInterpolation.Interpolate;
        rb.solverIterations=12;
        rb.solverVelocityIterations=6;
        rb.linearVelocity=Vector3.zero;
        rb.angularVelocity=tumble?(plate?new Vector3(.9f,.3f,.6f):new Vector3(3.8f,0,2.4f)):Vector3.zero;
        rb.WakeUp();
        return true;
    }

    // Stop safely before any player pickup; no dynamic body fights the
    // transform/collider ownership of GrabController.
    public void Take(Transform item)
    {
        for(int i=flights.Count-1;i>=0;i--)
            if(flights[i].food&&flights[i].food.transform==item)Finish(i);
    }

    public void RememberSupport(Transform item)
    {
        if(item&&item.TryGetComponent(out FoodState food)&&CanSimulate(food))
            removedSupports.Add(item.GetComponent<Renderer>().bounds);
    }

    public void WakeStack()
    {
        if(removedSupports.Count==0)return;
        // Wake a connected column from the bottom up when a support is
        // picked up. Only ingredients directly touching that column qualify;
        // untouched food elsewhere on the counter remains stable.
        liftedStack.Clear();
        for(int i=0;i<removedSupports.Count;i++)
        {
            Bounds lower=removedSupports[i];
            foreach(var food in FoodState.All)
            {
                if(!CanSimulate(food)||liftedStack.Contains(food))continue;
                var col=food.GetComponent<Collider>();
                if(!col.enabled||food.GetComponent<Rigidbody>())continue;
                Bounds upper=food.GetComponent<Renderer>().bounds;
                float x=Mathf.Min(lower.max.x,upper.max.x)-Mathf.Max(lower.min.x,upper.min.x);
                float z=Mathf.Min(lower.max.z,upper.max.z)-Mathf.Max(lower.min.z,upper.min.z);
                if(!FoodDropPolicy.TouchingAbove(lower.max.y,upper.min.y,x,z)||OverPan(food.transform.position))continue;
                liftedStack.Add(food);removedSupports.Add(upper);
            }
        }
        foreach(var food in liftedStack)
        {
            Bounds b=food.GetComponent<Renderer>().bounds;
            if(!FindSupport(food,b,out float ground))continue;
            Vector3 p=food.transform.position;
            Vector3 fallback=p+Vector3.up*(ground-b.min.y);
            // Validate the same location and let actual contacts decide which
            // remaining support catches the column.
            Begin(food,p,fallback,food.transform.rotation,IsSlenderPotato(food));
        }
        removedSupports.Clear();liftedStack.Clear();
        Physics.SyncTransforms();
    }

    // Ignore the food's own collider. Central ground plus four small-footprint
    // points catch support on a plate rim or overlapping solid, without casts
    // while no object is in flight.
    bool FindSupport(FoodState food,Bounds b,out float top)
    {
        top=float.NegativeInfinity;
        var own=food.GetComponent<Collider>();
        Vector3 p=new Vector3(b.center.x,b.min.y+.004f,b.center.z);
        for(int i=0;i<5;i++)
        {
            Vector3 offset=i==0?Vector3.zero:new Vector3(
                (i==1||i==2?-1f:1f)*b.extents.x*.6f,0,
                (i==1||i==3?-1f:1f)*b.extents.z*.6f);
            int count=Physics.RaycastNonAlloc(p+offset,Vector3.down,supportHits,5f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==supportHits.Length)
            {
                // Saturated buffers are rare; recover the complete hit set
                // instead of silently choosing a potentially wrong support.
                foreach(var hit in Physics.RaycastAll(p+offset,Vector3.down,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    if(hit.collider!=own&&hit.collider.transform!=food.transform)
                        top=Mathf.Max(top,hit.point.y);
            }
            else for(int j=0;j<count;j++)
            {
                var hit=supportHits[j];
                if(hit.collider!=own&&hit.collider.transform!=food.transform)
                    top=Mathf.Max(top,hit.point.y);
            }
        }
        return !float.IsNegativeInfinity(top);
    }

    void FixedUpdate()
    {
        if(flights.Count==0)return;
        for(int i=flights.Count-1;i>=0;i--)
        {
            var f=flights[i];
            if(!f.food||!f.body||!f.collider||!f.collider.enabled){Finish(i);continue;}
            f.elapsed+=Time.fixedDeltaTime;
            Bounds b=f.food.GetComponent<Renderer>().bounds;
            bool support=FindSupport(f.food,b,out float ground);
            float gap=support?b.min.y-ground:float.PositiveInfinity;
            bool inside=!f.plate||WithinPlate(f.plate,f.food);
            bool supportedPlate=!f.plate||f.plate.SupportsFood(f.food);
            bool stable=inside&&supportedPlate&&FoodDropPolicy.Resting(f.body.linearVelocity.magnitude,gap)&&
                (!f.tumble||f.body.angularVelocity.magnitude<.8f);
            f.stable=stable?f.stable+Time.fixedDeltaTime:0;
            if(f.stable>=FoodDropPolicy.StableSeconds)
            {
                // Remove only tiny vertical solver separation before returning
                // ownership to the ordinary deterministic food system.
                Vector3 p=f.food.transform.position; p.y-=gap;
                Finish(i);f.food.transform.position=p;
            }
            else if(FoodDropPolicy.NeedsRecovery(f.elapsed,f.food.transform.position.y,f.floorY))
            {
                // Never delete/duplicate food, including an escaped collider.
                // Prefer current valid support; otherwise use approved fallback.
                Vector3 p=f.fallback;
                if(inside&&supportedPlate&&support&&gap>=-.015f&&gap<.24f)
                { p=f.food.transform.position;p.y-=gap; }
                Quaternion rotation=f.tumble?f.food.transform.rotation:f.rotation;
                if(!inside||!support||!supportedPlate)
                {
                    rotation=f.rotation;
                    if(f.plate) p=RecoverOnPlate(f);
                }
                Finish(i);f.food.transform.SetPositionAndRotation(p,rotation);
            }
        }
        Physics.SyncTransforms();
    }

    static bool WithinPlate(Plate plate,FoodState food)
    {
        if(!plate||!food)return false;
        Vector3 d=food.transform.position-plate.transform.position;d.y=0;
        return d.magnitude<plate.GetComponent<Collider>().bounds.extents.x-.006f;
    }

    Vector3 RecoverOnPlate(Flight f)
    {
        Vector3 p=f.fallback;
        var col=f.food.GetComponent<Collider>();col.enabled=false;
        f.food.transform.SetPositionAndRotation(p,f.rotation);
        Physics.SyncTransforms();
        Bounds b=f.food.GetComponent<Renderer>().bounds;
        float ground=f.plate.GetComponent<Collider>().bounds.max.y;
        foreach(var hit in Physics.RaycastAll(new Vector3(p.x,2.5f,p.z),Vector3.down,5f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            if(hit.collider==col)continue;
            if(hit.collider==f.plate.GetComponent<Collider>()||hit.collider.TryGetComponent(out FoodState food)&&f.plate.SupportsFood(food))
                ground=Mathf.Max(ground,hit.point.y);
        }
        p.y+=ground-b.min.y+.001f;
        col.enabled=true;
        return p;
    }

    void Finish(int i)
    {
        var f=flights[i];flights.RemoveAt(i);
        if(f.collider)f.collider.contactOffset=f.contactOffset;
        if(!f.body)return;
        if(!f.body.isKinematic){f.body.linearVelocity=Vector3.zero;f.body.angularVelocity=Vector3.zero;}
        f.body.isKinematic=true;
        f.body.interpolation=RigidbodyInterpolation.None;
        Destroy(f.body);
    }

    void OnDisable()
    {
        while(flights.Count>0)Finish(flights.Count-1);
        removedSupports.Clear();liftedStack.Clear();
    }
}
