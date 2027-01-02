using UnityEngine;

// The original cube renderer and collider define thermal contact and cutting.
// Only the presentation mesh changes. It owns no colliders and no food mass.
[RequireComponent(typeof(FoodState))]
public class FoodVisual : MonoBehaviour
{
    FoodState food;
    Mesh mesh;
    MeshRenderer art;
    MaterialPropertyBlock block;
    SteakCrustRelief steakRelief;
    [Tooltip("A/B visual mesh relief only; physics and crust scoring stay untouched.")]
    public bool steakGeometryRelief = true;
    public float VisualReliefMetres => steakRelief?.MaxDisplacementMetres ?? 0f;
    public int VisualReliefUpdates => steakRelief?.UpdateCount ?? 0;
    public float VisualReliefFactor => steakRelief?.AppliedFactor ?? 0f;
    readonly Color[] previous = new Color[6];
    readonly Color[] previousFat = new Color[6];
    readonly float[] previousSmoothness = new float[6];
    readonly float[] previousFatSmoothness = new float[6];
    readonly float[] previousBand = new float[6];
    readonly float[] previousBrowning = new float[6];
    readonly float[] previousOilFilm = new float[6];
    readonly float[] previousCoatingSet = new float[6];
    int previousCoatingRevision=-1;
    float previousFatRemaining = -1f;
    Vector3 previousDimensions;
    float nextPaint;
    bool first = true;

    void Start()
    {
        food = GetComponent<FoodState>();
        if (food.data == null) return;
        mesh = FoodArtMesh.Build(food, .065f, food.data.Appearance,food.data.appearanceProfile);
        if(!food.data.appearanceProfile&&food.data.Appearance==FoodAppearance.Steak&&!food.data.canMelt)
            steakRelief=new SteakCrustRelief(mesh,food.FatMaskMin,food.FatMaskSize);

        var go = new GameObject("Cooker Food Art");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        art = go.AddComponent<MeshRenderer>();
        var mat = KitchenPropsArt.FoodMaterial(food.data);
        art.sharedMaterials = new[] { mat,mat,mat,mat,mat,mat };
        GetComponent<Renderer>().enabled = false;
        block = new MaterialPropertyBlock();
        Paint();
        steakRelief?.Refresh(food.browning,food.transform.lossyScale,steakGeometryRelief);
    }

    void Update()
    {
        // Material state changes much more slowly than a rendered frame.
        // Throttle uploads, especially when 16 individual fries are cooking.
        if (art != null && Time.unscaledTime >= nextPaint)
        {
            nextPaint = Time.unscaledTime + .075f;
            Paint();
            // The helper caches base topology and only uploads geometry after
            // meaningful browning/size change. No per-frame random displacement.
            steakRelief?.Refresh(food.browning,food.transform.lossyScale,steakGeometryRelief);
        }
    }

    static Color MeatInterior(float temp)
    {
        Color raw = new Color(.55f,.115f,.15f);
        Color rare = new Color(.66f,.195f,.215f);
        Color pink = new Color(.68f,.24f,.255f);
        Color medium = new Color(.66f,.40f,.35f);
        Color gray = new Color(.53f,.39f,.32f);
        if (temp<48) return Color.Lerp(raw,rare,Mathf.InverseLerp(30,48,temp));
        if (temp<58) return Color.Lerp(rare,pink,Mathf.InverseLerp(48,58,temp));
        if (temp<65) return Color.Lerp(pink,medium,Mathf.InverseLerp(58,65,temp));
        return Color.Lerp(medium,gray,Mathf.InverseLerp(65,75,temp));
    }

    static Color IngredientDoneness(IngredientData d, float temp)
    {
        if (temp < d.midTemp)
            return Color.Lerp(d.raw, d.mid, Mathf.InverseLerp(30f, d.midTemp, temp));
        return Color.Lerp(d.mid, d.cooked, Mathf.InverseLerp(d.midTemp, d.doneTemp, temp));
    }

    static float ShaderFoodKind(FoodAppearance appearance)
    {
        switch (appearance)
        {
            case FoodAppearance.Steak: return 0f;
            case FoodAppearance.Potato: return 1f;
            case FoodAppearance.ChickenBreast: return 2f;
            case FoodAppearance.Salmon: return 3f;
            case FoodAppearance.Carrot: return 4f;
            case FoodAppearance.Onion: return 5f;
            default: return 1f;
        }
    }

    static bool ColorChanged(Color a,Color b) =>
        (a-b).maxColorComponent > .003f || (b-a).maxColorComponent > .003f;

    void Paint()
    {
        var d = food.data;
        FoodAppearance appearance = d.Appearance;
        var profile=d.appearanceProfile;
        bool meat = !profile&&appearance == FoodAppearance.Steak;
        bool potato = !profile&&appearance == FoodAppearance.Potato;
        bool organic = !d.canMelt;
        bool additional = organic && !meat && !potato;
        float core = food.DonenessCore;
        bool renderFat = meat && food.HasRenderableFat;
        float remainingFat = renderFat ? Mathf.Clamp01(food.RemainingFatFraction) : 0f;
        Vector3 dimensions=food.transform.lossyScale;
        var coating=food.GetComponent<BreadingCoating>();
        var arbitrary=food.GetComponent<SurfaceMixtureCoating>();
        int coatingRevision=(coating?coating.Revision:0)+(arbitrary?arbitrary.Revision:0);
        Vector4 bandA = new Vector4(food.GrayBandDepth(0),food.GrayBandDepth(1),food.GrayBandDepth(2),food.GrayBandDepth(3));
        Vector4 bandB = new Vector4(food.GrayBandDepth(4),food.GrayBandDepth(5),0,0);
        Vector4 crustA=new Vector4(food.browning[0],food.browning[1],food.browning[2],food.browning[3]);
        Vector4 crustB=new Vector4(food.browning[4],food.browning[5],0,0);
        bool globalChanged = first || (dimensions-previousDimensions).sqrMagnitude > .00000016f ||
                             Mathf.Abs(previousFatRemaining-remainingFat)>.001f ||
                             previousCoatingRevision!=coatingRevision;
        if (organic)
            for(int i=0;i<6;i++)
                globalChanged |= Mathf.Abs(previousBand[i]-food.GrayBandDepth(i))>.00012f ||
                                 Mathf.Abs(previousBrowning[i]-food.browning[i])>.015f;

        Color raw=meat?MeatInterior(20):potato?new Color(.97f,.92f,.78f):d.raw;
        Color cooked=meat?new Color(.56f,.40f,.32f):potato?new Color(.96f,.86f,.57f):d.cooked;
        Color inner=meat?MeatInterior(core):additional?IngredientDoneness(d,core):
            Color.Lerp(raw,cooked,Mathf.InverseLerp(40,95,core));

        for(int i=0;i<6;i++)
        {
            float peak=food.DonenessSurface(i);
            float b=food.browning[i];
            float adjacent=0f;
            for(int j=0;j<6;j++)if(j!=i && j!=(i^1))adjacent=Mathf.Max(adjacent,food.browning[j]);
            // Side faces that have not directly touched the pan still warm
            // from the hot interior and adjacent seared faces. Show denatured
            // lean flesh there, but do not grant any extra gameplay crust.
            float appearancePeak=meat && !food.isCut[i] ?
                Mathf.Max(peak,core+9f*Mathf.Clamp01(adjacent)):peak;
            Color surface=additional?IngredientDoneness(d,appearancePeak):
                Color.Lerp(raw,cooked,Mathf.InverseLerp(meat?40:50,meat?70:95,appearancePeak));
            Color color=food.isCut[i]?inner:surface;
            color=Color.Lerp(color,cooked,Mathf.Clamp01(food.surface[i]));
            float smoothness=profile?Mathf.Lerp(profile.drySmoothness,profile.wetSmoothness,Mathf.Clamp01(food.moisture[i])):
                Mathf.Lerp(meat?.33f:.20f,meat?.56f:.43f,Mathf.Clamp01(food.moisture[i]));
            if(!organic)
            {
                color=b<.5f?Color.Lerp(color,d.golden,b/.5f):
                    b<1?Color.Lerp(d.golden,d.browned,(b-.5f)/.5f):
                    Color.Lerp(d.browned,new Color(.055f,.036f,.024f),Mathf.InverseLerp(1,1.65f,b));
            }
            float fatHeat=Mathf.Max(Mathf.InverseLerp(30,82,food.isCut[i]?Mathf.Max(core,peak):appearancePeak),
                renderFat?(1f-remainingFat)*.90f:0f);
            Color fatColor=Color.Lerp(new Color(.96f,.90f,.76f),new Color(.75f,.53f,.31f),fatHeat);
            fatColor=Color.Lerp(fatColor,new Color(.57f,.30f,.11f),Mathf.InverseLerp(.25f,.85f,b));
            fatColor=Color.Lerp(fatColor,new Color(.25f,.105f,.035f),Mathf.InverseLerp(.85f,1.65f,b));
            float fatSmoothness=Mathf.Lerp(.38f,.76f,fatHeat)-.23f*Mathf.InverseLerp(.65f,1.65f,b);
            float film=food.VisualOilFilm(i);
            float set=coating?Mathf.InverseLerp(51f,86f,peak):0f;
            bool faceChanged=ColorChanged(color,previous[i]) || Mathf.Abs(previousSmoothness[i]-smoothness)>.005f ||
                Mathf.Abs(previousCoatingSet[i]-set)>.01f ||
                Mathf.Abs(previousOilFilm[i]-film)>.015f ||
                (meat && (ColorChanged(fatColor,previousFat[i]) ||
                Mathf.Abs(previousFatSmoothness[i]-fatSmoothness)>.005f));
            if(!globalChanged && !faceChanged)continue;

            block.Clear();
            block.SetColor("_BaseColor",color);
            block.SetFloat("_Smoothness",smoothness);
            if(organic)
            {
                block.SetFloat("_FoodKind",profile?6f:ShaderFoodKind(appearance));
                block.SetFloat("_FaceCut",food.isCut[i]?1f:0f);
                block.SetFloat("_FaceIndex",i);
                block.SetFloat("_Browning",b);
                block.SetFloat("_OilSheen",film);
                block.SetVector("_Breading",coating?new Vector4(
                    coating.VisualFlour(i),coating.VisualWash(i),
                    coating.Coverage(BreadingStage.Crumbs,i),set):Vector4.zero);
                block.SetFloat("_BatterCoverage",coating?coating.Coverage(BreadingStage.Batter,i):0f);
                block.SetFloat("_MixtureCoat",arbitrary?arbitrary.Coverage(dimensions,i):0f);
                block.SetColor("_MixtureColor",arbitrary?arbitrary.Color(i):Color.white);
                block.SetFloat("_MixtureWetness",arbitrary?arbitrary.Wetness(i):0f);
                block.SetFloat("_DoubleCoat",coating?Mathf.Max(
                    coating.Model.LayerCoverage(BreadingStage.Flour,food.transform.lossyScale,i,2),
                    coating.Model.LayerCoverage(BreadingStage.Wash,food.transform.lossyScale,i,2)):0f);
                block.SetVector("_BandDepthA",bandA);
                block.SetVector("_BandDepthB",bandB);
                block.SetVector("_CrustA",crustA);
                block.SetVector("_CrustB",crustB);
                block.SetVector("_Dimensions",new Vector4(dimensions.x,dimensions.y,dimensions.z,0));
                block.SetColor("_SkinColor",profile?Color.Lerp(profile.rawSkin,profile.cookedSkin,Mathf.InverseLerp(d.midTemp,d.doneTemp,peak)):additional ?
                    Color.Lerp(d.skin, Color.Lerp(d.skin,d.browned,.55f), Mathf.InverseLerp(60,150,peak)) :
                    Color.Lerp(new Color(.66f,.49f,.335f),new Color(.51f,.35f,.21f),Mathf.InverseLerp(50,130,peak)));
                block.SetColor("_GoldenColor",d.golden);
                block.SetColor("_BrownedColor",d.browned);
                block.SetColor("_FatColor",fatColor);
                block.SetFloat("_FatSmoothness",fatSmoothness);
                block.SetFloat("_FatRemaining",remainingFat);
                block.SetFloat("_FatEnabled",renderFat?1f:0f);
                block.SetVector("_FatMaskMin",food.FatMaskMin);
                block.SetVector("_FatMaskSize",food.FatMaskSize);
            }
            art.SetPropertyBlock(block,i);
            previous[i]=color;
            previousSmoothness[i]=smoothness;
            previousFat[i]=fatColor;
            previousFatSmoothness[i]=fatSmoothness;
            previousOilFilm[i]=film;
            previousCoatingSet[i]=set;
        }
        if(globalChanged)
        {
            for(int i=0;i<6;i++) { previousBand[i]=food.GrayBandDepth(i);previousBrowning[i]=food.browning[i]; }
            previousDimensions=dimensions;
            previousCoatingRevision=coatingRevision;
            previousFatRemaining=remainingFat;
        }
        first=false;
    }

    void OnDestroy()
    {
        if(mesh != null) Destroy(mesh);
    }
}
