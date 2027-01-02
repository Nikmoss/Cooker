using System;
using System.Collections.Generic;
using UnityEngine;

// A bounded set of real, extensive fond/residue patches on the pan floor.
// No edible mass is invented. These loads can only reach a plated dish after
// actual aqueous deglaze into a finite carrier or subsequent actual transfer.
public sealed class PanFlavorState
{
    const int MaxSpots=24;
    const float MergeRadius=.075f;
    readonly Pan pan;
    sealed class Spot
    {
        public Vector2 Local;
        public readonly FlavorLedger Ledger=new();
        public Spot(Vector2 local){Local=local;}
    }
    readonly List<Spot> spots=new();
    float nativeDissolveDebt;
    int describedRevision=-1;string description="";
    public PanFlavorState(Pan pan){this.pan=pan;}
    public int FondCount=>spots.Count;
    public int Revision{get;private set;}
    public string DescribeFond()
    {
        if(describedRevision==Revision)return description;
        describedRevision=Revision;
        var ledger=FondSnapshot();
        description=ledger.IsEmpty?"":$"Fond: {ledger.Describe(2)} ({FlavorLedger.Units(ledger.Total):0.0}u)";
        return description;
    }
    public FlavorLedger FondSnapshot()
    {
        var result=new FlavorLedger();
        foreach(var spot in spots)result.Receive(spot.Ledger);
        return result;
    }
    static double Strength(TasteLoad load)=>load.Sweet+load.Sour+load.Salty+load.Bitter+load.Umami+load.ChiliHeat+load.Richness;
    static float Distance(Vector2 a,Vector2 b)
    {
        float x=a.x-b.x,z=a.y-b.y;return (float)Math.Sqrt(x*x+z*z);
    }
    Vector2 Local(Vector3 world)
    {
        Vector3 p=pan.transform.InverseTransformPoint(world);
        return new Vector2(p.x,p.z);
    }
    bool Inside(Vector2 p)=>p.x*p.x+p.y*p.y<.48f*.48f;
    static float Radius(Spot p)=>Mathf.Clamp(.009f+(float)Math.Sqrt(Math.Max(0,Strength(p.Ledger.Total)))*.018f,.009f,.065f);
    public bool TryGetFondPatch(int i,out Vector2 center,out float radius,out float strength)
    {
        center=default;radius=strength=0;
        if(i<0||i>=spots.Count)return false;
        Spot p=spots[i];center=p.Local;radius=Radius(p);strength=(float)Strength(p.Ledger.Total);
        return true;
    }

    // Deep receive only; caller owns exact debit (already extracted new
    // browning or an exhausted liquid's retained residue). A bounded patch
    // count never loses the offered load: full arrays merge nearest spot.
    Spot SpotAt(Vector2 p)
    {
        Spot nearest=null;float best=float.PositiveInfinity;
        foreach(var spot in spots)
        {
            float dist=Distance(spot.Local,p);
            if(dist<best){best=dist;nearest=spot;}
        }
        if(nearest==null||best>MergeRadius&&spots.Count<MaxSpots)
        {
            nearest=new Spot(p);spots.Add(nearest);
        }
        return nearest;
    }
    public bool DepositFond(Vector3 worldPoint,FlavorLedger offered)
    {
        if(pan==null||offered==null||offered.IsEmpty)return false;
        Vector2 p=Local(worldPoint);
        if(!Inside(p))return false;
        SpotAt(p).Ledger.Receive(offered);Revision++;return true;
    }
    static float CompleteTrace(FlavorLedger ledger,float fraction)
    {
        if(fraction<=0)return 0;
        // Transfer rather than discard the final sub-micro unit. This lets
        // a genuinely deglazed patch disappear at exact conserved balance.
        return (Strength(ledger.Total)+ledger.Basis)*(1f-fraction)<.000001?1f:fraction;
    }

    // Called only for an actually hot, touching down-facing food side. The
    // food's own ledger subtracts a fraction of *new* generated browning load
    // before it appears as fond; previously burned crust never pays twice.
    public void ObserveCookedContact(FoodState food,int side,float beforeBrowning,LiquidData contact,float dt)
    {
        if(!CookerGameFlow.IsFreeCooking||!food||!food.data||!food.edible||food.data.canMelt||
           side<0||side>=6||dt<=0||!pan.OnBottom(food)||contact!=null&&(contact.keepsWet||pan.FatDepth>.012f)||
           !pan.Touches(food,side))return;
        float after=food.browning[side];
        if(after<=beforeBrowning+.000001f)return;
        float start=food.PhysicalProfile!=null?food.PhysicalProfile.browningStartTemperature:140f;
        if(food.surfaceTemp[side]<start)return;
        Vector3 point=food.transform.TransformPoint(FoodState.Sides[side]*.5f);
        if(!Inside(Local(point)))return;
        float grams=food.CookingFlavorBasisGrams*TasteCookingLedger.MassShare(food.transform.lossyScale,side);
        if(grams<=0)return;
        // A modest fraction stays on the metal. Immersed fat contact leaves
        // less adherent fond than a direct dry sear.
        float fraction=contact!=null?.10f:.20f;
        TasteLoad load=food.TasteCooking.ExtractFond(side,grams,beforeBrowning,after,food.data.tasteSavoryPotential,fraction);
        if(Strength(load)<=0)return;
        string id=string.IsNullOrEmpty(food.data.StableId)?"fond:legacy":"fond:"+food.data.StableId;
        SpotAt(Local(point)).Ledger.Add(id,load);Revision++;
    }

    // Actual compositional aqueous region only: its owning PanMixture
    // verifies reachable dissolved water/stock, then allows a bounded local
    // portion to deglaze. No arbitrary dry sink or remote flood.
    public bool Dissolve(Vector3 center,float localRadius,float maxFraction,FlavorLedger receiver)
    {
        if(receiver==null||maxFraction<=0||localRadius<=0||float.IsNaN(maxFraction)||float.IsInfinity(maxFraction)||
           float.IsNaN(localRadius)||float.IsInfinity(localRadius)||pan==null||!CookerGameFlow.IsFreeCooking)return false;
        Vector2 at=Local(center);
        if(!Inside(at))return false;
        var mixture=pan.GetComponent<PanMixture>();
        bool nativeWet=pan.HasWater&&pan.LocalWaterDepth(at.x,at.y)>Pan.VisibleFilmDepth;
        if(!nativeWet&&(!mixture||!mixture.HasAqueousCarrierAt(center)))return false;
        bool moved=false;
        for(int i=spots.Count-1;i>=0;i--)
        {
            Spot p=spots[i];float dist=Distance(p.Local,at),reach=localRadius+Radius(p);
            if(dist>=reach)continue;
            float fraction=Mathf.Clamp01(maxFraction*Mathf.Clamp01((reach-dist)/Mathf.Max(.015f,Radius(p))));
            if(fraction<=0)continue;
            var part=p.Ledger.Take(CompleteTrace(p.Ledger,fraction));
            if(part.IsEmpty)continue;
            receiver.Receive(part);moved=true;
            if(p.Ledger.IsEmpty)spots.RemoveAt(i);
        }
        if(moved)Revision++;
        return moved;
    }

    // Native water can directly deglaze only the spot that actual spatial
    // liquid depth reaches. Heat increases the rate; dry spots remain.
    public void DissolveNativeWater(float dt)
    {
        if(!CookerGameFlow.IsFreeCooking||pan==null||!pan.HasWater||spots.Count==0||dt<=0)
        {nativeDissolveDebt=0;return;}
        nativeDissolveDebt+=dt;if(nativeDissolveDebt<.08f)return;
        dt=nativeDissolveDebt;nativeDissolveDebt=0;
        float heat=Mathf.InverseLerp(30f,90f,pan.WaterTemperature);
        float rate=.12f+.68f*heat;
        bool moved=false;
        for(int i=spots.Count-1;i>=0;i--)
        {
            Spot p=spots[i];
            float depth=pan.LocalWaterDepth(p.Local.x,p.Local.y);
            if(depth<=Pan.VisibleFilmDepth)continue;
            float wet=Mathf.Clamp01(depth/.002f);
            float fraction=CompleteTrace(p.Ledger,1f-Mathf.Exp(-rate*Mathf.Lerp(.30f,1f,wet)*dt));
            var part=p.Ledger.Preview(fraction);
            if(part.IsEmpty)continue;
            Vector3 world=pan.transform.TransformPoint(new Vector3(p.Local.x,1f,p.Local.y));
            if(!pan.AcceptNativeFlavor(false,part,world))continue;
            p.Ledger.Take(fraction);moved=true;
            if(p.Ledger.IsEmpty)spots.RemoveAt(i);
        }
        if(moved)Revision++;
    }
}
