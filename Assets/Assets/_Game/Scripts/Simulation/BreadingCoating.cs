using UnityEngine;

// A regular FoodState can acquire coating without changing its base food mass,
// cooking rules, ingredient identity, collider, plate judgment or seasoning.
[DisallowMultipleComponent]
[RequireComponent(typeof(FoodState))]
public sealed class BreadingCoating : MonoBehaviour
{
    [SerializeField] BreadingModel model=new BreadingModel();
    public BreadingModel Model => model;
    public BreadingPortion Contents => model.Total;
    public int Revision { get; private set; }

    public static bool CanCoat(FoodState food)
    {
        if(food)food.InitializePhysical();
        if(!food||!food.data||food.customCooking||food.data.canMelt||
           !food.edible||food.amount<=.001f)return false;
        // New coatings go on raw/uncooked pieces, not onto browned, steaming
        // dishes where the existing crust history would instantly cook them.
        if(food.DonenessCore>48f||food.temperature>58f)return false;
        for(int i=0;i<6;i++)if(food.browning[i]>.20f||food.DonenessSurface(i)>65f)return false;
        if(food.PhysicalProfile!=null)return food.PhysicalProfile.canCoat;
        switch(food.data.Appearance)
        {
            case FoodAppearance.Steak:
            case FoodAppearance.ChickenBreast:
            case FoodAppearance.Salmon:
            case FoodAppearance.Potato:
            case FoodAppearance.Carrot:
            case FoodAppearance.Onion:return true;
            default:return false;
        }
    }

    public BreadingPortion Add(BreadingStage stage,BreadingPortion offered,int side)
    {
        if(!CanCoat(GetComponent<FoodState>()))return default;
        BreadingPortion accepted=model.Accept(stage,offered,transform.lossyScale,side);
        if(accepted.Grams>.000001f)Revision++;
        return accepted;
    }

    public float VisualFlour(int side)=>model.VisualFlour(transform.lossyScale,side);
    public float VisualWash(int side)=>model.VisualWash(transform.lossyScale,side);

    // Check actual support under the center, not just hover or an input key.
    // The proxy collider top is the same support used by the drop planner.
    public static bool TouchesSupport(FoodState food,Collider support)
    {
        if(!food||!support||!support.enabled)return false;
        var body=food.GetComponent<Collider>();
        var render=food.GetComponent<Renderer>();
        if(!body||!body.enabled||!render)return false;
        Bounds bounds=render.bounds;
        if(Mathf.Abs(bounds.min.y-support.bounds.max.y)>.018f)return false;
        Vector3 p=new Vector3(bounds.center.x,bounds.min.y+.005f,bounds.center.z);
        Collider nearest=null;float best=float.PositiveInfinity;
        foreach(var hit in Physics.RaycastAll(p,Vector3.down,.04f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            if(hit.collider==body||hit.collider.transform==food.transform)continue;
            if(hit.distance<best){nearest=hit.collider;best=hit.distance;}
        }
        // If a solver is still resolving tiny penetration at the surface,
        // wait for genuine support on a subsequent frame.
        return nearest==support;
    }

    public float Coverage(BreadingStage stage,int side)=>model.Coverage(stage,transform.lossyScale,side);
    public float Coverage(BreadingStage stage)=>model.Coverage(stage,transform.lossyScale);

    public static void InheritCut(FoodState source,FoodState copy,int axis,float from,float to,int cutSide)
    {
        if(!source||!copy||!source.TryGetComponent(out BreadingCoating existing))return;
        if(!copy.TryGetComponent(out BreadingCoating child))child=copy.gameObject.AddComponent<BreadingCoating>();
        child.model=existing.model.Slice(axis,from,to,cutSide);
        child.Revision=existing.Revision+1;
    }
}
