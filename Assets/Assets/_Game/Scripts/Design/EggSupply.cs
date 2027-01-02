using UnityEngine;
using UnityEngine.InputSystem;

// The ingredient-counter owner chooses actual supported spawn centres.
// No scene or arbitrary extra-table placement is authored here.
public static class EggSupply
{
    public static readonly Vector3 WholeSize = new Vector3(.052f,.070f,.052f);
    public static readonly Vector3 PeeledSize = new Vector3(.049f,.066f,.049f);
    public static readonly Vector3 HalfSize = new Vector3(.050f,.033f,.066f);
    public static readonly Vector3 BowlSize = new Vector3(.190f,.052f,.190f);
    static IngredientData data;

    public static EggState Spawn(Vector3 center)
        => Create(center,WholeSize,EggCookingModel.NewShell());

    public static EggBowl SpawnBowl(Vector3 center)
    {
        GameObject root=GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name="Egg mixing bowl";
        root.transform.SetPositionAndRotation(center,Quaternion.identity);
        root.transform.localScale=BowlSize;
        root.AddComponent<Grabbable>();
        return root.AddComponent<EggBowl>();
    }

    static IngredientData Data
    {
        get
        {
            if (!data) data=Resources.Load<IngredientData>("CookerArt/EggData");
            return data;
        }
    }

    public static EggState Create(Vector3 center,Vector3 size,EggCookingModel model)
    {
        if (model==null || !Data) return null;
        GameObject root=GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name="Egg";
        root.transform.SetPositionAndRotation(center,Quaternion.identity);
        root.transform.localScale=size;
        root.AddComponent<Grabbable>();
        var food=root.AddComponent<FoodState>();
        food.data=Data;
        food.customCooking=true;
        var state=root.AddComponent<EggState>();
        state.Configure(model);
        return state;
    }

    public static Vector3 CrackedSize(EggForm form,float edibleGrams)
    {
        float factor=Mathf.Sqrt(Mathf.Clamp(edibleGrams/54f,.45f,3.0f));
        if (form==EggForm.Poached) return new Vector3(.086f,.042f,.080f);
        if (form==EggForm.Beaten) return new Vector3(.145f*factor,.032f,.133f*factor);
        return new Vector3(.135f,.032f,.120f);
    }

    public static bool TryFindCrackPan(Vector3 heldPoint,out Pan selected,out EggForm form,out Vector3 center,out Vector3 size)
    {
        selected=null;form=EggForm.Fried;center=heldPoint;size=Vector3.zero;
        foreach(var pan in Pan.All)
        {
            if (!pan || !pan.CanReceivePour(heldPoint)) continue;
            Vector3 local=pan.transform.InverseTransformPoint(heldPoint);
            float water=pan.LocalWaterDepth(local.x,local.z),fat=pan.LocalFatDepth(local.x,local.z);
            EggForm destination=water>=.032f && fat<.012f ? EggForm.Poached : EggForm.Fried;
            // Do not turn a shallow wet skillet or deep oil fryer into a
            // fictional frying/poaching shortcut.
            if (destination==EggForm.Fried && (pan.key!=Key.H || water>.008f || fat>.032f)) continue;
            Vector3 s=CrackedSize(destination,54f);
            Vector3 p=new Vector3(heldPoint.x,pan.BottomY+s.y*.5f,heldPoint.z);
            if (!ClearPanFootprint(pan,p,s)) continue;
            selected=pan;form=destination;center=p;size=s;return true;
        }
        return false;
    }

    public static bool TryFindBeatenPan(Vector3 heldPoint,float grams,out Pan selected,out Vector3 center,out Vector3 size)
    {
        selected=null;center=heldPoint;size=CrackedSize(EggForm.Beaten,grams);
        foreach (var pan in Pan.All)
        {
            if (!pan || pan.key!=Key.H || !pan.CanReceivePour(heldPoint)) continue;
            Vector3 local=pan.transform.InverseTransformPoint(heldPoint);
            if (pan.LocalWaterDepth(local.x,local.z)>.008f || pan.LocalFatDepth(local.x,local.z)>.032f) continue;
            Vector3 p=new Vector3(heldPoint.x,pan.BottomY+size.y*.5f,heldPoint.z);
            if (!ClearPanFootprint(pan,p,size)) continue;
            selected=pan;center=p;return true;
        }
        return false;
    }

    public static bool ClearPanFootprint(Pan pan,Vector3 center,Vector3 size)
    {
        if (!pan) return false;
        // Reserve the entire eventual spread, not just the centre point.
        Vector3 half=size*.5f;
        for (int x=-1;x<=1;x+=2)
        for (int z=-1;z<=1;z+=2)
        {
            Vector3 p=center+new Vector3(x*half.x,0,z*half.z);
            p.y=pan.BottomY;
            if (!pan.CanReceivePour(p)) return false;
        }
        Physics.SyncTransforms();
        // Small tolerance allows contact with the vessel's floor, not another
        // food item or a neighboring vessel. Artwork has no colliders.
        foreach (var collider in Physics.OverlapBox(center,half*.96f,Quaternion.identity,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            if (!collider) continue;
            if (collider.GetComponentInParent<Pan>()==pan) continue;
            return false;
        }
        return true;
    }

    // Half a peeled egg only on a real stable flat support. Cutting is
    // discrete X halving; the generic cutter never clones egg components.
    public static bool TryHalfCenter(Vector3 desired,out Vector3 center)
    {
        center=desired;
        Collider support=null;
        float y=0f;
        for(int i=0;i<5;i++)
        {
            Vector3 offset=i==0?Vector3.zero:new Vector3((i%2==0?1:-1)*HalfSize.x*.44f,0,
                (i<=2?1:-1)*HalfSize.z*.44f);
            Vector3 ray=desired+offset;ray.y=2.5f;
            if (!Physics.Raycast(ray,Vector3.down,out RaycastHit hit,5f,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) return false;
            if (hit.collider.GetComponentInParent<Pan>() || hit.collider.GetComponentInParent<Grabbable>()) return false;
            if (i==0){support=hit.collider;y=hit.point.y;}
            else if (hit.collider!=support || Mathf.Abs(hit.point.y-y)>.006f) return false;
        }
        center.y=y+HalfSize.y*.5f;
        return true;
    }
}
