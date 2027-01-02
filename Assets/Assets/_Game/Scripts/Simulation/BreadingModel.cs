using UnityEngine;

public enum BreadingStage { Flour, Wash, Crumbs }

// Edible coating and each constituent are explicit. Shell waste stays in the
// source EggMixModel ledger and is never part of wash or food coating.
public readonly struct BreadingPortion
{
    public readonly float Flour, White, Yolk, Crumbs;
    public BreadingPortion(float flour,float white,float yolk,float crumbs)
    { Flour=flour;White=white;Yolk=yolk;Crumbs=crumbs; }
    public float Wash => White+Yolk;
    public float Grams => Flour+Wash+Crumbs;
    public BreadingPortion Scale(float fraction) => new BreadingPortion(Flour*fraction,White*fraction,Yolk*fraction,Crumbs*fraction);
}

[System.Serializable]
public sealed class BreadingModel
{
    // Proportional coating capacity per m² of the existing six-face proxy.
    // These are compressed-gameplay tuning values, not real recipe quantities.
    public const float FlourDensity=85f, WashDensity=145f, CrumbDensity=170f;
    const float Epsilon=.000001f;
    [SerializeField] float[] flour = new float[6];
    [SerializeField] float[] white = new float[6];
    [SerializeField] float[] yolk = new float[6];
    [SerializeField] float[] crumbs = new float[6];

    public BreadingPortion Face(int side) => new BreadingPortion(flour[side],white[side],yolk[side],crumbs[side]);
    public BreadingPortion Total
    {
        get
        {
            float f=0,w=0,y=0,c=0;
            for(int i=0;i<6;i++){f+=flour[i];w+=white[i];y+=yolk[i];c+=crumbs[i];}
            return new BreadingPortion(f,w,y,c);
        }
    }

    public static float Area(Vector3 size,int side)
    {
        float x=Mathf.Abs(size.x),y=Mathf.Abs(size.y),z=Mathf.Abs(size.z);
        return side<2?x*z:side<4?y*z:x*y;
    }

    public static float Target(BreadingStage stage,Vector3 size,int side)
    {
        float density=stage==BreadingStage.Flour?FlourDensity:stage==BreadingStage.Wash?WashDensity:CrumbDensity;
        return Area(size,side)*density;
    }

    public float Mass(BreadingStage stage,int side) =>
        stage==BreadingStage.Flour?flour[side]:stage==BreadingStage.Wash?white[side]+yolk[side]:crumbs[side];

    public float Coverage(BreadingStage stage,Vector3 size,int side) =>
        Mathf.Clamp01(Mass(stage,side)/Mathf.Max(Epsilon,Target(stage,size,side)));

    public float Coverage(BreadingStage stage,Vector3 size)
    {
        float area=0,covered=0;
        for(int i=0;i<6;i++){float a=Area(size,i);area+=a;covered+=a*Coverage(stage,size,i);}
        return covered/Mathf.Max(Epsilon,area);
    }

    float Deficit(BreadingStage stage,Vector3 size,int side)
    {
        float cap=Target(stage,size,side);
        if(stage==BreadingStage.Flour)
        {
            // Flour is dusted first. It cannot retroactively repair a face
            // already wetted/crumbed, otherwise players could skip and undo.
            if(white[side]+yolk[side]+crumbs[side]>Epsilon)return 0;
        }
        else if(stage==BreadingStage.Wash)
        {
            if(crumbs[side]>Epsilon)return 0;
            // Direct egg adheres to raw protein/vegetables, but poorly.
            // Full flour gives full wash adhesion; skipping flour caps at 35%.
            cap*=.35f+.65f*Coverage(BreadingStage.Flour,size,side);
        }
        else
        {
            // Dry crumbs do not adhere by themselves. Partial wash supports
            // only its actual washed fraction of the surface.
            cap*=Coverage(BreadingStage.Wash,size,side);
        }
        return Mathf.Max(0,cap-Mass(stage,side));
    }

    public float AvailableCapacity(BreadingStage stage,Vector3 size)
    {
        float sum=0;
        for(int i=0;i<6;i++)sum+=Deficit(stage,size,i);
        return sum;
    }

    // Receive no more than both the finite source's offered constituent and
    // the actual adhesion capacity. Return the exact accepted constituents so
    // the supplying tray decrements only those grams.
    public BreadingPortion Accept(BreadingStage stage,BreadingPortion offered,Vector3 size)
    {
        float available=stage==BreadingStage.Flour?offered.Flour:
            stage==BreadingStage.Wash?offered.Wash:offered.Crumbs;
        float cap=AvailableCapacity(stage,size);
        if(available<=Epsilon||cap<=Epsilon)return default;
        if(stage==BreadingStage.Wash&&(offered.White<0||offered.Yolk<0))return default;
        float remaining=Mathf.Min(available,cap);
        float remainingCap=cap;
        float acceptedF=0,acceptedW=0,acceptedY=0,acceptedC=0;
        float whiteFraction=stage==BreadingStage.Wash?offered.White/available:0f;
        for(int i=0;i<6;i++)
        {
            float deficit=Deficit(stage,size,i);
            if(deficit<=Epsilon)continue;
            float take=Mathf.Min(deficit,remaining*deficit/Mathf.Max(Epsilon,remainingCap));
            take=Mathf.Min(take,remaining);
            remaining-=take;remainingCap-=deficit;
            if(stage==BreadingStage.Flour){flour[i]+=take;acceptedF+=take;}
            else if(stage==BreadingStage.Wash)
            {
                float w=take*whiteFraction,y=take-w;
                white[i]+=w;yolk[i]+=y;acceptedW+=w;acceptedY+=y;
            }
            else{crumbs[i]+=take;acceptedC+=take;}
        }
        return new BreadingPortion(acceptedF,acceptedW,acceptedY,acceptedC);
    }

    // A cut creates a clean new face. Its original exterior end belongs
    // wholly to the adjacent surviving piece; parallel old faces are divided
    // by their true area ratio. Total layer grams are therefore conserved.
    public BreadingModel Slice(int axis,float from,float to,int cutSide)
    {
        var result=new BreadingModel();
        float ratio=Mathf.Clamp01(to-from);
        for(int i=0;i<6;i++)
        {
            if(i==cutSide)continue;
            int faceAxis=i<2?1:i<4?0:2;
            bool negative=i==1||i==2||i==5;
            float share=faceAxis!=axis?ratio:
                negative?(from<=-.499999f?1f:0f):(to>=.499999f?1f:0f);
            result.flour[i]=flour[i]*share;result.white[i]=white[i]*share;
            result.yolk[i]=yolk[i]*share;result.crumbs[i]=crumbs[i]*share;
        }
        return result;
    }
}

// Finite, stationary breading tray. No generated edible mass. Only the
// wash accepts actual beaten contents from the egg bowl.
public sealed class BreadingInventory
{
    public const float WashCapacity=162f;
    public BreadingStage Stage { get; }
    public float Capacity { get; }
    float dry,white,yolk;
    public float Temperature { get; private set; }=20f;
    public float Grams=>dry+white+yolk;
    public float FreeCapacity=>Mathf.Max(0f,Capacity-Grams);
    public BreadingPortion Contents=>new BreadingPortion(
        Stage==BreadingStage.Flour?dry:0f,white,yolk,Stage==BreadingStage.Crumbs?dry:0f);

    public BreadingInventory(BreadingStage stage,float stock)
    {
        Stage=stage;
        Capacity=stage==BreadingStage.Wash?WashCapacity:Mathf.Max(0f,stock);
        dry=stage==BreadingStage.Wash?0f:Capacity;
    }

    public float AddFlour(float requested)
    {
        if(Stage!=BreadingStage.Flour || requested<=0f || float.IsNaN(requested)||float.IsInfinity(requested))return 0f;
        float accepted=Mathf.Min(requested,FreeCapacity);
        dry+=accepted;
        return accepted;
    }

    public bool CanAcceptWash(EggCookingModel batch) =>
        Stage==BreadingStage.Wash && batch!=null && batch.Form==EggForm.Beaten &&
        batch.WhiteGrams>=0f && batch.YolkGrams>=0f && batch.EdibleGrams>.000001f &&
        batch.EdibleGrams<=FreeCapacity+.0001f &&
        batch.ShellGrams<=.000001f && batch.DiscardedShellGrams<=.000001f;

    public bool AddWash(EggCookingModel batch)
    {
        if(!CanAcceptWash(batch))return false;
        float old=Grams;
        white+=batch.WhiteGrams;yolk+=batch.YolkGrams;
        Temperature=(Temperature*old+batch.Temperature*batch.EdibleGrams)/Grams;
        return true;
    }

    public BreadingPortion Preview(float requested)
    {
        if(requested<=0f||Grams<=.000001f)return default;
        return Contents.Scale(Mathf.Min(1f,requested/Grams));
    }

    public bool Commit(BreadingPortion accepted)
    {
        if(accepted.Flour<0f||accepted.White<0f||accepted.Yolk<0f||accepted.Crumbs<0f)return false;
        BreadingPortion old=Contents;
        if(accepted.Flour>old.Flour+.0001f||accepted.White>old.White+.0001f||
           accepted.Yolk>old.Yolk+.0001f||accepted.Crumbs>old.Crumbs+.0001f)return false;
        dry=Mathf.Max(0f,dry-accepted.Flour-accepted.Crumbs);
        white=Mathf.Max(0f,white-accepted.White);yolk=Mathf.Max(0f,yolk-accepted.Yolk);
        if(Grams<=.000001f)Temperature=20f;
        return true;
    }
}
