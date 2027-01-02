using System;
using UnityEngine;

// Extensive historical browning flavor associated with original food faces.
// Cutting changes surface areas, not the chemistry of the already-cooked
// crust. New heat adds only incremental history beyond each inherited face.
[Serializable]
public sealed class TasteCookingLedger
{
    [SerializeField] double[] inheritedBitter=new double[6], inheritedUmami=new double[6];
    [SerializeField] float[] baselineBrowning=new float[6];
    [SerializeField] double[] fondBitter=new double[6],fondUmami=new double[6];
    [SerializeField] float[] fondObserved=new float[6];

    void EnsureFond()
    {
        if(fondBitter==null||fondBitter.Length!=6)fondBitter=new double[6];
        if(fondUmami==null||fondUmami.Length!=6)fondUmami=new double[6];
        if(fondObserved==null||fondObserved.Length!=6)fondObserved=new float[6];
    }

    public static float Area(Vector3 size,int side)
    {
        float x=Mathf.Abs(size.x),y=Mathf.Abs(size.y),z=Mathf.Abs(size.z);
        return side<2?x*z:side<4?y*z:x*y;
    }

    public static float MassShare(Vector3 size,int side)
    {
        float area=0;for(int i=0;i<6;i++)area+=Area(size,i);
        return area>.000001f?Area(size,side)/area:1f/6f;
    }

    static TasteLoad CookingFor(double grams,float browning,float savory)
    {
        double b=Mathf.Max(0,browning);
        return TasteLoad.Cooking(grams,Math.Min(1,b),Math.Max(0,(b-1)/.6),Mathf.Clamp01(savory));
    }

    public TasteLoad At(int side,double grams,float browning,float savory)
    {
        if(side<0||side>=6||grams<0)return default;
        EnsureFond();
        var now=CookingFor(grams,browning,savory);
        var before=CookingFor(grams,baselineBrowning[side],savory);
        return new TasteLoad(bitter:Math.Max(0,inheritedBitter[side]+Math.Max(0,now.Bitter-before.Bitter)-fondBitter[side]),
            umami:Math.Max(0,inheritedUmami[side]+Math.Max(0,now.Umami-before.Umami)-fondUmami[side]));
    }

    // Fond only comes from newly generated actual contact browning. The
    // same interval cannot be exported twice, and the exported load is
    // debited from the served food's own flavor history (no fake grams).
    public TasteLoad ExtractFond(int side,double grams,float beforeBrowning,float afterBrowning,float savory,float fraction)
    {
        if(side<0||side>=6||grams<=0||double.IsNaN(grams)||double.IsInfinity(grams)||
            float.IsNaN(beforeBrowning)||float.IsInfinity(beforeBrowning)||float.IsNaN(afterBrowning)||float.IsInfinity(afterBrowning)||
            float.IsNaN(savory)||float.IsInfinity(savory)||float.IsNaN(fraction)||float.IsInfinity(fraction)||fraction<=0)return default;
        EnsureFond();
        float start=Mathf.Max(Mathf.Max(beforeBrowning,baselineBrowning[side]),fondObserved[side]);
        if(afterBrowning<=start)return default;
        fondObserved[side]=afterBrowning;
        var before=CookingFor(grams,start,savory);var after=CookingFor(grams,afterBrowning,savory);
        var available=At(side,grams,afterBrowning,savory);float f=Mathf.Clamp01(fraction);
        double bitter=Math.Min(available.Bitter,Math.Max(0,after.Bitter-before.Bitter)*f);
        double umami=Math.Min(available.Umami,Math.Max(0,after.Umami-before.Umami)*f);
        fondBitter[side]+=bitter;fondUmami[side]+=umami;
        return new TasteLoad(bitter:bitter,umami:umami);
    }

    TasteCookingLedger Partition(float[] browning,Vector3 size,float mass,float savory,
        Func<int,float> share,int cutSide)
    {
        var next=new TasteCookingLedger();
        for(int side=0;side<6;side++)
        {
            if(side==cutSide)continue;
            var part=At(side,mass*MassShare(size,side),browning[side],savory).Scale(share(side));
            next.inheritedBitter[side]=part.Bitter;
            next.inheritedUmami[side]=part.Umami;
            next.baselineBrowning[side]=browning[side];
        }
        return next;
    }

    public TasteCookingLedger Slice(float[] browning,Vector3 size,float mass,float savory,
        int axis,float from,float to,int cutSide)
        =>Partition(browning,size,mass,savory,side=>TasteSeasoningLedger.FaceShare(side,axis,from,to,cutSide),cutSide);

    public TasteCookingLedger Fraction(float[] browning,Vector3 size,float mass,float savory,float fraction)
        =>Partition(browning,size,mass,savory,_=>Mathf.Clamp01(fraction),-1);
}
