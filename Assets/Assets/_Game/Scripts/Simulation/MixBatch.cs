using System;

// Mass-owning gameplay model. Times are compressed kitchen play, not a
// real-world cooking/safety guide. Each input and extraction is in grams.
public enum MixIngredient { Flour, Sugar, Milk, Acid, Water, Oil, Butter, White, Yolk }
public enum MixResult { Empty, Unmixed, Meringue, Dough, Mayonnaise, Hollandaise, Custard, BeatenEgg, Split, Curdled, Batter }
public sealed class MixBatch
{
    readonly float[] grams = new float[9];
    const float Eps=.001f;
    public const float Capacity=360f;
    public float Temperature { get; private set; }=20f;
    public float EggMixing { get; private set; }
    public float Aeration { get; private set; }
    public float Kneading { get; private set; }
    public float BatterMixing { get; private set; }
    public float Emulsion { get; private set; }
    public float Thickening { get; private set; }
    public float Damage { get; private set; }
    public float LooseFat { get; private set; }
    public float ShellWaste { get; private set; }
    public bool Split { get; private set; }
    public bool Curdled { get; private set; }
    public float this[MixIngredient ingredient] => grams[(int)ingredient];
    public float Mass { get { float sum=0; foreach(float g in grams)sum+=g;return sum; } }
    public float Room=>Math.Max(0,Capacity-Mass);
    static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    static float Clamp(float v,float a,float b)=>Math.Max(a,Math.Min(b,v));
    static float Unit(float v)=>Clamp(v,0,1);
    public float Add(MixIngredient ingredient,float request,float temperature=20f)
    {
        if ((int)ingredient<0||(int)ingredient>=grams.Length||!Finite(request)||!Finite(temperature)||request<=0)return 0;
        float old=Mass,accepted=Math.Min(Room,request);
        if(accepted<=0)return 0;
        grams[(int)ingredient]+=accepted;
        Temperature=(Temperature*old+Clamp(temperature,-5,200)*accepted)/(old+accepted);
        // Existing work is retained but diluted proportionally by new input.
        float keep=old/(old+accepted);
        Aeration*=keep;EggMixing*=keep;Kneading*=keep;BatterMixing*=keep;Thickening*=keep;
        if(ingredient==MixIngredient.Oil||ingredient==MixIngredient.Butter)LooseFat+=accepted;
        else Emulsion*=keep;
        return accepted;
    }
    public void AccountShell(float mass){if(Finite(mass)&&mass>0)ShellWaste+=mass;}
    public MixResult Candidate
    {
        get
        {
            if(Mass<Eps)return MixResult.Empty;
            float w=this[MixIngredient.White],y=this[MixIngredient.Yolk],f=this[MixIngredient.Flour],
                s=this[MixIngredient.Sugar],m=this[MixIngredient.Milk],a=this[MixIngredient.Acid],
                h=this[MixIngredient.Water],o=this[MixIngredient.Oil],b=this[MixIngredient.Butter];
            if(f>=1 && (h+.87f*m+.87f*w)/f>=.48f &&
                (h+.87f*m+.87f*w)/f<=.86f && (o+b)/f<=.35f && s/f<=.35f && a/f<=.15f)
                return MixResult.Dough;
            // Deliberately separate pourable flour+water batter from dough.
            // Recipe is plain flour and water, not disguised beaten eggs.
            if(f>=1 && h/f>=.95f && h/f<=2.1f && w+y+s+m+a+o+b<.000001f)
                return MixResult.Batter;
            if(w>=1 && y<.015f*w && f<.01f*w && m<.02f*w && h<.12f*w &&
                (o+b)<.005f*w && s/w>=.65f && s/w<=2.4f && a/w<=.15f)
                return MixResult.Meringue;
            if(y>=1 && w<.17f*y && f<.03f*y && m<.12f*y && h<.5f*y && s<.3f*y &&
                a/y>=.12f && a/y<=.8f)
            {
                if(o/y>=2 && o/y<=8 && b<.08f*y)return MixResult.Mayonnaise;
                if(b/y>=2 && b/y<=6 && o<.08f*y)return MixResult.Hollandaise;
            }
            if(y>=1 && m/y>=3 && m/y<=11 && s/y>=.45f && s/y<=2.7f && 
                w<.2f*y && f<.08f*y && (o+b)<.4f*y && a<.07f*y && h<.15f*m)
                return MixResult.Custard;
            if(w>1&&y>1&&f+s+m+a+h+o+b<(w+y)*.015f)return MixResult.BeatenEgg;
            return MixResult.Unmixed;
        }
    }
    public MixResult Result
    {
        get
        {
            if(Mass<Eps)return MixResult.Empty;
            if(Curdled)return MixResult.Curdled;
            if(Split)return MixResult.Split;
            MixResult c=Candidate;
            if(c==MixResult.Meringue&&Aeration>=.9f)return c;
            if(c==MixResult.Dough&&Kneading>=.9f)return c;
            if(c==MixResult.Batter&&BatterMixing>=.9f)return c;
            if(c==MixResult.Mayonnaise&&Emulsion>=.9f&&LooseFat<.5f)return c;
            if(c==MixResult.Hollandaise&&Emulsion>=.9f&&Thickening>=.65f&&LooseFat<.5f)return c;
            if(c==MixResult.Custard&&Thickening>=.9f)return c;
            if(c==MixResult.BeatenEgg&&EggMixing>=.9f)return c;
            return MixResult.Unmixed;
        }
    }
    public float Progress
    {
        get {
            switch(Candidate) {
                case MixResult.Meringue:return Aeration;
                case MixResult.Dough:return Kneading;
                case MixResult.Batter:return BatterMixing;
                case MixResult.Mayonnaise:return Emulsion;
                case MixResult.Hollandaise:return Math.Min(Emulsion,Thickening/.72f);
                case MixResult.Custard:return Thickening;
                case MixResult.BeatenEgg:return EggMixing;
                default:return 0;
            }
        }
    }
    public bool Finished=>(Result>=MixResult.Meringue&&Result<=MixResult.BeatenEgg)||Result==MixResult.Batter;
    public void Advance(float dt,float agitation,float surroundings=20f,bool heated=false)
    {
        if(!Finite(dt)||!Finite(agitation)||!Finite(surroundings)||dt<=0||Mass<=Eps)return;
        agitation=Clamp(agitation,0,2.4f);
        // Fixed small integration intervals limit frame-rate-dependent threshold
        // crossing. Thermal coupling uses an exponential update.
        dt=Math.Min(dt,2f);
        int n=(int)Math.Ceiling(dt/.025f);
        float step=dt/n;
        for(int i=0;i<n;i++)AdvanceStep(step,agitation,surroundings,heated);
    }
    void AdvanceStep(float dt,float speed,float surroundings,bool heated)
    {
        float thermal=heated?.22f*Math.Max(.45f,Math.Min(1.7f,140f/Mass)):.022f;
        Temperature+=(Clamp(surroundings,-5,200)-Temperature)*(1-(float)Math.Exp(-thermal*dt));
        float w=this[MixIngredient.White],y=this[MixIngredient.Yolk],f=this[MixIngredient.Flour],
            s=this[MixIngredient.Sugar],a=this[MixIngredient.Acid],b=this[MixIngredient.Butter],o=this[MixIngredient.Oil];
        var c=Candidate;
        if(Split||Curdled)return;
        if(w>=1 && y<.015f*w && (b+o)<.005f*w && f<.01f*w && Temperature<46)
        {
            if(speed>0)Aeration=Unit(Aeration+.054f*speed*dt);
            else if(c!=MixResult.Meringue)Aeration=Unit(Aeration-.012f*dt);
        }
        else Aeration=Unit(Aeration-.13f*dt);
        if(c==MixResult.BeatenEgg)EggMixing=Unit(EggMixing+.19f*speed*dt);
        if(c==MixResult.Dough)
            Kneading=Unit(Kneading+Math.Min(speed,1.35f)*.075f*dt);
        if(c==MixResult.Batter)BatterMixing=Unit(BatterMixing+Math.Min(speed,1.8f)*.16f*dt);

        // Egg yolk is the actual emulsifier. Fat loading above the emulsifier's
        // rate causes accumulating damage; adding a little and whisking can recover.
        bool emulsionBase=y>=1 && a/y>=.12f && a/y<=.8f && w<.17f*y && f<.03f*y
            && this[MixIngredient.Milk]<.12f*y && this[MixIngredient.Sugar]<.3f*y;
        bool butter=b>o;
        if(emulsionBase && b+o>Eps)
        {
            bool correctTemp=butter?Temperature>=38&&Temperature<=73:Temperature<38;
            if(correctTemp && speed>0)
            {
                float incorporated=Math.Min(LooseFat,y*.52f*speed*dt);
                LooseFat-=incorporated;
                float target=Unit(1-LooseFat/Math.Max(Eps,b+o));
                Emulsion=Math.Min(target,Unit(Emulsion+.12f*speed*dt));
            }
            float excess=Math.Max(0,LooseFat-y*1.35f)/Math.Max(y,1);
            if(excess>0) Damage+=excess*.055f*dt;
            else Damage=Math.Max(0,Damage-.06f*speed*dt);
            if(Damage>=1)Split=true;
            if(!butter&&Temperature>45)Damage+=(Temperature-45)*.012f*dt;
        }

        // Custard and hollandaise share gradual egg-protein thickening but
        // have different heat windows. Cold stirring alone cannot set them.
        if(c==MixResult.Custard||c==MixResult.Hollandaise)
        {
            bool holl=c==MixResult.Hollandaise;
            float start=holl?54f:70f, optimum=holl?64f:80f, fail=holl?73f:87f;
            float heat=Unit((Temperature-start)/(optimum-start));
            if(speed>0 && Temperature<fail)
                Thickening=Unit(Thickening+heat*Math.Min(1.5f,speed)*.105f*dt);
            if(Temperature>fail)
                Damage+=(Temperature-fail)*.04f*dt;
            else if(Temperature>optimum&&speed<.1f)
                Damage+=(Temperature-optimum)*.012f*dt;
            if(Damage>=1)Curdled=true;
        }
        else if(y>=1 && Temperature>90 && f<25)
        {
            Damage+=(Temperature-90)*.03f*dt;
            if(Damage>=1)Curdled=true;
        }
    }

    // Extract the same composition and physical state, never a recipe-sized
    // phantom amount. Scaling the source preserves every component and heat.
    public MixBatch Take(float requested)
    {
        if(!Finite(requested)||requested<=0||Mass<=Eps)return null;
        float fraction=Unit(requested/Mass);
        var portion=new MixBatch {
            Temperature=Temperature,Aeration=Aeration,EggMixing=EggMixing,Kneading=Kneading,BatterMixing=BatterMixing,Emulsion=Emulsion,
            Thickening=Thickening,Damage=Damage,Split=Split,Curdled=Curdled,
            LooseFat=LooseFat*fraction,ShellWaste=ShellWaste*fraction
        };
        for(int i=0;i<grams.Length;i++){portion.grams[i]=grams[i]*fraction;grams[i]-=portion.grams[i];}
        LooseFat-=portion.LooseFat;ShellWaste-=portion.ShellWaste;
        if(Mass<=Eps){Array.Clear(grams,0,grams.Length);Temperature=20;EggMixing=Aeration=Kneading=BatterMixing=Emulsion=Thickening=Damage=LooseFat=ShellWaste=0;Split=Curdled=false;}
        return portion;
    }
}
