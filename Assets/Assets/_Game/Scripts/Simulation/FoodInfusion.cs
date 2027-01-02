using UnityEngine;

// Retained actual infused flavor is extensive, per contacted/basted face.
// It does not create food grams and is inherited by the existing cut planes.
[DisallowMultipleComponent]
[RequireComponent(typeof(FoodState))]
public sealed class FoodInfusion:MonoBehaviour
{
    FlavorLedger[] faces=NewFaces();
    static FlavorLedger[] NewFaces()
    {
        var result=new FlavorLedger[6];for(int i=0;i<6;i++)result[i]=new FlavorLedger();return result;
    }
    public FlavorLedger Face(int side)=>side>=0&&side<6?faces[side]:null;
    public TasteLoad Total
    {
        get{TasteLoad load=default;foreach(var face in faces)load+=face.Total;return load;}
    }
    public static bool Receive(FoodState food,int side,FlavorLedger offered)
    {
        if(!food||!food.data||!food.edible||food.amount<=.001f||side<0||side>=6||offered==null||offered.IsEmpty)return false;
        var infusion=food.GetComponent<FoodInfusion>();if(!infusion)infusion=food.gameObject.AddComponent<FoodInfusion>();
        infusion.faces[side].Receive(offered);return true;
    }
    public void AppendTo(FlavorLedger destination)
    {
        if(destination==null)return;foreach(var face in faces)destination.Receive(face);
    }
    public string Describe()
    {
        var all=new FlavorLedger();AppendTo(all);
        return all.IsEmpty?"":$"Flavor: {all.Describe()}  •  load {FlavorLedger.Units(all.Total):0.#}";
    }
    public void TakeFractionTo(FlavorLedger destination,double fraction)
    {
        if(destination==null)return;foreach(var face in faces)destination.Receive(face.Take(fraction));
    }
    public static void InheritCut(FoodState source,FoodState copy,int axis,float from,float to,int cutSide)
    {
        if(!source||!copy||!source.TryGetComponent(out FoodInfusion parent))return;
        var child=copy.GetComponent<FoodInfusion>();if(!child)child=copy.gameObject.AddComponent<FoodInfusion>();
        child.faces=NewFaces();
        for(int i=0;i<6;i++)if(i!=cutSide)
            child.faces[i].Receive(parent.faces[i].Preview(TasteSeasoningLedger.FaceShare(i,axis,from,to,cutSide)));
    }
}
