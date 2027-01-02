using UnityEngine;

// A mixing bowl is a conserved edible mass and separately accounted shell
// waste. It never mutates the source unless the whole egg fits.
public sealed class EggMixModel
{
    public const float Capacity=162f;
    public float WhiteGrams { get; private set; }
    public float YolkGrams { get; private set; }
    public float DiscardedShellGrams { get; private set; }
    public float TotalGrams=>WhiteGrams+YolkGrams;
    public float Mixing { get; private set; }
    public float Temperature { get; private set; }=20f;
    public bool Beaten=>TotalGrams>.01f && Mixing>=.999f;

    public bool CanAccept(EggCookingModel egg) =>
        egg!=null && egg.CanCrack && TotalGrams+egg.EdibleGrams<=Capacity+.0001f;

    public bool Accept(EggCookingModel egg)
    {
        if (!CanAccept(egg) || !egg.Crack(EggForm.Beaten)) return false;
        float old=TotalGrams;
        WhiteGrams+=egg.WhiteGrams;YolkGrams+=egg.YolkGrams;
        DiscardedShellGrams+=egg.DiscardedShellGrams;
        Temperature=(Temperature*old+egg.Temperature*egg.EdibleGrams)/TotalGrams;
        Mixing*=old/TotalGrams;
        return true;
    }

    public void AdvanceMix(float dt)
    {
        if (TotalGrams<=.001f || dt<=0f) return;
        Mixing=Mathf.Min(1f,Mixing+dt/(1.6f+.55f*TotalGrams/54f));
    }

    public EggCookingModel PreviewTransfer() =>
        Beaten?EggCookingModel.NewBeaten(WhiteGrams,YolkGrams,DiscardedShellGrams,Temperature):null;

    // A wash receives only edible beaten egg, never a new egg or discarded
    // shell. The bowl's shell-waste ledger remains intact even when empty.
    public EggCookingModel TakeForCoating(float requestedGrams)
    {
        if(!Beaten||requestedGrams<=.000001f)return null;
        float total=TotalGrams;
        float fraction=Mathf.Min(1f,requestedGrams/total);
        float w=WhiteGrams*fraction,y=YolkGrams*fraction;
        var portion=EggCookingModel.NewBeaten(w,y,0f,Temperature);
        WhiteGrams=Mathf.Max(0f,WhiteGrams-w);
        YolkGrams=Mathf.Max(0f,YolkGrams-y);
        if(fraction>=1f){WhiteGrams=YolkGrams=Mixing=0f;Temperature=20f;}
        return portion;
    }

    // Called only after the receiving pan successfully owns the new object.
    public void CommitTransfer()
    {
        WhiteGrams=YolkGrams=DiscardedShellGrams=Mixing=0f;
        Temperature=20f;
    }
}
