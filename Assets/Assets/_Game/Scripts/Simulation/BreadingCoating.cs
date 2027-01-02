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
        if(!food||!food.data||food.customCooking||food.data.canMelt||
           !food.edible||food.amount<=.001f)return false;
        // New coatings go on raw/uncooked pieces, not onto browned, steaming
        // dishes where the existing crust history would instantly cook them.
        if(food.DonenessCore>48f||food.temperature>58f)return false;
        for(int i=0;i<6;i++)if(food.browning[i]>.20f||food.DonenessSurface(i)>65f)return false;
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

    public BreadingPortion Add(BreadingStage stage,BreadingPortion offered)
    {
        if(!CanCoat(GetComponent<FoodState>()))return default;
        BreadingPortion accepted=model.Accept(stage,offered,transform.lossyScale);
        if(accepted.Grams>.000001f)Revision++;
        return accepted;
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
