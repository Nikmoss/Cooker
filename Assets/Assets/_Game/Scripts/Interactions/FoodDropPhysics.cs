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

    static bool OverPan(Vector3 point)
    {
        foreach(var pan in Pan.All)
            if(pan&&pan.CanReceivePour(point))return true;
        return false;
    }

    public bool TryDrop(Transform item,Vector3 approved,Quaternion rotation)
    {
        var food=item.GetComponent<FoodState>();
        if(!CanSimulate(food)||OverPan(approved))return false;
        // Preserve the actual last held pose. A group can sit higher
        // than the scroll lift because another member clears a taller support.
        // Restarting at a capped lift made maximum-height drops visibly jump.
        float height=FoodDropPolicy.Height(item.position.y-approved.y);
        if(height<=0)return false;
        var start=approved+Vector3.up*height;
        if(!Begin(food,start,approved,rotation))return false;
        return true;
    }

    bool Begin(FoodState food,Vector3 start,Vector3 fallback,Quaternion rotation)
    {
        if(!CanSimulate(food)||food.GetComponent<Rigidbody>())return false;
        var col=food.GetComponent<Collider>();
        food.transform.SetPositionAndRotation(start,rotation);
        col.enabled=true;
        var rb=food.gameObject.AddComponent<Rigidbody>();
        var f=new Flight{food=food,collider=col,body=rb,contactOffset=col.contactOffset,
            fallback=fallback,rotation=rotation,floorY=fallback.y};
        flights.Add(f);
        // Keep the player's chosen orientation and knife alignment. Translation
        // is genuinely simulated by the engine, including contact and sliding.
        col.contactOffset=Mathf.Min(col.contactOffset,.002f);
        rb.mass=FoodDropPolicy.MassKg(food.amount);
        rb.useGravity=true;
        rb.isKinematic=false;
        rb.constraints=RigidbodyConstraints.FreezeRotation;
        rb.linearDamping=1.5f;
        rb.angularDamping=8f;
        rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation=RigidbodyInterpolation.Interpolate;
        rb.solverIterations=12;
        rb.solverVelocityIterations=6;
        rb.linearVelocity=Vector3.zero;
        rb.angularVelocity=Vector3.zero;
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
            Begin(food,p,fallback,food.transform.rotation);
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
            bool stable=FoodDropPolicy.Resting(f.body.linearVelocity.magnitude,gap);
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
                if(support&&gap>=-.015f&&gap<.24f)
                { p=f.food.transform.position;p.y-=gap; }
                Finish(i);f.food.transform.SetPositionAndRotation(p,f.rotation);
            }
        }
        Physics.SyncTransforms();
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
