using UnityEngine;

// A physical grab/drop utensil with one actual downward probe. It reads
// the nearest unobstructed collider or real vessel contents at that X/Z,
// never adds heat, stirs, withdraws mass or fabricates a thermal state.
[DefaultExecutionOrder(220)]
[RequireComponent(typeof(Grabbable),typeof(Collider))]
public sealed class KitchenThermometer:MonoBehaviour
{
    public const float ProbeReach=.72f;
    static readonly Vector3 Size=new Vector3(.105f,.026f,.046f);
    Collider body;
    GrabController grab;
    Transform compensation,needle;
    Material grip,steel,screen,litSegment,unlitSegment,button;
    readonly Renderer[,] digits=new Renderer[3,7];
    GUIStyle titleStyle,lineStyle,smallStyle;
    public ThermometerReading Reading{get;private set;}
    public Vector3 ContactPoint{get;private set;}
    public bool Held=>body&&!body.enabled&&grab&&grab.HoldsSingle(GetComponent<Grabbable>());

    public static KitchenThermometer InstallOriginalCounter()
    {
        var existing=FindAnyObjectByType<KitchenThermometer>();
        if(existing)return existing;
        var counter=GameObject.Find("Counter");
        if(!counter||!counter.TryGetComponent(out Collider support)||!support.enabled)return null;
        float top=support.bounds.max.y;
        // Front right of the original plate, clear of the oil bottles.
        // Include the resting probe's actual visible extent in the check.
        foreach(var x in new[]{.43f,.48f,.38f,-.37f})
        {
            Vector3 center=new Vector3(x,top+Size.y*.5f,-.40f);
            Vector3 occupied=center+Vector3.back*.05f;
            Bounds counterBounds=support.bounds;
            if(occupied.x-.03f<counterBounds.min.x||occupied.x+.03f>counterBounds.max.x||
                occupied.z-.11f<counterBounds.min.z||occupied.z+.11f>counterBounds.max.z)continue;
            Physics.SyncTransforms();
            bool blocked=false;
            foreach(var hit in Physics.OverlapBox(occupied,new Vector3(.028f,.011f,.105f),
                Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(hit!=support&&hit!=null){blocked=true;break;}
            if(blocked)continue;
            var root=GameObject.CreatePrimitive(PrimitiveType.Cube);
            root.name="Digital thermometer";
            root.transform.SetPositionAndRotation(center,Quaternion.Euler(0,90,0));
            root.transform.localScale=Size;
            root.AddComponent<Grabbable>();
            return root.AddComponent<KitchenThermometer>();
        }
        return null;
    }

    void Awake()
    {
        body=GetComponent<Collider>();
        Reading=ThermometerReading.Missing(ThermometerTarget.None,"Ready","Hover the probe over food or cookware");
        grip=EggVisual.CreateMaterial("Thermometer dark teal grip",new Color(.10f,.26f,.25f),.32f);
        steel=EggVisual.CreateMaterial("Thermometer polished probe",new Color(.72f,.78f,.79f),.63f,.82f);
        screen=EggVisual.CreateMaterial("Thermometer screen",new Color(.055f,.105f,.09f),.52f);
        litSegment=EggVisual.CreateMaterial("Thermometer green digits",new Color(.62f,.96f,.53f),.28f);
        unlitSegment=EggVisual.CreateMaterial("Thermometer dark segments",new Color(.08f,.16f,.12f),.32f);
        button=EggVisual.CreateMaterial("Thermometer orange control",new Color(.94f,.42f,.11f),.42f);
        GetComponent<Renderer>().sharedMaterial=grip;
        // Cancel the host box scale for physical-size visual components.
        compensation=new GameObject("Thermometer art").transform;
        compensation.SetParent(transform,false);
        compensation.localScale=new Vector3(1f/Size.x,1f/Size.y,1f/Size.z);
        Part("LCD screen",PrimitiveType.Cube,new Vector3(-.012f,.014f,0),new Vector3(.056f,.004f,.035f),screen);
        Part("Probe button",PrimitiveType.Sphere,new Vector3(.031f,.014f,0),new Vector3(.016f,.007f,.019f),button);
        Part("Probe collar",PrimitiveType.Cylinder,new Vector3(.055f,0,0),new Vector3(.012f,.006f,.012f),steel)
            .localRotation=Quaternion.Euler(0,0,90);
        for(int d=0;d<3;d++)
        {
            float x=-.012f+(d-1)*.017f;
            Vector2[] positions={new Vector2(0,.010f),new Vector2(.0058f,.005f),new Vector2(.0058f,-.005f),
                new Vector2(0,-.010f),new Vector2(-.0058f,-.005f),new Vector2(-.0058f,.005f),Vector2.zero};
            for(int j=0;j<7;j++)
            {
                bool horizontal=j==0||j==3||j==6;
                Vector3 p=new Vector3(x+positions[j].x,.0165f,positions[j].y);
                digits[d,j]=Part("LCD segment",PrimitiveType.Cube,p,
                    new Vector3(horizontal?.011f:.002f,.0009f,horizontal?.002f:.0085f),unlitSegment).GetComponent<Renderer>();
            }
        }
        needle=Part("Stainless temperature probe",PrimitiveType.Cylinder,Vector3.zero,Vector3.one,steel);
        RestProbe();RefreshDigits();
    }

    Transform Part(string name,PrimitiveType shape,Vector3 local,Vector3 scale,Material material)
    {
        var go=GameObject.CreatePrimitive(shape);go.name=name;
        var c=go.GetComponent<Collider>();c.enabled=false;Destroy(c);
        go.transform.SetParent(compensation,false);go.transform.localPosition=local;
        go.transform.localRotation=Quaternion.identity;go.transform.localScale=scale;
        go.GetComponent<Renderer>().sharedMaterial=material;
        return go.transform;
    }

    void Start()=>grab=FindAnyObjectByType<GrabController>();
    void SetProbe(Vector3 from,Vector3 to)
    {
        Vector3 direction=to-from;
        if(direction.sqrMagnitude<.000001f)direction=Vector3.down*.001f;
        needle.SetPositionAndRotation((from+to)*.5f,Quaternion.FromToRotation(Vector3.up,direction.normalized));
        needle.localScale=new Vector3(.0045f,direction.magnitude*.5f,.0045f);
    }
    void RestProbe()
    {
        Vector3 start=compensation.TransformPoint(new Vector3(.052f,0,0));
        SetProbe(start,compensation.TransformPoint(new Vector3(.145f,0,0)));
    }
    void RefreshDigits()
    {
        string shown=ThermometerPolicy.Digits(Reading.Primary);
        for(int d=0;d<3;d++)
        {
            int mask=ThermometerPolicy.Segments(shown[d]);
            for(int j=0;j<7;j++)
                if(digits[d,j])digits[d,j].sharedMaterial=(mask&(1<<j))!=0?litSegment:unlitSegment;
        }
    }

    void LateUpdate()
    {
        if(!Held||!grab.InputActive||!ServiceSession.KitchenHudVisible)
        {
            if(Reading.Kind!=ThermometerTarget.None)
            {
                Reading=ThermometerReading.Missing(ThermometerTarget.None,"Ready","Hover the probe over food or cookware");
                RefreshDigits();
            }
            RestProbe();return;
        }
        // GrabController has already moved the actual held transform this
        // frame. The tool center is the probe origin, not a detached cursor.
        Vector3 origin=transform.position;
        string previous=ThermometerPolicy.Digits(Reading.Primary);
        Reading=ReadAt(origin,out Vector3 contact);
        ContactPoint=contact;
        SetProbe(origin+Vector3.down*(Size.y*.5f),contact);
        if(previous!=ThermometerPolicy.Digits(Reading.Primary))RefreshDigits();
    }

    static string Label(Component target)=>target.gameObject.name.Replace("(Clone)","").Trim();
    static bool ValidBatch(MixBatch batch)=>batch!=null&&batch.Mass>.001f&&ThermometerPolicy.Finite(batch.Temperature);
    static ThermometerReading ReadBatch(Component owner,MixBatch batch)
    {
        if(!ValidBatch(batch))
            return ThermometerReading.Missing(ThermometerTarget.Vessel,Label(owner),"Empty vessel · no modeled contents temperature");
        string label=batch.Only(MixIngredient.Water)?"Water":
            batch.Only(MixIngredient.Oil)?"Oil":
            batch.Only(MixIngredient.Butter)||batch.Only(MixIngredient.RenderedFat)?"Fat":"Batch temperature";
        string note=batch.Only(batch.Dominant)?$"{batch.Mass:0.0}g contents":$"{batch.Mass:0.0}g · shared bulk temperature";
        return new ThermometerReading(ThermometerTarget.Vessel,Label(owner),label,batch.Temperature,note);
    }

    static ThermometerReading ReadOpenBatch(Component owner,MixBatch batch,bool aperture)
    {
        if(ValidBatch(batch)&&!aperture)
            return ThermometerReading.Missing(ThermometerTarget.Vessel,Label(owner),"Aim over the open contents");
        return ReadBatch(owner,batch);
    }

    static ThermometerReading ReadFood(FoodState food,Vector3 normal)
    {
        Vector3 local=food.transform.InverseTransformDirection(normal);
        int face=0;
        for(int i=1;i<FoodState.Sides.Length;i++)
            if(Vector3.Dot(local,FoodState.Sides[i])>Vector3.Dot(local,FoodState.Sides[face]))face=i;
        float surface=food.surfaceTemp!=null&&face<food.surfaceTemp.Length?food.surfaceTemp[face]:float.NaN;
        bool egg=food.TryGetComponent(out EggState state)&&state.Model!=null;
        return new ThermometerReading(egg?ThermometerTarget.Egg:ThermometerTarget.Food,Label(food),
            egg?"Yolk / core":"Core",food.core,
            egg?"White at contacted surface":"Live core and contacted face",surface:surface,peakCore:food.DonenessCore);
    }

    static ThermometerReading ReadPan(Pan pan,Vector3 point,out Vector3 contact)
    {
        contact=point;
        float bodyTemp=pan.temperature,water=float.NaN,fat=float.NaN,mix=float.NaN;
        Vector3 local=pan.transform.InverseTransformPoint(point);
        bool liquid=pan.TryLiquidTemperatureAt(point,out float liquidTemp,out LiquidData phase);
        if(pan.HasWater&&pan.LocalWaterDepth(local.x,local.z)>Pan.VisibleFilmDepth)water=pan.WaterTemperature;
        if(pan.HasFat&&pan.LocalFatDepth(local.x,local.z)>Pan.VisibleFilmDepth)fat=pan.FatTemperature;
        if(pan.TryGetComponent(out PanMixture mixture)&&mixture.TryTemperatureAt(point,out float mixtureTemp))
        {
            mix=mixtureTemp;contact.y=mixture.VisualSurfaceYAt(point);
            return new ThermometerReading(ThermometerTarget.Pan,Label(pan),"Local mixture",mix,
                "Actual local contents and cookware",panBody:bodyTemp,water:water,fat:fat,mixture:mix);
        }
        if(liquid)
        {
            contact.y=pan.LocalLiquidSurfaceY(point);
            return new ThermometerReading(ThermometerTarget.Pan,Label(pan),phase?phase.liquidName:"Local liquid",liquidTemp,
                "Native liquid at probe position",panBody:bodyTemp,water:water,fat:fat);
        }
        return new ThermometerReading(ThermometerTarget.Pan,Label(pan),"Cookware surface",bodyTemp,
            "No modeled liquid at this point",panBody:bodyTemp);
    }

    // Public read-only native entry for a precise probe position; gameplay
    // calls this same ray every held frame.
    public static ThermometerReading ReadAt(Vector3 origin,out Vector3 contact)
    {
        var reading=ReadTarget(origin,out contact);
        // A deep, high liquid surface can lie above a low-scroll held
        // origin because the native liquid mesh has no collision wall.
        // Never point the needle upward or pretend to sample that phase.
        if(reading.Available&&!ThermometerPolicy.BelowProbe(origin.y,contact.y))
        {
            contact=origin+Vector3.down*.04f;
            return ThermometerReading.Missing(reading.Kind,reading.Name,"Raise thermometer above contents with wheel");
        }
        return reading;
    }

    static ThermometerReading ReadTarget(Vector3 origin,out Vector3 contact)
    {
        contact=origin+Vector3.down*.10f;
        Physics.SyncTransforms();
        if(!Physics.Raycast(origin,Vector3.down,out RaycastHit hit,ProbeReach,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            return ThermometerReading.Missing(ThermometerTarget.None,"No reachable target","Lower with wheel or hover over food / vessel");
        contact=hit.point;
        if(hit.collider.TryGetComponent(out FoodState food))
            return ReadFood(food,hit.normal);
        if(hit.collider.GetComponentInParent<OvenTray>() is OvenTray ovenTray&&ovenTray.Oven)
        {
            bool contents=ovenTray.Accessible&&ovenTray.HasContentsAt(hit.point)&&ValidBatch(ovenTray.Batch);
            if(contents)contact.y=ovenTray.ContentsSurfaceY(hit.point);
            return new ThermometerReading(ThermometerTarget.Oven,Label(ovenTray),
                contents?"Tray contents":"Tray metal",contents?ovenTray.Batch.Temperature:ovenTray.Temperature,
                "Actual tray heat",surface:contents&&ovenTray.Batch.HasBakingHistory?ovenTray.Batch.BakeSurfaceTemperature:float.NaN,
                ovenAir:ovenTray.Oven.AirTemperature,ovenTray:ovenTray.Temperature);
        }
        if(hit.collider.GetComponentInParent<KitchenOven>() is KitchenOven oven)
            return new ThermometerReading(ThermometerTarget.Oven,Label(oven),"Outer casing",oven.CasingTemperature,
                "Actual insulated casing; chamber value separately",ovenAir:oven.AirTemperature,ovenTray:oven.TrayTemperature);
        if(hit.collider.TryGetComponent(out Pan pan))
            return ReadPan(pan,hit.point,out contact);
        // The basket floor is a perforated proxy, not a liquid barrier.
        // Aiming at its metal rim/handle does not invent a basket temperature.
        if(hit.collider.GetComponentInParent<FryerBasket>() is FryerBasket basket&&basket.Docked&&hit.collider==basket.Floor)
            return ReadPan(basket.Fryer,hit.point,out contact);
        if(hit.collider.TryGetComponent(out MixBowl bowl))
        {
            if(ValidBatch(bowl.Batch)&&bowl.CanReceiveAt(origin))contact.y=bowl.ContentsSurfaceY(hit.point);
            return ReadOpenBatch(bowl,bowl.Batch,bowl.CanReceiveAt(origin));
        }
        if(hit.collider.TryGetComponent(out EggBowl egg))
        {
            if(ValidBatch(egg.Batch)&&egg.CanReceiveAt(origin))contact.y=egg.ContentsSurfaceY(hit.point);
            return ReadOpenBatch(egg,egg.Batch,egg.CanReceiveAt(origin));
        }
        if(hit.collider.TryGetComponent(out VesselCup cup))
        {
            if(ValidBatch(cup.Batch)&&cup.CanReceiveAt(origin))contact.y=cup.ContentsSurfaceY(hit.point);
            return ReadOpenBatch(cup,cup.Batch,cup.CanReceiveAt(origin));
        }
        if(hit.collider.TryGetComponent(out MixJar jar))return ReadOpenBatch(jar,jar.Batch,jar.CanReceiveAt(origin));
        if(hit.collider.TryGetComponent(out LiquidPourer bottle))return ReadOpenBatch(bottle,bottle.Batch,bottle.CanReceiveAt(origin));
        if(hit.collider.TryGetComponent(out BreadingTray tray))return ReadOpenBatch(tray,tray.PreviewBatch(float.MaxValue),tray.CanReceiveAt(origin));
        return ThermometerReading.Missing(ThermometerTarget.Unsupported,Label(hit.collider),
            "No temperature state modeled for this object");
    }

    void OnGUI()
    {
        if(!ServiceSession.KitchenHudVisible||!grab||!grab.InputActive)return;
        if(!Held)
        {
            if(grab.Holding||!Camera.main)return;
            Vector3 p=Camera.main.WorldToScreenPoint(transform.position+Vector3.up*.03f);
            if(p.z>0&&p.x>72&&p.x<Screen.width-72&&p.y>24&&p.y<Screen.height-30)
                GUI.Box(new Rect(p.x-72,Screen.height-p.y-12,144,21),"THERMOMETER");
            return;
        }
        if(titleStyle==null)
        {
            titleStyle=new GUIStyle(GUI.skin.label){fontSize=14,fontStyle=FontStyle.Bold};
            titleStyle.normal.textColor=new Color(.69f,.95f,.86f);
            lineStyle=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};
            lineStyle.normal.textColor=new Color(.97f,.97f,.90f);
            smallStyle=new GUIStyle(GUI.skin.label){fontSize=13};
            smallStyle.normal.textColor=new Color(.85f,.86f,.79f);
        }
        float x=10,y=Screen.height-220,w=Mathf.Min(Screen.width-20,482),h=104;
        var box=new Rect(x,y,w,h);
        Color old=GUI.color;GUI.color=new Color(.035f,.09f,.085f,.96f);
        GUI.DrawTexture(box,Texture2D.whiteTexture);GUI.color=old;
        GUI.Label(new Rect(x+10,y+3,w-20,22),"THERMOMETER  ·  "+Reading.Name,titleStyle);
        string primary=Reading.Available?Reading.PrimaryLabel+"  "+ThermometerPolicy.Celsius(Reading.Primary):"—  No temperature reading";
        if(ThermometerPolicy.Finite(Reading.Surface))primary+="    Surface "+ThermometerPolicy.Celsius(Reading.Surface);
        GUI.Label(new Rect(x+10,y+25,w-20,25),primary,lineStyle);
        string detail=Reading.Note;
        if(ThermometerPolicy.Finite(Reading.PeakCore))detail="Peak core (doneness): "+ThermometerPolicy.Celsius(Reading.PeakCore);
        if(ThermometerPolicy.Finite(Reading.PanBody)&&Reading.PrimaryLabel!="Cookware surface")
        {
            detail="Pan "+ThermometerPolicy.Celsius(Reading.PanBody);
            if(ThermometerPolicy.Finite(Reading.Water))detail+="  ·  Water "+ThermometerPolicy.Celsius(Reading.Water);
            if(ThermometerPolicy.Finite(Reading.Fat))detail+="  ·  Fat "+ThermometerPolicy.Celsius(Reading.Fat);
        }
        if(ThermometerPolicy.Finite(Reading.OvenAir)&&ThermometerPolicy.Finite(Reading.OvenTray))
            detail="Chamber air "+ThermometerPolicy.Celsius(Reading.OvenAir)+"  ·  Tray metal "+ThermometerPolicy.Celsius(Reading.OvenTray);
        GUI.Label(new Rect(x+10,y+53,w-20,22),detail,smallStyle);
        GUI.Label(new Rect(x+10,y+77,w-20,22),"Hover to measure  ·  Wheel height  ·  LMB put down",smallStyle);
    }

    void OnDestroy()
    {
        foreach(var m in new[]{grip,steel,screen,litSegment,unlitSegment,button})if(m)Destroy(m);
    }
}
