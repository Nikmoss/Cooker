using UnityEngine;

// Station layout is owned by the Kitchen installer. These positions are
// physically supported counter-top points, not already raised object centers.
public static class BreadingSupply
{
    public static readonly Vector3 TraySize=new Vector3(.24f,.032f,.18f);

    public static BreadingTray[] Install(Vector3 flourCounterPoint,Vector3 washCounterPoint,Vector3 crumbCounterPoint) =>
        new[]{
            Spawn(BreadingStage.Flour,flourCounterPoint),
            Spawn(BreadingStage.Wash,washCounterPoint),
            Spawn(BreadingStage.Crumbs,crumbCounterPoint)
        };

    public static BreadingTray Spawn(BreadingStage stage,Vector3 counterTopPoint)
    {
        GameObject go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name=stage==BreadingStage.Flour?"Flour tray":
            stage==BreadingStage.Wash?"Egg wash tray":"Breadcrumb tray";
        go.transform.position=counterTopPoint+Vector3.up*(TraySize.y*.5f);
        go.transform.localScale=TraySize;
        var tray=go.AddComponent<BreadingTray>();
        tray.Configure(stage,stage==BreadingStage.Flour?150f:stage==BreadingStage.Crumbs?180f:0f);
        return tray;
    }

    // Invoked by the existing held EggBowl SPACE edge *before* skillet pour,
    // so one input never transfers into two destinations. True means handled
    // even if the wash is full or the bowl has not yet been beaten.
    public static bool HandleWashPour(EggBowl bowl,out string notice)
    {
        notice="";
        if(!bowl)return false;
        BreadingTray tray=BreadingTray.Nearest(bowl.transform.position,BreadingStage.Wash);
        if(!tray)return false;
        if(!bowl.Beaten){notice="Hold M to beat the eggs before filling wash";return true;}
        if(tray.FreeCapacity<=.001f){notice="Egg wash tray is full";return true;}
        float accepted=tray.FillFromBowl(bowl);
        notice=accepted>.001f?$"Poured {accepted:0.0}g actual beaten egg into wash":"No egg wash transferred";
        return true;
    }
}
