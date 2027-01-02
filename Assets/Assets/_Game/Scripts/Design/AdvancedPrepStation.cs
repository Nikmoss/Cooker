using UnityEngine;

// A single auxiliary worktop for the reusable food-preparation systems.
// This is actual support geometry, not an inventory UI or unreachable shelf.
public static class AdvancedPrepStation
{
    const float CenterX=2.28f, Width=.76f, Top=.05f;
    static GameObject Box(string title,Vector3 position,Vector3 size,Material material,bool support)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name=title;obj.transform.position=position;obj.transform.localScale=size;
        if(material)obj.GetComponent<Renderer>().sharedMaterial=material;
        if(!support)
        {
            var c=obj.GetComponent<Collider>();c.enabled=false;Object.Destroy(c);
        }
        return obj;
    }
    static Material MaterialOf(string name)
    {
        var obj=GameObject.Find(name);
        return obj?obj.GetComponent<Renderer>()?.sharedMaterial:null;
    }

    static bool InstallWorktop()
    {
        if(GameObject.Find("Advanced prep counter") || !GameObject.Find("Right prep counter"))return false;
        Material top=MaterialOf("Right prep counter"), cabinet=MaterialOf("Right prep cabinet carcass");
        Material front=MaterialOf("Right prep cabinet top drawer"), pulls=MaterialOf("Right prep warm metal pull");
        Box("Advanced prep counter",new Vector3(CenterX,0,.084f),new Vector3(Width,.1f,1.48f),top,true);
        Box("Advanced prep cabinet",new Vector3(CenterX,-.427f,.084f),new Vector3(Width-.025f,.755f,1.43f),cabinet,false);
        foreach(float y in new[]{-.153f,-.359f,-.588f})
        {
            Box("Advanced prep cabinet front",new Vector3(CenterX,y,-.644f),new Vector3(Width-.056f,.18f,.035f),front,false);
            Box("Advanced prep brass pull",new Vector3(CenterX,y+.009f,-.673f),new Vector3(.20f,.014f,.021f),pulls,false);
        }
        // Keep the entire enlarged workspace reachable at both 16:9 / 4:3.
        // Camera orientation, input, and physical support logic stay unchanged.
        if(Camera.main)Camera.main.transform.position=new Vector3(.80f,2.40f,-1.35f);

        return true;
    }

    public static void InstallDemo()
    {
        if(!InstallWorktop())return;
        MixingSupply.SpawnBowl(new Vector3(2.42f,Top+MixingSupply.BowlSize.y*.5f,-.39f));
        VesselCup.Spawn(new Vector3(2.575f,Top+.055f*.5f,-.09f));
        VesselCup.SpawnPlatingSpoon(new Vector3(2.36f,Top+.022f*.5f,-.60f));
        MixingSupply.SpawnJar(new Vector3(2.18f,Top+MixingSupply.JarSize.y*.5f,.56f),MixIngredient.Sugar,300f);
        MixingSupply.SpawnJar(new Vector3(2.50f,Top+MixingSupply.JarSize.y*.5f,.56f),MixIngredient.Acid,100f);
    }

    public static void Install()
    {
        if(!InstallWorktop())return;
        BreadingSupply.Install(new Vector3(2.05f,Top,-.43f),new Vector3(2.05f,Top,-.17f),new Vector3(2.05f,Top,.09f));
        MixingSupply.SpawnBowl(new Vector3(2.42f,Top+MixingSupply.BowlSize.y*.5f,-.39f));
        MixingSupply.SpawnMixer(new Vector3(2.42f,Top+MixingSupply.MixerSize.y*.5f,.14f));
        VesselCup.Spawn(new Vector3(2.575f,Top+.055f*.5f,-.09f));
        VesselCup.SpawnPlatingSpoon(new Vector3(2.36f,Top+.022f*.5f,-.60f));
        MixingSupply.SpawnJar(new Vector3(2.02f,Top+MixingSupply.JarSize.y*.5f,.56f),MixIngredient.Flour,500f);
        MixingSupply.SpawnJar(new Vector3(2.18f,Top+MixingSupply.JarSize.y*.5f,.56f),MixIngredient.Sugar,300f);
        MixingSupply.SpawnJar(new Vector3(2.34f,Top+MixingSupply.JarSize.y*.5f,.56f),MixIngredient.Milk,400f);
        MixingSupply.SpawnJar(new Vector3(2.50f,Top+MixingSupply.JarSize.y*.5f,.56f),MixIngredient.Acid,100f);
        SpawnChili(new Vector3(2.58f,Top+.065f,.35f));
    }

    public static void SpawnChili(Vector3 center)
    {
        var data=Resources.Load<SeasoningData>("CookerArt/Chili");
        if(!data||GameObject.Find("Chili shaker"))return;
        AudioClip clip=null;
        foreach(var existing in Object.FindObjectsByType<Shaker>(FindObjectsSortMode.None))
            if(existing&&existing.shake){clip=existing.shake;break;}
        // Real upright cylinder support; the proxy keeps its collider and
        // existing held shaker interaction. The imported kitchen stays intact.
        Vector3 size=new Vector3(.065f,.065f,.065f); // Unity cylinder is 2 units tall.
        var root=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        root.name="Chili shaker";
        root.transform.localScale=size;
        root.transform.position=center;
        root.GetComponent<Renderer>().sharedMaterial=EggVisual.CreateMaterial("Red chili powder",data.color,.24f);
        root.AddComponent<Grabbable>();
        var shaker=root.AddComponent<Shaker>();
        shaker.Configure(data,30f,clip);
        var cap=EggVisual.CreateMaterial("Chili shaker cap",new Color(.30f,.035f,.018f),.45f);
        MixingSupply.Part(root.transform,"Red perforated cap",PrimitiveType.Cylinder,
            new Vector3(0,.84f,0),new Vector3(1.03f,.15f,1.03f),cap);
    }
}
