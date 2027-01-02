using UnityEngine;

// A real Free Cooking produce extension; runtime support and finite food
// are created from one authored catalog. No per-ingredient source branches.
public static class GenericIngredientSupplies
{
    public const string CatalogPath="CookerArt/Ingredients/FreeCookingCatalog";
    public const string WorktopName="Produce counter";
    public static void Install()
    {
        if(!CookerGameFlow.IsFreeCooking||GameObject.Find(WorktopName))return;
        var catalog=Resources.Load<IngredientSupplyCatalog>(CatalogPath);
        var existing=GameObject.Find("Advanced prep counter");
        if(!catalog||!existing||catalog.entries==null)return;
        var top=GameObject.CreatePrimitive(PrimitiveType.Cube);top.name=WorktopName;
        top.transform.SetPositionAndRotation(catalog.counterCenter,Quaternion.identity);
        top.transform.localScale=catalog.counterSize;
        top.GetComponent<Renderer>().sharedMaterial=existing.GetComponent<Renderer>().sharedMaterial;
        var support=top.GetComponent<Collider>();
        var cabinet=GameObject.CreatePrimitive(PrimitiveType.Cube);cabinet.name="Produce cabinet";
        cabinet.transform.position=catalog.counterCenter+new Vector3(0,-.427f,0);
        cabinet.transform.localScale=new Vector3(catalog.counterSize.x-.025f,.755f,catalog.counterSize.z-.05f);
        var source=GameObject.Find("Advanced prep cabinet");
        if(source)cabinet.GetComponent<Renderer>().sharedMaterial=source.GetComponent<Renderer>().sharedMaterial;
        var cabinetCollider=cabinet.GetComponent<Collider>();cabinetCollider.enabled=false;Object.Destroy(cabinetCollider);
        var handles=GameObject.Find("Advanced prep brass pull");
        if(handles)
        {
            for(int i=0;i<2;i++)
            {
                var grip=GameObject.CreatePrimitive(PrimitiveType.Cube);grip.name="Produce drawer pull";
                grip.transform.position=catalog.counterCenter+new Vector3(0,-.185f-i*.24f,-catalog.counterSize.z*.5f-.012f);
                grip.transform.localScale=new Vector3(.19f,.014f,.021f);
                grip.GetComponent<Renderer>().sharedMaterial=handles.GetComponent<Renderer>().sharedMaterial;
                var body=grip.GetComponent<Collider>();body.enabled=false;Object.Destroy(body);
            }
        }
        foreach(var entry in catalog.entries)
        {
            if(entry==null||!entry.ingredient)continue;
            var data=entry.ingredient;
            if(data.PhysicalProfile==null||!data.appearanceProfile)
            {Debug.LogWarning("Produce catalog requires physical and appearance profiles: "+data.name);continue;}
            var dimensions=data.DefaultDimensions;
            for(int i=0;i<Mathf.Clamp(entry.count,1,24);i++)
            {
                var slot=entry.firstSlot+entry.spacing*i;
                Vector3 desired=catalog.counterCenter+new Vector3(slot.x,0f,slot.y);
                if(!MixingSupply.TrySupportedCenter(desired,dimensions,false,out Vector3 center,support))
                {Debug.LogWarning("Produce catalog slot blocked for "+data.name+" #"+(i+1));continue;}
                Spawn(data,center);
            }
        }
        if(catalog.blends!=null)foreach(var entry in catalog.blends)
        {
            if(entry==null||!entry.blend)continue;
            for(int i=0;i<Mathf.Clamp(entry.count,1,24);i++)
            {
                var slot=entry.firstSlot+entry.spacing*i;
                Vector3 desired=catalog.counterCenter+new Vector3(slot.x,0f,slot.y);
                if(!MixingSupply.TrySupportedCenter(desired,MixingSupply.JarSize,false,out Vector3 center,support))
                {Debug.LogWarning("Blend catalog slot blocked for "+entry.blend.name+" #"+(i+1));continue;}
                MixingSupply.SpawnBlendJar(center,entry.blend);
            }
        }
        if(Camera.main)
        {
            Vector3 position=catalog.cameraPosition;
            // The broad station remains reachable in 16:9 and narrower
            // supported windows, without altering the established view angle.
            if(Camera.main.aspect<1.55f)
            {
                float extra=Mathf.Clamp((1.55f-Camera.main.aspect)*1.5f,0f,.45f);
                position+=new Vector3(0,extra,-extra*.58f);
            }
            Camera.main.transform.position=position;
        }
    }
    public static FoodState Spawn(IngredientData data,Vector3 center)
    {
        if(!data||data.PhysicalProfile==null||!data.appearanceProfile)return null;
        GameObject root=GameObject.CreatePrimitive(PrimitiveType.Cube);root.SetActive(false);
        root.name=string.IsNullOrEmpty(data.displayName)?data.name:data.displayName;
        root.transform.SetPositionAndRotation(center,Quaternion.identity);root.transform.localScale=data.DefaultDimensions;
        root.AddComponent<Grabbable>();var food=root.AddComponent<FoodState>();
        food.data=data;food.amount=data.DefaultMassGrams;root.AddComponent<FoodVisual>();
        root.SetActive(true);return food;
    }
}
