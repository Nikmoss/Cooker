using UnityEngine;

public enum BreadingStage { Flour, Wash, Crumbs, Batter }

// Dry flour, eggs, crumbs and batter ingredients retain separate ownership.
public readonly struct BreadingPortion
{
    public readonly float Flour, White, Yolk, Crumbs, BatterFlour, Water;
    public BreadingPortion(float flour,float white,float yolk,float crumbs,float batterFlour=0,float water=0)
    { Flour=flour;White=white;Yolk=yolk;Crumbs=crumbs;BatterFlour=batterFlour;Water=water; }
    public float Wash => White+Yolk;
    public float Batter => BatterFlour+Water;
    public float Grams => Flour+Wash+Crumbs+Batter;
    public BreadingPortion Scale(float fraction) => new BreadingPortion(
        Flour*fraction,White*fraction,Yolk*fraction,Crumbs*fraction,BatterFlour*fraction,Water*fraction);
}

[System.Serializable]
public sealed class BreadingModel
{
    // Proportional coating capacity per m² of the existing six-face proxy.
    public const float FlourDensity=85f, WashDensity=145f, CrumbDensity=170f, BatterDensity=190f;
    const float Epsilon=.000001f;
    [SerializeField] float[] flour = new float[6];
    [SerializeField] float[] white = new float[6];
    [SerializeField] float[] yolk = new float[6];
    [SerializeField] float[] crumbs = new float[6];
    [SerializeField] float[] flour2 = new float[6];
    [SerializeField] float[] white2 = new float[6];
    [SerializeField] float[] yolk2 = new float[6];
    [SerializeField] float[] batterFlour = new float[6];
    [SerializeField] float[] water = new float[6];

    public BreadingPortion Face(int side) => new BreadingPortion(flour[side]+flour2[side],
        white[side]+white2[side],yolk[side]+yolk2[side],crumbs[side],batterFlour[side],water[side]);
    public BreadingPortion Total
    {
        get
        {
            float f=0,w=0,y=0,c=0,b=0,h=0;
            for(int i=0;i<6;i++){var part=Face(i);f+=part.Flour;w+=part.White;y+=part.Yolk;c+=part.Crumbs;b+=part.BatterFlour;h+=part.Water;}
            return new BreadingPortion(f,w,y,c,b,h);
        }
    }

    public static float Area(Vector3 size,int side)
    {
        float x=Mathf.Abs(size.x),y=Mathf.Abs(size.y),z=Mathf.Abs(size.z);
        return side<2?x*z:side<4?y*z:x*y;
    }

    public static float Target(BreadingStage stage,Vector3 size,int side)
    {
        float density=stage==BreadingStage.Flour?FlourDensity:stage==BreadingStage.Wash?WashDensity:
            stage==BreadingStage.Crumbs?CrumbDensity:BatterDensity;
        return Area(size,side)*density;
    }

    public float Mass(BreadingStage stage,int side)
    {
        var face=Face(side);
        return stage==BreadingStage.Flour?face.Flour:stage==BreadingStage.Wash?face.Wash:
            stage==BreadingStage.Crumbs?face.Crumbs:face.Batter;
    }
    public float Coverage(BreadingStage stage,Vector3 size,int side) =>
        Mathf.Clamp01(Mass(stage,side)/Mathf.Max(Epsilon,Target(stage,size,side)));

    public float Coverage(BreadingStage stage,Vector3 size)
    {
        float area=0,covered=0;
        for(int i=0;i<6;i++){float a=Area(size,i);area+=a;covered+=a*Coverage(stage,size,i);}
        return covered/Mathf.Max(Epsilon,area);
    }

    float Ratio(float mass,BreadingStage stage,Vector3 size,int side) =>
        Mathf.Clamp01(mass/Mathf.Max(Epsilon,Target(stage,size,side)));
    float FirstWash(int side)=>white[side]+yolk[side];
    float SecondWash(int side)=>white2[side]+yolk2[side];
    float Batter(int side)=>batterFlour[side]+water[side];
    public float LayerCoverage(BreadingStage stage,Vector3 size,int side,int layer) =>
        stage==BreadingStage.Flour?Ratio(layer==2?flour2[side]:flour[side],stage,size,side):
        stage==BreadingStage.Wash?Ratio(layer==2?SecondWash(side):FirstWash(side),stage,size,side):
        layer==1?Coverage(stage,size,side):0f;

    // Outer visible dry flour after a wet first layer masks the underlying
    // sheen; a second wet layer replaces it again. Batter stays distinguishable.
    public float VisualFlour(Vector3 size,int side) => Ratio(
        flour2[side]>Epsilon?flour2[side]:flour[side],BreadingStage.Flour,size,side);
    public float VisualWash(Vector3 size,int side) =>
        flour2[side]>Epsilon?Ratio(SecondWash(side),BreadingStage.Wash,size,side):
        Ratio(FirstWash(side),BreadingStage.Wash,size,side);

    bool SecondLayer(BreadingStage stage,Vector3 size,int side) =>
        stage==BreadingStage.Flour?LayerCoverage(BreadingStage.Wash,size,side,1)>=.95f:
        stage==BreadingStage.Wash&&flour2[side]>Epsilon;
    public float AvailableCapacity(BreadingStage stage,Vector3 size,int side)
    {
        if(side<0||side>=6||crumbs[side]>Epsilon&&stage!=BreadingStage.Crumbs)return 0;
        float cap=Target(stage,size,side);
        if(stage==BreadingStage.Flour)
        {
            if(Batter(side)>Epsilon)return 0;
            if(FirstWash(side)>Epsilon)
                return SecondLayer(stage,size,side)&&SecondWash(side)<=Epsilon?Mathf.Max(0,cap-flour2[side]):0;
            return Mathf.Max(0,cap-flour[side]);
        }
        if(stage==BreadingStage.Wash)
        {
            if(Batter(side)>Epsilon)return 0;
            if(SecondLayer(stage,size,side))
                return Mathf.Max(0,cap*LayerCoverage(BreadingStage.Flour,size,side,2)-SecondWash(side));
            return Mathf.Max(0,cap*(.35f+.65f*LayerCoverage(BreadingStage.Flour,size,side,1))-FirstWash(side));
        }
        if(stage==BreadingStage.Batter)
            return FirstWash(side)+SecondWash(side)+flour2[side]>Epsilon?0:Mathf.Max(0,cap-Batter(side));
        // Crumbs adhere to the outermost wet layer, never to dry flour.
        float wet=flour2[side]>Epsilon?LayerCoverage(BreadingStage.Wash,size,side,2):
            Mathf.Max(LayerCoverage(BreadingStage.Wash,size,side,1),Coverage(BreadingStage.Batter,size,side));
        return Mathf.Max(0,cap*wet-crumbs[side]);
    }

    public float AvailableCapacity(BreadingStage stage,Vector3 size)
    {
        float sum=0;
        for(int i=0;i<6;i++)sum+=AvailableCapacity(stage,size,i);
        return sum;
    }

    static float OfferedMass(BreadingStage stage,BreadingPortion offered) =>
        stage==BreadingStage.Flour?offered.Flour:stage==BreadingStage.Wash?offered.Wash:
        stage==BreadingStage.Crumbs?offered.Crumbs:offered.Batter;
    public BreadingPortion Accept(BreadingStage stage,BreadingPortion offered,Vector3 size,int side)
    {
        if(offered.Flour<0||offered.White<0||offered.Yolk<0||offered.Crumbs<0||
           offered.BatterFlour<0||offered.Water<0)return default;
        float available=OfferedMass(stage,offered);
        float take=Mathf.Min(available,AvailableCapacity(stage,size,side));
        if(take<=Epsilon||float.IsNaN(take)||float.IsInfinity(take))return default;
        if(stage==BreadingStage.Flour)
        {
            if(SecondLayer(stage,size,side))flour2[side]+=take;else flour[side]+=take;
            return new BreadingPortion(take,0,0,0);
        }
        if(stage==BreadingStage.Wash)
        {
            float w=take*offered.White/available,y=take-w;
            if(SecondLayer(stage,size,side)){white2[side]+=w;yolk2[side]+=y;}
            else{white[side]+=w;yolk[side]+=y;}
            return new BreadingPortion(0,w,y,0);
        }
        if(stage==BreadingStage.Batter)
        {
            float f=take*offered.BatterFlour/available,h=take-f;
            batterFlour[side]+=f;water[side]+=h;
            return new BreadingPortion(0,0,0,0,f,h);
        }
        crumbs[side]+=take;return new BreadingPortion(0,0,0,take);
    }

    // Model-only aggregate helper for deterministic legacy whole-face tests;
    // live dipping always calls the overload with the actually contacting side.
    public BreadingPortion Accept(BreadingStage stage,BreadingPortion offered,Vector3 size)
    {
        float available=OfferedMass(stage,offered),cap=AvailableCapacity(stage,size);
        if(available<=Epsilon||cap<=Epsilon)return default;
        float remaining=Mathf.Min(available,cap),remainingCap=cap;
        float f=0,w=0,y=0,c=0,b=0,h=0;
        for(int i=0;i<6;i++)
        {
            float deficit=AvailableCapacity(stage,size,i);
            if(deficit<=Epsilon)continue;
            float take=Mathf.Min(deficit,remaining*deficit/Mathf.Max(Epsilon,remainingCap));
            var part=Accept(stage,offered.Scale(take/available),size,i);
            remaining-=part.Grams;remainingCap-=deficit;
            f+=part.Flour;w+=part.White;y+=part.Yolk;c+=part.Crumbs;b+=part.BatterFlour;h+=part.Water;
        }
        return new BreadingPortion(f,w,y,c,b,h);
    }

    // A cut creates a clean new face. Existing layers retain all component
    // grams, including second flour/wash and batter, in proportion to true area.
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
            result.flour2[i]=flour2[i]*share;result.white2[i]=white2[i]*share;
            result.yolk2[i]=yolk2[i]*share;result.batterFlour[i]=batterFlour[i]*share;result.water[i]=water[i]*share;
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

    public float AddFlour(float requested)=>Stage==BreadingStage.Flour?AddDry(requested):0f;
    public float AddDry(float requested)
    {
        if((Stage!=BreadingStage.Flour&&Stage!=BreadingStage.Crumbs)||requested<=0f||float.IsNaN(requested)||float.IsInfinity(requested))return 0f;
        float accepted=Mathf.Min(requested,FreeCapacity);dry+=accepted;return accepted;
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
        if(accepted.Flour<0f||accepted.White<0f||accepted.Yolk<0f||accepted.Crumbs<0f||accepted.Batter>0f)return false;
        BreadingPortion old=Contents;
        if(accepted.Flour>old.Flour+.0001f||accepted.White>old.White+.0001f||
           accepted.Yolk>old.Yolk+.0001f||accepted.Crumbs>old.Crumbs+.0001f)return false;
        dry=Mathf.Max(0f,dry-accepted.Flour-accepted.Crumbs);
        white=Mathf.Max(0f,white-accepted.White);yolk=Mathf.Max(0f,yolk-accepted.Yolk);
        if(Grams<=.000001f)Temperature=20f;
        return true;
    }
}
