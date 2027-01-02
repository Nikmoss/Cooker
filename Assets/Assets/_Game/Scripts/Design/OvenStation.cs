using UnityEngine;

// Modular free-kitchen extension. The countertop oven has an actual
// collision shell, hinged door, rail-supported exposed loading tray and
// enough real support space to the front for normal grab/drop.
public static class OvenStation
{
    public const string WorktopName="Oven counter";
    public static KitchenOven Install()
    {
        if(!CookerGameFlow.IsFreeCooking||GameObject.Find(WorktopName))return null;
        GameObject neighbor=GameObject.Find(GenericIngredientSupplies.WorktopName);
        if(!neighbor)neighbor=GameObject.Find("Advanced prep counter");
        if(!neighbor||!neighbor.TryGetComponent(out Collider support))return null;
        float centerX=WorldBounds(support).max.x+.39f,top=.05f;
        Vector3 counterCenter=new Vector3(centerX,0,.084f);
        Material counterMaterial=neighbor.GetComponent<Renderer>().sharedMaterial;
        Material cabinetMaterial=MaterialOf("Produce cabinet")??MaterialOf("Advanced prep cabinet");
        Part(null,WorktopName,counterCenter,new Vector3(.78f,.1f,1.48f),counterMaterial,true);
        Part(null,"Oven cabinet",counterCenter+new Vector3(0,-.427f,0),new Vector3(.755f,.755f,1.43f),cabinetMaterial,false);
        Material pull=MaterialOf("Advanced prep brass pull");
        for(int i=0;i<2;i++)
            Part(null,"Oven drawer pull",new Vector3(centerX,-.185f-i*.24f,-.666f),new Vector3(.23f,.016f,.025f),pull,false);

        var root=new GameObject("Countertop oven");
        root.transform.position=new Vector3(centerX,top,.38f);
        var oven=root.AddComponent<KitchenOven>();
        Transform t=root.transform;
        var steel=EggVisual.CreateMaterial("Oven brushed steel",new Color(.57f,.60f,.61f),.42f,.77f);
        var dark=EggVisual.CreateMaterial("Oven enamel charcoal",new Color(.065f,.072f,.078f),.35f,.17f);
        var interior=EggVisual.CreateMaterial("Oven interior enamel",new Color(.10f,.11f,.115f),.29f,.42f);
        var rackMetal=EggVisual.CreateMaterial("Oven tray steel",new Color(.43f,.46f,.48f),.52f,.81f);
        var glass=EggVisual.CreateMaterial("Oven tinted glass",new Color(.10f,.17f,.18f),.89f,.03f);
        EggVisual.Paint(glass,new Color(.10f,.17f,.18f),.89f,.42f);
        var heater=EggVisual.CreateMaterial("Oven heating elements",new Color(.15f,.065f,.04f),.24f,.37f);
        heater.EnableKeyword("_EMISSION");heater.SetColor("_EmissionColor",Color.black);
        var display=EggVisual.CreateMaterial("Oven control display",new Color(.035f,.055f,.05f),.52f);
        var releaseMaterial=EggVisual.CreateMaterial("Oven door release",new Color(.72f,.31f,.10f),.30f);
        var power=EggVisual.CreateMaterial("Oven power indicator",new Color(.15f,.19f,.14f),.45f);
        power.EnableKeyword("_EMISSION");power.SetColor("_EmissionColor",Color.black);
        oven.OwnMaterials(steel,dark,interior,rackMetal,glass,heater,display,power,releaseMaterial);

        // Physical enamel shell. The opening is real; no full opaque cube
        // or invisible collider fills the chamber.
        Part(t,"Oven base",new Vector3(0,.034f,0),new Vector3(.68f,.044f,.615f),steel,true);
        Part(t,"Oven roof",new Vector3(0,.515f,0),new Vector3(.68f,.042f,.615f),steel,true);
        Part(t,"Oven left case",new Vector3(-.315f,.271f,0),new Vector3(.05f,.465f,.615f),steel,true);
        Part(t,"Oven right case",new Vector3(.315f,.271f,0),new Vector3(.05f,.465f,.615f),steel,true);
        Part(t,"Oven rear case",new Vector3(0,.271f,.285f),new Vector3(.58f,.465f,.045f),steel,true);
        Part(t,"Oven chamber floor",new Vector3(0,.063f,0),new Vector3(.58f,.016f,.55f),interior,false);
        Part(t,"Dark chamber back",new Vector3(0,.26f,.257f),new Vector3(.57f,.39f,.014f),interior,false);
        Part(t,"Oven chamber left lining",new Vector3(-.286f,.26f,0),new Vector3(.012f,.39f,.55f),interior,false);
        Part(t,"Oven chamber right lining",new Vector3(.286f,.26f,0),new Vector3(.012f,.39f,.55f),interior,false);
        // Front control fascia and trim define the real opening clearance.
        Part(t,"Oven control fascia",new Vector3(0,.435f,-.31f),new Vector3(.68f,.152f,.034f),dark,true);
        Part(t,"Oven display glass",new Vector3(-.065f,.448f,-.331f),new Vector3(.225f,.065f,.008f),display,false);
        Part(t,"Oven indicator trim",new Vector3(.085f,.458f,-.332f),new Vector3(.022f,.019f,.007f),steel,false);
        Part(t,"Oven heating indicator",new Vector3(.085f,.458f,-.337f),new Vector3(.014f,.012f,.007f),power,false);
        var release=Part(t,"Oven door release button",new Vector3(-.263f,.431f,-.337f),new Vector3(.055f,.036f,.026f),releaseMaterial,true);
        Knob(t,new Vector3(.18f,.432f,-.344f),steel,dark);
        Knob(t,new Vector3(.266f,.432f,-.344f),steel,dark);
        // Side vents, rail guides, top/bottom elements and small feet are
        // bounded detail geometry; only the real casing/door own collisions.
        for(int i=0;i<7;i++)
            Part(t,"Roof vent",new Vector3(-.18f+i*.06f,.538f,.16f),new Vector3(.038f,.004f,.10f),dark,false);
        for(int side=-1;side<=1;side+=2)
        {
            for(int i=0;i<3;i++)
                Part(t,"Rack guide",new Vector3(side*.272f,.12f+i*.09f,0),new Vector3(.025f,.012f,.50f),rackMetal,false);
            Part(t,"Oven foot",new Vector3(side*.24f,.014f,-.22f),new Vector3(.10f,.028f,.075f),dark,false);
            Part(t,"Oven foot",new Vector3(side*.24f,.014f,.22f),new Vector3(.10f,.028f,.075f),dark,false);
        }
        for(int i=0;i<3;i++)
        {
            Part(t,"Upper heating element",new Vector3(0,.477f,-.17f+i*.17f),new Vector3(.48f,.012f,.012f),heater,false);
            Part(t,"Lower heating element",new Vector3(0,.084f,-.17f+i*.17f),new Vector3(.48f,.010f,.012f),heater,false);
        }
        // Actual hinge. From vertical closed to horizontal open, door
        // exposes the tray path; the tray moves only after it has opened.
        var pivot=new GameObject("Oven door hinge").transform;pivot.SetParent(t,false);
        pivot.localPosition=new Vector3(0,.075f,-.316f);
        var door=new GameObject("Oven door physical panel");door.transform.SetParent(pivot,false);
        door.transform.localPosition=new Vector3(0,.163f,0);
        var doorBody=door.AddComponent<BoxCollider>();doorBody.size=new Vector3(.63f,.326f,.025f);
        Part(pivot,"Oven glass window",new Vector3(0,.163f,0),new Vector3(.535f,.242f,.018f),glass,false);
        Part(pivot,"Oven door frame left",new Vector3(-.291f,.163f,0),new Vector3(.048f,.326f,.034f),dark,false);
        Part(pivot,"Oven door frame right",new Vector3(.291f,.163f,0),new Vector3(.048f,.326f,.034f),dark,false);
        Part(pivot,"Oven door frame bottom",new Vector3(0,.020f,0),new Vector3(.63f,.04f,.034f),dark,false);
        Part(pivot,"Oven door frame top",new Vector3(0,.306f,0),new Vector3(.63f,.04f,.034f),dark,false);
        for(int side=-1;side<=1;side+=2)
            Part(pivot,"Door handle mount",new Vector3(side*.21f,.295f,-.028f),new Vector3(.035f,.035f,.043f),steel,false);
        var handle=Part(pivot,"Oven door handle",new Vector3(0,.295f,-.048f),new Vector3(.46f,.032f,.037f),steel,true);

        Vector3 closed=root.transform.position+new Vector3(0,.14f,0);
        Vector3 open=root.transform.position+new Vector3(0,.14f,-.69f);
        var rails=new Transform[2];
        for(int i=0;i<2;i++)
            rails[i]=Part(t,"Telescoping oven rail",new Vector3(i==0?-.275f:.275f,.115f,0),
                new Vector3(.025f,.016f,.48f),rackMetal,false).transform;
        var tray=OvenTray.Create(oven,t,open,rackMetal);
        // Front fascia underside is lower than the roof. Cargo must pass
        // through that actual aperture, not simply fit the chamber height.
        float ceiling=root.transform.position.y+.435f-.076f;
        oven.Configure(tray,pivot,handle.GetComponent<Collider>(),release.GetComponent<Collider>(),rails,heater,power,closed,open,ceiling);
        return oven;
    }

    static Material MaterialOf(string name)
    {
        var go=GameObject.Find(name);return go?go.GetComponent<Renderer>()?.sharedMaterial:null;
    }

    static GameObject Part(Transform parent,string name,Vector3 position,Vector3 size,Material material,bool physical)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;
        if(parent)go.transform.SetParent(parent,false);
        go.transform.localPosition=position;go.transform.localScale=size;
        if(material)go.GetComponent<Renderer>().sharedMaterial=material;
        var col=go.GetComponent<Collider>();
        if(!physical){col.enabled=false;Object.Destroy(col);}
        return go;
    }

    static void Knob(Transform parent,Vector3 p,Material steel,Material dark)
    {
        var knob=GameObject.CreatePrimitive(PrimitiveType.Cylinder);knob.name="Knurled oven dial";
        knob.transform.SetParent(parent,false);knob.transform.localPosition=p;
        knob.transform.localRotation=Quaternion.Euler(90f,0,0);
        knob.transform.localScale=new Vector3(.055f,.016f,.055f);
        knob.GetComponent<Renderer>().sharedMaterial=steel;
        var body=knob.GetComponent<Collider>();body.enabled=false;Object.Destroy(body);
        Part(parent,"Oven dial marker",p+new Vector3(0,.016f,-.017f),new Vector3(.006f,.020f,.004f),dark,false);
    }

    static Bounds WorldBounds(Collider collider)
    {
        // Runtime primitive transforms are authored synchronously, but
        // collider.bounds can lag behind before PhysX sync in a player build.
        if(collider is BoxCollider box)
        {
            Vector3 half=box.size*.5f;
            Bounds result=new Bounds(box.transform.TransformPoint(box.center),Vector3.zero);
            for(int x=-1;x<=1;x+=2)
            for(int y=-1;y<=1;y+=2)
            for(int z=-1;z<=1;z+=2)
                result.Encapsulate(box.transform.TransformPoint(box.center+
                    Vector3.Scale(half,new Vector3(x,y,z))));
            return result;
        }
        return collider.bounds;
    }

    public static bool FrameCamera(Camera camera)
    {
        if(!camera||!CookerGameFlow.IsFreeCooking)return false;
        var left=GameObject.Find("Counter");var right=GameObject.Find(WorktopName);
        if(!left||!right||!left.TryGetComponent(out Collider a)||!right.TryGetComponent(out Collider b))return false;
        float min=WorldBounds(a).min.x,max=WorldBounds(b).max.x,center=(min+max)*.5f;
        Vector3 p=new Vector3(center,2.95f,-1.66f);
        // Actual viewport checks keep the entire original work surface and
        // new oven accessible even in supported narrower windows.
        var samples=new[]{
            new Vector3(min+.025f,.055f,-.62f),new Vector3(min+.025f,.10f,.78f),
            new Vector3(max-.025f,.055f,-.62f),new Vector3(max-.025f,.58f,.69f),
            new Vector3(center,.055f,-.62f)};
        for(int i=0;i<14;i++)
        {
            camera.transform.position=p;bool fits=true;
            foreach(var sample in samples)
            {
                Vector3 v=camera.WorldToViewportPoint(sample);
                if(v.z<=0||v.x<.025f||v.x>.975f||v.y<.025f||v.y>.975f){fits=false;break;}
            }
            if(fits)return true;
            p-=camera.transform.forward*.13f;
        }
        camera.transform.position=p;
        return true;
    }
}
