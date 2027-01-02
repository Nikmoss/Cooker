using System;

// Mass-owning gameplay model. Times are compressed kitchen play, not a
// real-world cooking/safety guide. Each input and extraction is in grams.
public enum MixIngredient { Flour, Sugar, Milk, Acid, Water, Oil, Butter, White, Yolk, RenderedFat, Crumbs, Salt, Pepper, Chili, SolubleSolids }
public enum MixResult { Empty, Unmixed, Meringue, Dough, Mayonnaise, Hollandaise, Custard, BeatenEgg, Split, Curdled, Batter }
public sealed class MixBatch
{
    // Append-only ingredient IDs; all transfer/portion loops use this length.
    public const int IngredientCount=(int)MixIngredient.SolubleSolids+1;
    readonly float[] grams = new float[IngredientCount];
    public FlavorLedger ExtraFlavor{get;}=new FlavorLedger();
    const float Eps=.001f;
    public const float Capacity=360f;
    public float MaxCapacity {get;}
    public MixBatch(float capacity=Capacity)
    {
        MaxCapacity=Finite(capacity)&&capacity>0f?capacity:Capacity;
    }
    // Independent of recipe recognition: a plain fraction or arbitrary
    // mixed composition can heat, set, brown and lose free water.
    public float CookProgress {get;private set;}
    public float CookBrowning {get;private set;}
    public float EvaporatedWater {get;private set;}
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
    public float Room=>Math.Max(0,MaxCapacity-Mass);
    // Approximate specific sensible heat (J/g C); used for finite transfers
    // without changing the existing composition/work/recipe ledger.
    public static float SpecificHeat(MixIngredient ingredient)=>ingredient switch {
        MixIngredient.Water=>4.18f,MixIngredient.Acid=>3.9f,MixIngredient.Milk=>3.9f,
        MixIngredient.White=>3.65f,MixIngredient.Yolk=>3.0f,
        MixIngredient.Oil=>1.95f,MixIngredient.RenderedFat=>2.05f,MixIngredient.Butter=>2.45f,
        MixIngredient.Flour=>1.55f,MixIngredient.Sugar=>1.25f,MixIngredient.Salt=>.86f,
        MixIngredient.Crumbs=>1.75f,MixIngredient.SolubleSolids=>1.8f,_=>1.55f};
    public float HeatCapacity
    {
        get {float sum=0;for(int i=0;i<grams.Length;i++)sum+=grams[i]*SpecificHeat((MixIngredient)i);return sum;}
    }
    static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    static float Clamp(float v,float a,float b)=>Math.Max(a,Math.Min(b,v));
    static float Unit(float v)=>Clamp(v,0,1);
    public float Add(MixIngredient ingredient,float request,float temperature=20f)
    {
        if ((int)ingredient<0||(int)ingredient>=grams.Length||!Finite(request)||!Finite(temperature)||request<=0)return 0;
        float old=Mass,accepted=Math.Min(Room,request);
        if(accepted<=0)return 0;
        float oldHeat=HeatCapacity, addedHeat=accepted*SpecificHeat(ingredient);
        grams[(int)ingredient]+=accepted;
        Temperature=(Temperature*oldHeat+Clamp(temperature,-5,200)*addedHeat)/(oldHeat+addedHeat);
        // Existing work is retained but diluted proportionally by new input.
        float keep=old/(old+accepted);
        Aeration*=keep;EggMixing*=keep;Kneading*=keep;BatterMixing*=keep;Thickening*=keep;CookProgress*=keep;CookBrowning*=keep;
        if(ingredient==MixIngredient.Oil||ingredient==MixIngredient.Butter||ingredient==MixIngredient.RenderedFat)LooseFat+=accepted;
        else Emulsion*=keep;
        return accepted;
    }
    public void AccountShell(float mass){if(Finite(mass)&&mass>0)ShellWaste+=mass;}
    public bool OnlyEgg=>Mass>Eps&&Mass-this[MixIngredient.White]-this[MixIngredient.Yolk]<.0001f;
    public void BeatLegacy(float dt)
    {
        if(OnlyEgg&&Finite(dt)&&dt>0)
            EggMixing=Unit(EggMixing+dt/(1.6f+.55f*Mass/54f));
    }
    public bool Only(MixIngredient ingredient)=>Mass>Eps&&Mass-this[ingredient]<.0001f;
    public MixIngredient Dominant
    {
        get
        {
            int best=0;
            for(int i=1;i<grams.Length;i++)if(grams[i]>grams[best])best=i;
            return (MixIngredient)best;
        }
    }
    // A cold oil emulsion can retain the ordinary egg white rather than
    // requiring separation. Yolk still supplies the emulsifier, while a
    // realistic whole-egg white/yolk ratio and adequate oil are required.
    // Keep this path separate from the existing warm butter emulsion.
    static bool WholeEggMayoBase(float w,float y,float f,float s,float m,float a,float h,float b,float other)
        =>other<.001f&&y>=1f&&w>=.17f*y&&w<=2.5f*y&&
          f<.03f*y&&m<.12f*y&&h<.5f*y&&s<.3f*y&&
          a/y>=.12f&&a/y<=.8f&&b<.08f*y;

    public MixResult Candidate
    {
        get
        {
            if(Mass<Eps)return MixResult.Empty;
            float w=this[MixIngredient.White],y=this[MixIngredient.Yolk],f=this[MixIngredient.Flour],
                s=this[MixIngredient.Sugar],m=this[MixIngredient.Milk],a=this[MixIngredient.Acid],
                h=this[MixIngredient.Water],o=this[MixIngredient.Oil],b=this[MixIngredient.Butter];
            float other=this[MixIngredient.RenderedFat]+this[MixIngredient.Crumbs]+this[MixIngredient.SolubleSolids];
            if(other<.001f&&f>=1 && (h+.87f*m+.87f*w)/f>=.48f &&
                (h+.87f*m+.87f*w)/f<=.86f && (o+b)/f<=.35f && s/f<=.35f && a/f<=.15f)
                return MixResult.Dough;
            // Deliberately separate pourable flour+water batter from dough.
            // Recipe is plain flour and water, not disguised beaten eggs.
            if(other<.001f&&f>=1 && h/f>=.95f && h/f<=2.1f && w+y+s+m+a+o+b<.000001f)
                return MixResult.Batter;
            if(other<.001f&&w>=1 && y<.015f*w && f<.01f*w && m<.02f*w && h<.12f*w &&
                (o+b)<.005f*w && s/w>=.65f && s/w<=2.4f && a/w<=.15f)
                return MixResult.Meringue;
            if(other<.001f&&y>=1 && w<.17f*y && f<.03f*y && m<.12f*y && h<.5f*y && s<.3f*y &&
                a/y>=.12f && a/y<=.8f)
            {
                if(o/y>=2 && o/y<=8 && b<.08f*y)return MixResult.Mayonnaise;
                if(b/y>=2 && b/y<=6 && o<.08f*y)return MixResult.Hollandaise;
            }
            // The retained white brings water/protein, so the oil range
            // scales with both egg fractions for a lighter mayonnaise.
            if(WholeEggMayoBase(w,y,f,s,m,a,h,b,other)&&
                o>=2f*y+.65f*w&&o<=8f*y+1.5f*w)
                return MixResult.Mayonnaise;
            if(other<.001f&&y>=1 && m/y>=3 && m/y<=11 && s/y>=.45f && s/y<=2.7f &&
                w<.2f*y && f<.08f*y && (o+b)<.4f*y && a<.07f*y && h<.15f*m)
                return MixResult.Custard;
            if(other<.001f&&w>1&&y>1&&f+s+m+a+h+o+b<(w+y)*.015f)return MixResult.BeatenEgg;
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
        // Allow the same genuine cold oil incorporation/damage progression
        // while oil is being added to a whole egg. Do not wait until the
        // final ratio is reached, and do not broaden the warm butter path.
        bool wholeEggOil=!butter&&o>Eps&&WholeEggMayoBase(w,y,f,s,this[MixIngredient.Milk],
            a,this[MixIngredient.Water],b,this[MixIngredient.RenderedFat]+this[MixIngredient.Crumbs]+this[MixIngredient.SolubleSolids]);
        if((emulsionBase||wholeEggOil) && b+o>Eps)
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
        else if(y>=1 && Temperature>90 && f<25&&
            (this[MixIngredient.Milk]>1f||this[MixIngredient.Acid]>1f)&&(o+b)>1f)
        {
            Damage+=(Temperature-90)*.03f*dt;
            if(Damage>=1)Curdled=true;
        }
    }

    public void RecordCookedState(float temperature,float set,float browning)
    {
        if(Finite(temperature))Temperature=Clamp(temperature,-5f,200f);
        if(Finite(set))CookProgress=Math.Max(CookProgress,Unit(set));
        if(Finite(browning))CookBrowning=Math.Max(CookBrowning,Clamp(browning,0f,1.6f));
    }

    // A generic dissolved solid carrier (stock, future reductions, extracts)
    // remains as actual mass when water evaporates. Concentration determines
    // viscosity without an ingredient-specific recipe/state whitelist.
    public bool HasSolubleSolids=>this[MixIngredient.SolubleSolids]>Eps;
    public float SolubleConcentration=>Mass>Eps?this[MixIngredient.SolubleSolids]/Mass:0f;
    public float SauceViscosity=>HasSolubleSolids?Unit((SolubleConcentration-.045f)/.26f):0f;
    public float ReductionWaterRequest(float dt,float contactTemperature)
    {
        if(!HasSolubleSolids||!Finite(dt)||!Finite(contactTemperature)||dt<=0||Temperature<88f||contactTemperature<92f)return 0;
        float boiling=Unit((Temperature-88f)/12f);
        float heat=.75f+2.35f*Unit((contactTemperature-90f)/80f);
        return Math.Min(this[MixIngredient.Water],heat*boiling*dt);
    }
    // Caller has already paid actual latent heat from the hot contact.
    // Never evaporate flavor or dissolved solids alongside the water.
    public float EvaporateSauceWater(float accepted)
    {
        if(!HasSolubleSolids||!Finite(accepted)||accepted<=0)return 0f;
        float loss=Math.Min(this[MixIngredient.Water],accepted);
        grams[(int)MixIngredient.Water]-=loss;EvaporatedWater+=loss;return loss;
    }

    // Pan/other hot vessel integration. Use actual contact temperature and
    // composition, not recipe result. This is compressed gameplay chemistry.
    public void AdvanceCooking(float dt,float surroundings,float agitation,bool heated)
    {
        if(!Finite(dt)||!Finite(surroundings)||!Finite(agitation)||dt<=0||Mass<=Eps)return;
        // The wet bulk and the hot contacted surface are distinct. Water-
        // rich egg, milk and batter heat toward the boiling range; the
        // actual surrounding pan temperature still drives sear/caramel.
        float aqueous=this[MixIngredient.Water]+.87f*this[MixIngredient.Milk]+.87f*this[MixIngredient.White]+
            .5f*this[MixIngredient.Yolk]+.9f*this[MixIngredient.Acid]+.15f*this[MixIngredient.Butter];
        float wetRatio=aqueous/Math.Max(Eps,Mass);
        float bulk=heated&&wetRatio>.12f?Math.Min(surroundings,103f+Math.Max(0f,.30f-wetRatio)*90f):surroundings;
        Advance(dt,agitation,bulk,heated);
        if(!heated)return;
        float oldMass=Mass;
        float protein=this[MixIngredient.White]+this[MixIngredient.Yolk]+.11f*this[MixIngredient.Flour]+.035f*this[MixIngredient.Milk];
        float starch=this[MixIngredient.Flour]+this[MixIngredient.Crumbs];
        float sugar=this[MixIngredient.Sugar];
        float setting=Unit((Temperature-57f)/22f)*Unit((protein+starch)/Math.Max(1f,oldMass*.12f));
        float caramel=Unit((Temperature-120f)/45f)*Unit(sugar/Math.Max(1f,oldMass*.35f));
        float rate=.10f*Math.Max(setting,caramel);
        CookProgress=Unit(CookProgress+(1-CookProgress)*rate*dt);
        // Only free water evaporates from this compositional ledger. Milk,
        // egg and butter remain mass-bearing ingredients with their identity.
        float water=this[MixIngredient.Water];
        if(!HasSolubleSolids&&water>Eps&&Temperature>88f)
        {
            float loss=Math.Min(water,.45f*Unit((Temperature-88f)/22f)*dt);
            grams[(int)MixIngredient.Water]-=loss;EvaporatedWater+=loss;
        }
        float wet=Unit((this[MixIngredient.Water]+.87f*this[MixIngredient.Milk]+.87f*this[MixIngredient.White]+.5f*this[MixIngredient.Yolk])/Math.Max(1f,Mass));
        float brown=Unit((surroundings-125f)/70f)*Unit((Temperature-85f)/45f)*(1-.65f*wet);
        if(protein+starch+sugar>Eps)
            CookBrowning=Math.Min(1.6f,CookBrowning+.024f*brown*dt/(1+.5f*Math.Max(0,agitation)));
    }
    // Run after the actual contact heater has accounted for sensible and
    // latent exchange, so stock cannot scorch from an unattained target.
    public void AdvanceSauceScorch(float dt,float surroundings,float agitation)
    {
        if(!HasSolubleSolids||!Finite(dt)||!Finite(surroundings)||!Finite(agitation)||dt<=0)return;
        float dry=Unit((SolubleConcentration-.22f)/.42f);
        float scorch=Unit((surroundings-115f)/65f)*Unit((Temperature-88f)/32f)*dry;
        CookBrowning=Math.Min(1.6f,CookBrowning+.11f*scorch*dt/(1f+.65f*Math.Max(0,agitation)));
    }

    // Preview a proportional independent payload, preserving work, heat,
    // shell attribution and brown/set history without debiting the source.
    public MixBatch Preview(float requested)
    {
        if(!Finite(requested)||requested<=0||Mass<=Eps)return null;
        float fraction=Unit(requested/Mass);
        var portion=new MixBatch(Math.Max(MaxCapacity,Mass)) {
            Temperature=Temperature,Aeration=Aeration,EggMixing=EggMixing,Kneading=Kneading,BatterMixing=BatterMixing,Emulsion=Emulsion,
            Thickening=Thickening,Damage=Damage,Split=Split,Curdled=Curdled,
            LooseFat=LooseFat*fraction,ShellWaste=ShellWaste*fraction,
            CookProgress=CookProgress,CookBrowning=CookBrowning
        };
        for(int i=0;i<grams.Length;i++)portion.grams[i]=grams[i]*fraction;
        if(!ExtraFlavor.IsEmpty)portion.ExtraFlavor.Receive(ExtraFlavor.Preview(Mass*(1-fraction)<=Eps?1f:fraction));
        return portion;
    }

    // Accept the exact same proportional payload. The caller debits its source
    // only after this succeeds, so a full or blocked vessel cannot lose mass.
    public float Receive(MixBatch offered,float requested)
    {
        if(offered==null||ReferenceEquals(offered,this)||!Finite(requested)||requested<=0)return 0;
        var portion=offered.Preview(Math.Min(Room,requested));
        if(portion==null||portion.Mass<=Eps)return 0;
        float old=Mass,accepted=portion.Mass,total=old+accepted,keep=old/total,add=accepted/total;
        float oldHeat=HeatCapacity,addedHeat=portion.HeatCapacity;
        Temperature=(Temperature*oldHeat+portion.Temperature*addedHeat)/(oldHeat+addedHeat);
        Aeration=Aeration*keep+portion.Aeration*add;
        EggMixing=EggMixing*keep+portion.EggMixing*add;
        Kneading=Kneading*keep+portion.Kneading*add;
        BatterMixing=BatterMixing*keep+portion.BatterMixing*add;
        Emulsion=Emulsion*keep+portion.Emulsion*add;
        Thickening=Thickening*keep+portion.Thickening*add;
        CookProgress=CookProgress*keep+portion.CookProgress*add;
        CookBrowning=CookBrowning*keep+portion.CookBrowning*add;
        Damage=Damage*keep+portion.Damage*add;
        Split|=portion.Split;Curdled|=portion.Curdled;
        LooseFat+=portion.LooseFat;ShellWaste+=portion.ShellWaste;
        for(int i=0;i<grams.Length;i++)grams[i]+=portion.grams[i];
        ExtraFlavor.Receive(portion.ExtraFlavor);
        return accepted;
    }

    public float TransferTo(MixBatch receiver,float requested)
    {
        if(receiver==null||ReferenceEquals(receiver,this))return 0;
        float accepted=receiver.Receive(this,requested);
        if(accepted>0)Take(accepted);
        return accepted;
    }

    public MixBatch Take(float requested)
    {
        var portion=Preview(requested);
        if(portion==null)return null;
        float fraction=Unit(portion.Mass/Mass);
        if(!ExtraFlavor.IsEmpty)ExtraFlavor.Take(Mass-portion.Mass<=Eps?1f:fraction);
        for(int i=0;i<grams.Length;i++)grams[i]=Math.Max(0f,grams[i]-portion.grams[i]);
        LooseFat=Math.Max(0f,LooseFat-portion.LooseFat);ShellWaste=Math.Max(0f,ShellWaste-portion.ShellWaste);
        if(Mass<=Eps)
        {
            // Preview includes the complete flavor when the legacy
            // mass epsilon clears the last tiny residual carrier.
            ExtraFlavor.Clear();
            Array.Clear(grams,0,grams.Length);Temperature=20;EggMixing=Aeration=Kneading=BatterMixing=Emulsion=Thickening=Damage=LooseFat=ShellWaste=CookProgress=CookBrowning=0;
            Split=Curdled=false;
        }
        return portion;
    }
}
