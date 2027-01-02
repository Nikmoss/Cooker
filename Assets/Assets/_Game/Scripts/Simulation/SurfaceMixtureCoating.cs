using UnityEngine;

// An arbitrary real composition can cling to a raw food face. The existing
// precision breading recipes still own their specific flour/wash/crumb layers;
// this independent ledger represents other marinades, dusts and batters.
[DisallowMultipleComponent]
[RequireComponent(typeof(FoodState))]
public sealed class SurfaceMixtureCoating : MonoBehaviour
{
    readonly MixBatch[] sides=new MixBatch[6];
    public int Revision{get;private set;}
    public MixBatch Face(int side)=>side>=0&&side<6?sides[side]:null;
    public float TotalMass
    {
        get{float sum=0;foreach(var side in sides)if(side!=null)sum+=side.Mass;return sum;}
    }
    static float Area(Vector3 size,int side)
    {
        size=new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z));
        return side<2?size.x*size.z:side<4?size.y*size.z:size.x*size.y;
    }
    static float CapacityPerArea(MixBatch batch)
    {
        if(batch==null||batch.Mass<=.001f)return 40f;
        float solids=batch[MixIngredient.Flour]+batch[MixIngredient.Crumbs]+batch[MixIngredient.Sugar]+batch[MixIngredient.SolubleSolids]+
            .65f*(batch[MixIngredient.White]+batch[MixIngredient.Yolk]);
        return Mathf.Lerp(40f,190f,Mathf.Clamp01(solids/Mathf.Max(.001f,batch.Mass*.42f)));
    }
    public static float Apply(FoodState food,MixBatch source)
    {
        if(!BreadingCoating.CanCoat(food)||source==null||source.Mass<=.001f)return 0;
        var coating=food.GetComponent<SurfaceMixtureCoating>();
        if(!coating)coating=food.gameObject.AddComponent<SurfaceMixtureCoating>();
        int side=food.DownSide();
        var dest=coating.sides[side]??(coating.sides[side]=new MixBatch(120f));
        float capacity=Area(food.transform.lossyScale,side)*CapacityPerArea(source);
        var preview=source.Preview(Mathf.Max(0f,capacity-dest.Mass));
        if(preview==null)return 0;
        float accepted=source.TransferTo(dest,preview.Mass);
        if(accepted<=.001f)return 0;
        coating.Revision++;
        // The deposited seasoning matters to existing per-face evaluations;
        // it remains included in the coating's separate exact mass ledger.
        bool saltApplied=false,pepperApplied=false;
        foreach(var shaker in FindObjectsByType<Shaker>(FindObjectsSortMode.None))
        {
            if(!shaker||!shaker.seasoning)continue;
            var ingredient=shaker.seasoning.FlavorIngredient;
            if(ingredient!=MixIngredient.Salt && ingredient!=MixIngredient.Pepper)continue;
            bool pepper=ingredient==MixIngredient.Pepper;
            if(pepper?pepperApplied:saltApplied)continue;
            float grams=preview[pepper?MixIngredient.Pepper:MixIngredient.Salt];
            if(grams>.0001f)
            {
                food.AddSeasoning(shaker.seasoning,grams/SeasoningData.GramsPerDose,side,true);
                if(pepper)pepperApplied=true;else saltApplied=true;
            }
        }
        if(preview[MixIngredient.Oil]+preview[MixIngredient.Butter]+preview[MixIngredient.RenderedFat]>.001f)
            food.UpdateVisualOilFilm(side,true,false,.35f);
        return accepted;
    }
    public float Coverage(Vector3 size,int side)
    {
        var b=Face(side);
        return b==null?0:Mathf.Clamp01(b.Mass/Mathf.Max(.001f,Area(size,side)*CapacityPerArea(b)));
    }
    public Color Color(int side)
    {
        var b=Face(side);return b==null?UnityEngine.Color.white:VesselTransfer.ColorOf(b);
    }
    public float Wetness(int side)
    {
        var b=Face(side);
        return b==null||b.Mass<=.001f?0:Mathf.Clamp01((b[MixIngredient.Water]+b[MixIngredient.Milk]+
            b[MixIngredient.White]+b[MixIngredient.Yolk]+b[MixIngredient.Oil]+b[MixIngredient.Butter]+b[MixIngredient.RenderedFat]+b[MixIngredient.Acid])/b.Mass);
    }
    public static void InheritCut(FoodState source,FoodState copy,int axis,float from,float to,int cutSide)
    {
        if(!source.TryGetComponent(out SurfaceMixtureCoating parent))return;
        if(!copy.TryGetComponent(out SurfaceMixtureCoating child))child=copy.gameObject.AddComponent<SurfaceMixtureCoating>();
        float ratio=Mathf.Clamp01(to-from);
        for(int i=0;i<6;i++)
        {
            child.sides[i]=null;
            var batch=parent.sides[i];
            if(i==cutSide||batch==null)continue;
            int faceAxis=i<2?1:i<4?0:2;
            bool negative=i==1||i==2||i==5;
            float share=faceAxis!=axis?ratio:negative?(from<=-.499999f?1f:0f):(to>=.499999f?1f:0f);
            if(share>0)child.sides[i]=batch.Preview(batch.Mass*share);
        }
        child.Revision=parent.Revision+1;
    }
}
