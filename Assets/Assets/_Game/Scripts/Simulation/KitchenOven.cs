using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// A single accessible appliance owns independent chamber/rack temperatures
// and actual captured tray contents during its brief physical rail motion.
[DefaultExecutionOrder(110)]
public sealed class KitchenOven:MonoBehaviour
{
    public static readonly List<KitchenOven> All=new();
    readonly OvenThermalState thermal=new();
    readonly List<(FoodState food,Vector3 offset,Quaternion rotation)> cargo=new();
    readonly HashSet<FoodState> cargoSet=new();
    readonly List<FoodState> heatFoodSnapshot=new();
    readonly List<Material> ownedMaterials=new();
    Transform doorPivot;
    Collider handle,doorRelease;
    Transform[] extensionRails;
    Material heaterMaterial,powerMaterial;
    GrabController grab;
    float motion,goal=1f,doorFraction,trayFraction=1f;
    string notice="",loadSummary="Tray empty";
    float noticeUntil,nextSummaryAt;
    float lastAspect=-1f;
    Camera framedCamera;
    int lastPixelWidth,lastPixelHeight;
    int initialFramePasses;
    GUIStyle title,line,small;
    bool configured;
    bool powerKeyWasDown,doorKeyWasDown;
    public OvenTray Tray{get;private set;}
    public Vector3 OpenTrayPosition{get;private set;}
    public Vector3 ClosedTrayPosition{get;private set;}
    public float CeilingY{get;private set;}
    public float Setpoint=>thermal.Setpoint;
    public float AirTemperature=>thermal.Air;
    public float TrayTemperature=>thermal.Tray;
    public float CasingTemperature=>thermal.Casing;
    public bool Powered=>thermal.Powered;
    public bool Traveling=>configured&&Mathf.Abs(motion-goal)>.0001f;
    public bool Open=>configured&&!Traveling&&motion>=.9999f;
    public bool Closed=>configured&&!Traveling&&motion<=.0001f;
    public string Notice=>Time.unscaledTime<noticeUntil?notice:"";
    public float DoorAperture=>doorFraction;
    public float TrayExtension=>trayFraction;
    public int CapturedCount=>cargo.Count;
    public string LoadSummary=>loadSummary;

    // Specialized egg cooking debits the same physical reservoirs as generic portions.
    public void AccountFoodHeat(float airJoules,float trayJoules)
        =>thermal.AccountExchange(airJoules,trayJoules,Open);

    void OnEnable()
    {
        All.Add(this);
        var keys=Keyboard.current;
        powerKeyWasDown=keys!=null&&keys.oKey.isPressed;
        doorKeyWasDown=keys!=null&&keys.lKey.isPressed;
    }
    void OnDisable()
    {
        All.Remove(this);
        RestoreCargo();
        if(Tray)Tray.SetPhysical(true);
    }

    public void Configure(OvenTray tray,Transform pivot,Collider doorHandle,Collider release,Transform[] rails,Material heating,Material power,
        Vector3 closed,Vector3 open,float ceiling)
    {
        Tray=tray;doorPivot=pivot;handle=doorHandle;doorRelease=release;extensionRails=rails;heaterMaterial=heating;powerMaterial=power;
        ClosedTrayPosition=closed;OpenTrayPosition=open;CeilingY=ceiling;
        motion=goal=1f;configured=true;ApplyMotion();
    }
    public void OwnMaterials(params Material[] materials)=>ownedMaterials.AddRange(materials);
    void Start()=>grab=FindAnyObjectByType<GrabController>();
    public bool IsDoorHandle(Collider body)=>body&&(body==handle||body==doorRelease);
    void Tell(string text){notice=text;noticeUntil=Time.unscaledTime+3f;}
    public void TogglePower()
    {
        thermal.TogglePower();
        Tell(Powered?"Heating to selected setting":"Power off · residual heat remains");
        KitchenSfx.PlayAt(KitchenSound.WoodClick,transform.position,.25f);
    }
    public void CycleTemperature()
    {
        thermal.CyclePreset();Tell($"Set to {Setpoint:0}°C");
        KitchenSfx.PlayAt(KitchenSound.WoodClick,transform.position,.18f);
    }

    Bounds SweptBounds()
    {
        // Sweep is only the real door/rack aperture, not adjacent stations.
        float minZ=OpenTrayPosition.z-OvenTray.Depth*.5f-.025f;
        float maxZ=ClosedTrayPosition.z+OvenTray.Depth*.5f+.025f;
        float minY=transform.position.y+.055f;
        return new Bounds(new Vector3(ClosedTrayPosition.x,(minY+CeilingY)*.5f,(minZ+maxZ)*.5f),
            new Vector3(OvenTray.Width+.045f,CeilingY-minY,maxZ-minZ));
    }

    public static bool BlocksPickup(FoodState food)
    {
        foreach(var oven in All)
            if(oven&&oven.Closed&&oven.Tray&&oven.Tray.SupportsFood(food))return true;
        return false;
    }

    public static bool BlocksPlacement(Vector3 center,Vector3 half)
    {
        Bounds footprint=new Bounds(center,half*2f);
        foreach(var oven in All)
            if(oven&&oven.Traveling&&oven.SweptBounds().Intersects(footprint))return true;
        return false;
    }

    bool CaptureForMotion(out string reason)
    {
        reason="";
        cargo.Clear();cargoSet.Clear();
        Physics.SyncTransforms();
        // Validate every real supported ingredient before moving any. An
        // overhanging or tall stack is not teleported through the front trim.
        Bounds sweep=SweptBounds();
        foreach(var food in FoodState.All)
        {
            if(!food)continue;
            var col=food.GetComponent<Collider>();var render=food.GetComponent<Renderer>();
            if(!col||!col.enabled||!render)continue;
            if(FoodDropPhysics.Moving(food))
            {
                Bounds moving=render.bounds;moving.Expand(.12f);
                if(sweep.Intersects(moving)){reason="Wait for nearby moving food before moving the oven tray";return false;}
            }
            if(!Tray.SupportsFood(food))continue;
            if(FoodDropPhysics.Moving(food)){reason="Wait for food to settle on the tray";return false;}
            Bounds b=render.bounds;Vector3 d=b.center-Tray.transform.position;
            if(!OvenMotionPolicy.Fits(d.x,d.z,b.extents.x,b.extents.z,b.min.y,b.max.y,
                OvenTray.InnerHalfX,OvenTray.InnerHalfZ,Tray.FloorY,CeilingY))
            {reason="Food is too large or overhangs the tray";return false;}
            cargo.Add((food,food.transform.position-Tray.transform.position,food.transform.rotation));
            cargoSet.Add(food);
        }
        // A visible obstacle on the door, in front of the rack, or on its
        // rim must be removed. Other utensils aren't silently carried.
        foreach(var hit in Physics.OverlapBox(sweep.center,sweep.extents,Quaternion.identity,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            if(!hit||!hit.enabled||hit.transform.IsChildOf(transform))continue;
            var food=hit.GetComponentInParent<FoodState>();
            if(food&&cargoSet.Contains(food))continue;
            if(food&&FoodDropPhysics.Moving(food)){reason="Wait for moving food before moving the oven tray";return false;}
            reason="Clear the oven door and rack path";return false;
        }
        return true;
    }

    public bool TryToggleDoor()
    {
        if(!configured||!Tray)return false;
        if(!grab)grab=FindAnyObjectByType<GrabController>();
        if(grab&&grab.Holding){Tell("Put down the held item before moving the oven tray");return false;}
        if(Traveling){Tell("Wait for the tray");return false;}
        if(!CaptureForMotion(out string reason))
        {
            cargo.Clear();cargoSet.Clear();Tell(reason);return false;
        }
        goal=Open?0f:1f;
        foreach(var c in cargo)
            if(c.food)c.food.GetComponent<Collider>().enabled=false;
        Tray.SetPhysical(false);
        Tell(goal>0?"Opening oven · extending tray":"Retracting tray · closing oven");
        KitchenSfx.PlayAt(KitchenSound.WoodClick,transform.position,.28f);
        return true;
    }

    void ApplyMotion()
    {
        OvenMotionPolicy.Fractions(motion,out doorFraction,out trayFraction);
        doorPivot.localRotation=Quaternion.Euler(-90f*doorFraction,0,0);
        Tray.transform.position=Vector3.Lerp(ClosedTrayPosition,OpenTrayPosition,trayFraction);
        if(extensionRails!=null)foreach(var rail in extensionRails)
        {
            if(!rail)continue;
            float length=Mathf.Lerp(.48f,1.08f,trayFraction);
            Vector3 local=rail.localPosition;local.z=.205f-length*.5f;rail.localPosition=local;
            Vector3 size=rail.localScale;size.z=length;rail.localScale=size;
        }
        foreach(var c in cargo)
            if(c.food)c.food.transform.SetPositionAndRotation(Tray.transform.position+c.offset,c.rotation);
    }
    void RestoreCargo()
    {
        foreach(var c in cargo)
            if(c.food&&c.food.TryGetComponent(out Collider col))col.enabled=true;
        cargo.Clear();cargoSet.Clear();
    }

    public bool TryHeatFor(FoodState food,out float air,out float tray,out bool trayContact)
    {
        air=OvenThermalState.Ambient;tray=air;trayContact=false;
        if(!configured||Traveling||!Tray||!food||FoodDropPhysics.Moving(food)||!Tray.SupportsFood(food))return false;
        air=Closed?AirTemperature:OvenThermalState.Ambient;
        tray=TrayTemperature;trayContact=Tray.TouchesFloor(food);
        return true; // actual cold tray/ambient contact also owns signed exchange
    }

    void RefreshLoadSummary()
    {
        if(Traveling){loadSummary=$"{cargo.Count} pieces secured during rail motion";return;}
        if(Time.unscaledTime<nextSummaryAt)return;
        nextSummaryAt=Time.unscaledTime+.15f;
        int count=0;FoodState first=null;float lowest=1000f;
        foreach(var food in FoodState.All)
        {
            if(!food||!Tray.SupportsFood(food))continue;
            count++;if(!first)first=food;lowest=Mathf.Min(lowest,food.core);
        }
        if(count==0)
        {
            loadSummary=Tray.HasContents?$"{VesselTransfer.Describe(Tray.Batch)} {Tray.Batch.Temperature:0}°C · set {Tray.Batch.BakeProgress:P0}":"Tray empty";
            return;
        }
        if(count==1&&first)
        {
            string label=first.name.Replace("(Clone)","").Trim();
            if(label.Length>22)label=label.Substring(0,22)+"…";
            if(first.TryGetComponent(out MixPortionAppearance mix)&&mix.Batch!=null&&mix.Batch.HasBakingHistory)
                loadSummary=$"{label} {first.core:0}°C · set {mix.Batch.BakeProgress:P0}";
            else loadSummary=$"{label} · core {first.core:0}°C";
        }
        else loadSummary=$"{count} pieces · coolest core {lowest:0}°C";
    }

    void Update()
    {
        if(!configured)return;
        if(!grab)grab=FindAnyObjectByType<GrabController>();
        var keys=Keyboard.current;
        // Sample down/up even while a menu owns input, so reopening the
        // kitchen while a key remains held cannot toggle an appliance.
        bool powerDown=keys!=null&&keys.oKey.isPressed;
        bool doorDown=keys!=null&&keys.lKey.isPressed;
        bool powerPressed=powerDown&&!powerKeyWasDown;
        bool doorPressed=doorDown&&!doorKeyWasDown;
        powerKeyWasDown=powerDown;doorKeyWasDown=doorDown;
        // The global shortcuts belong to the first configured active oven.
        // Any additional oven retains its own physical door interaction.
        var keyboardOven=All.Find(oven=>oven&&oven.configured);
        if(keys!=null&&keyboardOven==this&&grab&&grab.InputActive&&ServiceSession.KitchenHudVisible)
        {
            if(powerPressed)
            {
                if(keys.leftShiftKey.isPressed||keys.rightShiftKey.isPressed)CycleTemperature();else TogglePower();
            }
            if(doorPressed)TryToggleDoor();
        }
        float dt=Time.deltaTime;
        if(dt>0&&Traveling)
        {
            motion=Mathf.MoveTowards(motion,goal,dt/(OvenMotionPolicy.DoorSeconds+OvenMotionPolicy.TraySeconds));
            ApplyMotion();
            if(!Traveling)
            {
                Tray.SetPhysical(true);RestoreCargo();Physics.SyncTransforms();
                Tell(Open?"Tray extended · load or remove food":"Oven closed");
            }
        }
        thermal.Advance(dt,doorFraction,trayFraction);
        if(!Traveling&&dt>0)
        {
            float airJoules=0,trayJoules=0;
            // The common FoodState ownership gate inside OvenFoodRules
            // prevents double cooking through any other active heat source.
            heatFoodSnapshot.Clear();heatFoodSnapshot.AddRange(FoodState.All);
            foreach(var food in heatFoodSnapshot)
            {
                if(!food||food.customCooking||!TryHeatFor(food,out float air,out float rack,out bool contact))continue;
                var receipt=OvenFoodRules.Advance(food,dt,air,rack,contact,Tray.Accept);
                airJoules+=receipt.AirJoules;trayJoules+=receipt.TrayJoules;
            }
            if(Tray.HasContents)
            {
                var receipt=OvenFoodRules.AdvanceBatch(Tray.Batch,dt,Closed?AirTemperature:OvenThermalState.Ambient,TrayTemperature);
                airJoules+=receipt.AirJoules;trayJoules+=receipt.TrayJoules;
                Tray.RefreshContents();
            }
            thermal.AccountExchange(airJoules,trayJoules,Open);
        }
        RefreshLoadSummary();
        if(heaterMaterial)
        {
            float intensity=thermal.HeaterLevel;
            heaterMaterial.SetColor("_BaseColor",Color.Lerp(new Color(.15f,.065f,.04f),new Color(.97f,.24f,.055f),intensity));
            heaterMaterial.SetColor("_EmissionColor",new Color(1f,.12f,.018f)*intensity*1.1f);
        }
        if(powerMaterial)
        {
            Color c=Powered?new Color(.27f,.85f,.20f):new Color(.15f,.19f,.14f);
            powerMaterial.SetColor("_BaseColor",c);
            powerMaterial.SetColor("_EmissionColor",Powered?c*.55f:Color.black);
        }
    }

    void LateUpdate()
    {
        if(!configured||!CookerGameFlow.IsFreeCooking)return;
        var camera=Camera.main;
        if(!camera)return;
        // Initial frame after every station installer, then a second pass
        // after the first frame's render has initialized the player viewport.
        // Subsequent updates are resize/camera changes only.
        if(initialFramePasses<2||camera!=framedCamera||
            camera.pixelWidth!=lastPixelWidth||camera.pixelHeight!=lastPixelHeight||
            Mathf.Abs(camera.aspect-lastAspect)>.025f)
        {
            if(!OvenStation.FrameCamera(camera))return;
            framedCamera=camera;lastAspect=camera.aspect;
            lastPixelWidth=camera.pixelWidth;lastPixelHeight=camera.pixelHeight;
            if(initialFramePasses<2)initialFramePasses++;
            if(initialFramePasses==2)
                Debug.Log($"Oven workspace framing: {lastPixelWidth}x{lastPixelHeight}, aspect {lastAspect:F3}, camera {camera.transform.position}");
        }
    }

    void OnGUI()
    {
        if(!configured||!ServiceSession.KitchenHudVisible||!grab||!grab.InputActive)return;
        if(title==null)
        {
            title=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=14};title.normal.textColor=new Color(.94f,.83f,.64f);
            line=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=15};line.normal.textColor=new Color(.96f,.96f,.90f);
            small=new GUIStyle(GUI.skin.label){fontSize=12,wordWrap=true};small.normal.textColor=new Color(.87f,.88f,.82f);
        }
        float w=Mathf.Min(324f,Screen.width-20f),x=Screen.width-w-10f,y=62f;
        Color old=GUI.color;GUI.color=new Color(.055f,.065f,.065f,.95f);GUI.DrawTexture(new Rect(x,y,w,126),Texture2D.whiteTexture);GUI.color=old;
        GUI.Label(new Rect(x+8,y+3,w-16,20),$"OVEN  ·  {(Powered?"ON":"OFF")}  ·  {(Traveling?"MOVING":Open?"OPEN":"CLOSED")}",title);
        GUI.Label(new Rect(x+8,y+23,w-16,22),$"Air {AirTemperature:0}°C  /  Set {Setpoint:0}°C",line);
        GUI.Label(new Rect(x+8,y+45,w-16,18),$"Tray {TrayTemperature:0}°C  ·  {Tray.Batch.Mass:0.#}g contents",small);
        GUI.Label(new Rect(x+8,y+63,w-16,18),loadSummary,small);
        GUI.Label(new Rect(x+8,y+82,w-16,18),"O power · Shift+O temp · L / door button",small);
        GUI.Label(new Rect(x+8,y+100,w-16,23),string.IsNullOrEmpty(Notice)?
            (Open?"LMB load / take · G scoop · SPACE pour":"Open to load, drain or check food"):Notice,small);
    }

    void OnDestroy()
    {
        foreach(var material in ownedMaterials)if(material)Destroy(material);
        ownedMaterials.Clear();All.Remove(this);
    }
}
