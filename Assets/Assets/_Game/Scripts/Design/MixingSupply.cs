using UnityEngine;

// All placement belongs to the kitchen installer; these methods take actual
// collider centres. The countertop mixer is intentionally fixed in place.
public static class MixingSupply
{
    public static readonly Vector3 BowlSize=new Vector3(.22f,.068f,.22f);
    public static readonly Vector3 JarSize=new Vector3(.075f,.105f,.075f);
    public static readonly Vector3 MixerSize=new Vector3(.25f,.025f,.24f);
    public static MixBowl SpawnBowl(Vector3 center)
    {
        var root=Root("General mixing bowl",center,BowlSize);
        root.AddComponent<Grabbable>();return root.AddComponent<MixBowl>();
    }
    public static MixJar SpawnJar(Vector3 center,MixIngredient ingredient,float grams,float temperature=20f)
    {
        var root=Root(ingredient.ToString(),center,JarSize);
        root.AddComponent<Grabbable>();
        var jar=root.AddComponent<MixJar>();jar.Configure(ingredient,grams,temperature);return jar;
    }
    public static MixJar SpawnBlendJar(Vector3 center,LiquidBlendProfile profile)
    {
        if(!profile)return null;
        var root=Root(profile.displayName,center,JarSize);root.AddComponent<Grabbable>();
        var jar=root.AddComponent<MixJar>();if(jar.ConfigureBlend(profile))return jar;
        root.SetActive(false);Object.Destroy(root);return null;
    }
    public static StandMixer SpawnMixer(Vector3 center)
    {
        var root=Root("Stand mixer",center,MixerSize);
        var body=root.GetComponent<Renderer>();
        var steel=EggVisual.CreateMaterial("Mixer steel",new Color(.43f,.47f,.49f),.52f,.75f);
        var enamel=EggVisual.CreateMaterial("Mixer casing",new Color(.16f,.31f,.30f),.54f,.20f);
        var rubber=EggVisual.CreateMaterial("Mixer controls",new Color(.13f,.15f,.14f),.3f);
        var light=EggVisual.CreateMaterial("Mixer status",new Color(.2f,.25f,.17f),.67f);
        body.sharedMaterial=steel;
        // The narrow stand and head are behind the bowl, with the beater
        // centred above it. Only the flat docking base is physical support.
        Transform unit=new GameObject("Mixer visual").transform;
        unit.SetParent(root.transform,false);
        unit.localScale=new Vector3(1/MixerSize.x,1/MixerSize.y,1/MixerSize.z);
        Part(unit,"Upright",PrimitiveType.Cube,new Vector3(0,.14f,.104f),new Vector3(.074f,.28f,.042f),enamel);
        Part(unit,"Motor",PrimitiveType.Cube,new Vector3(0,.26f,.047f),new Vector3(.10f,.068f,.16f),enamel);
        Part(unit,"Motor cap",PrimitiveType.Sphere,new Vector3(0,.26f,-.030f),new Vector3(.102f,.069f,.075f),enamel);
        Part(unit,"Speed dial",PrimitiveType.Sphere,new Vector3(.05f,.26f,.060f),new Vector3(.02f,.034f,.034f),rubber);
        Part(unit,"Status light",PrimitiveType.Sphere,new Vector3(0,.265f,-.068f),new Vector3(.013f,.013f,.006f),light);
        var beater=new GameObject("Rotating beater").transform;
        beater.SetParent(unit,false);beater.localPosition=new Vector3(0,.145f,0);
        Part(beater,"Shaft",PrimitiveType.Cylinder,new Vector3(0,.015f,0),new Vector3(.016f,.085f,.016f),steel);
        for(int i=0;i<4;i++)
        {
            var wire=Part(beater,"Beater wire",PrimitiveType.Cube,new Vector3(0,-.075f,0),new Vector3(.075f,.004f,.007f),steel);
            wire.localRotation=Quaternion.AngleAxis(i*45f,Vector3.up)*Quaternion.AngleAxis(20f,Vector3.forward);
        }
        var mixer=root.AddComponent<StandMixer>();mixer.Configure(beater,light);return mixer;
    }
    static GameObject Root(string name,Vector3 center,Vector3 size)
    {
        GameObject go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name=name;go.transform.SetPositionAndRotation(center,Quaternion.identity);go.transform.localScale=size;
        return go;
    }
    public static Transform Part(Transform parent,string name,PrimitiveType shape,Vector3 pos,Vector3 scale,Material material)
    {
        var go=GameObject.CreatePrimitive(shape);go.name=name;
        go.GetComponent<Collider>().enabled=false;Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=scale;
        go.GetComponent<Renderer>().sharedMaterial=material;return go.transform;
    }
    public static Color IngredientColor(MixIngredient ingredient)
    {
        switch(ingredient)
        {
            case MixIngredient.Flour:return new Color(.86f,.83f,.72f);
            case MixIngredient.Sugar:return new Color(.98f,.97f,.92f);
            case MixIngredient.Milk:return new Color(.93f,.96f,.96f);
            case MixIngredient.Acid:return new Color(.86f,.91f,.35f);
            case MixIngredient.Water:return new Color(.52f,.76f,.86f);
            case MixIngredient.Oil:return new Color(.85f,.71f,.22f);
            case MixIngredient.Butter:return new Color(.98f,.79f,.25f);
            case MixIngredient.White:return new Color(.82f,.91f,.85f);
            case MixIngredient.RenderedFat:return new Color(.91f,.75f,.39f);
            case MixIngredient.Crumbs:return new Color(.72f,.50f,.27f);
            case MixIngredient.Salt:return new Color(.98f,.97f,.92f);
            case MixIngredient.Pepper:return new Color(.20f,.17f,.12f);
            case MixIngredient.Chili:return new Color(.82f,.16f,.055f);
            case MixIngredient.SolubleSolids:return new Color(.43f,.235f,.095f);
            default:return new Color(1f,.50f,.05f);
        }
    }
    public static Color ResultColor(MixResult result)
    {
        switch(result)
        {
            case MixResult.Meringue:return new Color(.99f,.98f,.92f);
            case MixResult.Dough:return new Color(.88f,.76f,.55f);
            case MixResult.Batter:return new Color(.94f,.87f,.71f);
            case MixResult.Mayonnaise:return new Color(.99f,.91f,.60f);
            case MixResult.Hollandaise:return new Color(.99f,.76f,.24f);
            case MixResult.Custard:return new Color(.98f,.86f,.48f);
            case MixResult.Split:return new Color(.83f,.64f,.18f);
            case MixResult.Curdled:return new Color(.80f,.58f,.29f);
            default:return new Color(.82f,.79f,.58f);
        }
    }
    public static bool TryFreeCupNear(MixBowl bowl,out Vector3 center)
        =>TryFreeCupNear(bowl.transform.position,out center);

    public static bool TryFreeCupNear(Vector3 p,out Vector3 center)
    {
        // Try eight real nearby supports. If blocked, retain the intact egg
        // instead of dropping a residual cup through geometry.
        for(int ring=1;ring<=3;ring++)
        for(int i=0;i<16;i++)
        {
            float angle=i*Mathf.PI/8f;
            Vector3 dest=p+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(.15f+.045f*ring);
            if(TrySupportedCenter(dest,JarSize,false,out center))return true;
        }
        center=Vector3.zero;return false;
    }
    public static bool TrySupportedCenter(Vector3 desired,Vector3 size,bool allowPlate,out Vector3 center,Collider requiredSupport=null)
    {
        center=desired;
        Collider support=null;float height=0;
        Physics.SyncTransforms();
        for(int i=0;i<5;i++)
        {
            Vector3 offset=i==0?Vector3.zero:new Vector3((i%2==0?1:-1)*size.x*.44f,0,
                (i<=2?1:-1)*size.z*.44f);
            Vector3 ray=desired+offset;ray.y=2.5f;
            if(!Physics.Raycast(ray,Vector3.down,out RaycastHit hit,5f,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))return false;
            if(hit.collider.GetComponentInParent<Grabbable>()||hit.collider.GetComponentInParent<Pan>()||
               hit.collider.GetComponentInParent<StandMixer>()||!allowPlate&&hit.collider.GetComponentInParent<Plate>())return false;
            if(i==0){support=hit.collider;height=hit.point.y;if(requiredSupport&&support!=requiredSupport)return false;}
            else if(support!=hit.collider||Mathf.Abs(height-hit.point.y)>.008f)return false;
        }
        // Avoid placing on ground or an invisible surface far below the bench.
        if(height<.015f)return false;
        center.y=height+size.y*.5f;
        if(KitchenOven.BlocksPlacement(center,size*.5f))return false;
        foreach(var col in Physics.OverlapBox(center,size*.47f,Quaternion.identity,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(col&&col!=support)return false;
        return true;
    }
    public static Vector3 PortionSize(MixResult result,float mass)
    {
        float s=Mathf.Pow(Mathf.Max(.08f,mass/(result==MixResult.Dough?70:40)),1f/3);
        return (result==MixResult.Dough?new Vector3(.095f,.054f,.090f):
            result==MixResult.Meringue?new Vector3(.083f,.057f,.083f):new Vector3(.094f,.027f,.080f))*s;
    }
    public static FoodState SpawnPortion(Vector3 center,Vector3 size,MixResult result,MixBatch part)
    {
        string description=string.IsNullOrEmpty(part.BakingDescription)?VesselTransfer.Describe(part):part.BakingDescription;
        var root=Root(description,center,size);
        // Keep the existing box proxy used by the grab and cooking systems;
        // exchange only its mesh for a smooth ellipsoid.
        var sample=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sample.SetActive(false);
        root.GetComponent<MeshFilter>().sharedMesh=sample.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(sample);
        root.AddComponent<Grabbable>();
        var data=ScriptableObject.CreateInstance<IngredientData>();
        data.name=description;data.raw=VesselTransfer.ColorOf(part);data.mid=data.raw;
        data.cooked=Color.Lerp(data.raw,new Color(.87f,.68f,.36f),.20f);
        data.browned=new Color(.52f,.27f,.09f);
        float mass=part.Mass;
        data.water=(part[MixIngredient.Water]+.87f*part[MixIngredient.Milk]+.87f*part[MixIngredient.White]+
            .5f*part[MixIngredient.Yolk]+.15f*part[MixIngredient.Butter]+.9f*part[MixIngredient.Acid])/mass;
        data.fat=(part[MixIngredient.Oil]+part[MixIngredient.RenderedFat]+.82f*part[MixIngredient.Butter]+.32f*part[MixIngredient.Yolk]+
            .034f*part[MixIngredient.Milk])/mass;
        data.protein=(.11f*part[MixIngredient.Flour]+.11f*part[MixIngredient.White]+.16f*part[MixIngredient.Yolk]+
            .032f*part[MixIngredient.Milk])/mass;
        data.starch=(.72f*part[MixIngredient.Flour]+.65f*part[MixIngredient.Crumbs])/mass;data.sugar=part[MixIngredient.Sugar]/mass;
        root.GetComponent<Renderer>().sharedMaterial=EggVisual.CreateMaterial(root.name+" portion",data.raw,
            result==MixResult.Dough||result==MixResult.Meringue?.22f:.72f);
        var food=root.AddComponent<FoodState>();food.data=data;food.amount=mass;
        food.temperature=food.core=part.Temperature;
        for(int i=0;i<6;i++)food.surfaceTemp[i]=part.Temperature;
        // Raw dough/meringue need later baking capability. Keep them out of
        // completed order scoring instead of claiming raw dough is edible.
        bool rawNeedsHeat=part[MixIngredient.Flour]+part[MixIngredient.White]+part[MixIngredient.Yolk]>.001f;
        food.edible=part.CookProgress>.60f||(!rawNeedsHeat&&result!=MixResult.Dough&&result!=MixResult.Meringue)
            ||result==MixResult.Mayonnaise||result==MixResult.Hollandaise||result==MixResult.Custard;
        root.AddComponent<MixPortionAppearance>().Configure(part);
        if(part.HasBakingHistory)
        {
            food.InitializeOvenThermal(part.HeatCapacity/Mathf.Max(.001f,part.Mass),true);
            food.SetOvenProgress(part.BakeProgress);food.ApplyOvenExpansion(part.BakedExpansion);
            if(part.BakingStructure!=BakeStructure.None)food.edible=part.BakedEdible;
        }
        return food;
    }
}
public sealed class MixPortionAppearance:MonoBehaviour
{
    FoodState food;Renderer render;MaterialPropertyBlock block;
    public MixBatch Batch {get;private set;}
    public void Configure(MixBatch part)=>Batch=part;
    public static void InheritCut(FoodState source,FoodState copy,float fraction)
    {
        if(!source.TryGetComponent(out MixPortionAppearance parent)||parent.Batch==null||
           !copy.TryGetComponent(out MixPortionAppearance child))return;
        child.Configure(parent.Batch.Preview(parent.Batch.Mass*fraction));
    }
    void Start(){food=GetComponent<FoodState>();render=GetComponent<Renderer>();block=new MaterialPropertyBlock();}
    void LateUpdate()
    {
        if(!food||!food.data||!render)return;
        float browned=0;
        foreach(float value in food.browning)browned=Mathf.Max(browned,value);
        // Keep portion identity and actual thermal history when it is
        // picked up again or returned to a vessel.
        if(Batch!=null)
        {
            if(Batch.HasBakingHistory)
            {
                string description=Batch.BakingDescription;
                if(!string.IsNullOrEmpty(description)&&gameObject.name!=description)gameObject.name=description;
                // OvenFoodRules owns actual mass and setting. Rest or later
                // pan contact may update live temperature / browning but
                // cannot silently make raw baked dough set from core alone.
                float hottest=food.surfaceTemp[0];for(int i=1;i<6;i++)hottest=Mathf.Max(hottest,food.surfaceTemp[i]);
                Batch.SetBakingTemperatures(food.core,hottest);
                Batch.RecordCookedState(food.core,Batch.BakeProgress,browned);
                if(Batch.BakedEdible)food.edible=true;
            }
            else
            {
                Batch.RecordCookedState(food.core,Mathf.InverseLerp(57f,78f,food.DonenessCore),browned);
                if(food.core>=72f||Batch.CookProgress>.65f)food.edible=true;
            }
        }
        Color color=Color.Lerp(food.data.raw,food.data.browned,Mathf.Clamp01(browned));
        render.GetPropertyBlock(block);
        if(Batch!=null&&Batch.HasBakingHistory)
        {
            color=Color.Lerp(food.data.raw,food.data.cooked,Batch.BakeProgress);
            color=Color.Lerp(color,food.data.browned,Mathf.Clamp01(Mathf.Max(browned,Batch.BakeBrown)));
            color=Color.Lerp(color,new Color(.15f,.075f,.035f),Batch.BakeBurn*.8f);
            block.SetFloat("_Smoothness",Mathf.Lerp(.54f,.24f,Batch.BakeProgress));
        }
        block.SetColor("_BaseColor",color);render.SetPropertyBlock(block);
    }
}
