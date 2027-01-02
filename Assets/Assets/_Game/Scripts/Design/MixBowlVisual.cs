using UnityEngine;
public sealed class MixBowlVisual:MonoBehaviour
{
    Material bowlMaterial,fillMaterial,highlightMaterial;
    Mesh bowlMesh;
    Transform fill;
    readonly Transform[] lumps=new Transform[9];
    Transform stir;
    void Awake()
    {
        GetComponent<Renderer>().enabled=false;
        bowlMesh=EggMeshFactory.Bowl();
        bowlMaterial=EggVisual.CreateMaterial("Steel bowl",new Color(.62f,.70f,.77f),.44f,.83f);
        fillMaterial=EggVisual.CreateMaterial("Mixture",new Color(.94f,.87f,.66f),.47f);
        highlightMaterial=EggVisual.CreateMaterial("Swirl",new Color(.98f,.92f,.65f),.55f);
        var bowl=new GameObject("Open bowl");bowl.transform.SetParent(transform,false);
        bowl.AddComponent<MeshFilter>().sharedMesh=bowlMesh;
        bowl.AddComponent<MeshRenderer>().sharedMaterials=new[]{bowlMaterial,bowlMaterial};
        fill=MixingSupply.Part(transform,"Batch surface",PrimitiveType.Sphere,new Vector3(0,-.07f,0),new Vector3(.84f,.22f,.84f),fillMaterial);
        stir=new GameObject("Mixture whirl").transform;stir.SetParent(transform,false);
        for(int i=0;i<lumps.Length;i++)
            lumps[i]=MixingSupply.Part(stir,"Aeration / curd / dough detail",PrimitiveType.Sphere,Vector3.zero,Vector3.one,highlightMaterial);
    }
    public void Refresh(MixBatch batch,float agitation)
    {
        bool nonempty=batch.Mass>.001f;
        fill.gameObject.SetActive(nonempty);stir.gameObject.SetActive(nonempty);
        if(!nonempty)return;
        var result=batch.Result==MixResult.Unmixed?batch.Candidate:batch.Result;
        float progress=batch.Progress;
        Color actual=Color.black;
        foreach(MixIngredient ingredient in System.Enum.GetValues(typeof(MixIngredient)))
            actual+=MixingSupply.IngredientColor(ingredient)*(batch[ingredient]/batch.Mass);
        actual.a=1;
        Color color=Color.Lerp(actual,MixingSupply.ResultColor(result),result==MixResult.Split||result==MixResult.Curdled?1f:progress);
        color=Color.Lerp(color,VesselTransfer.ColorOf(batch),Mathf.Clamp01(batch.CookProgress+batch.CookBrowning));
        float fullness=Mathf.Clamp01(batch.Mass/batch.MaxCapacity);
        float airy=result==MixResult.Meringue?batch.Aeration:0;
        bool dough=result==MixResult.Dough;
        float level=Mathf.Lerp(-.16f,.15f,fullness)+airy*.15f;
        fill.localPosition=new Vector3(0,level,0);
        fill.localScale=new Vector3(dough?.68f:.82f,Mathf.Lerp(.11f,.50f,fullness)+airy*.4f,dough?.65f:.82f);
        float smooth=dough||airy>.25f?.25f:result==MixResult.Split?.9f:.70f;
        EggVisual.Paint(fillMaterial,color,smooth);
        EggVisual.Paint(highlightMaterial,Color.Lerp(color,Color.white,.20f),smooth);
        if(agitation>0)stir.Rotate(Vector3.up,agitation*130f*Time.deltaTime,Space.Self);
        bool show=result==MixResult.Curdled||result==MixResult.Split||dough||airy>.15f||agitation>.01f;
        for(int i=0;i<lumps.Length;i++)
        {
            var t=lumps[i];t.gameObject.SetActive(show);
            if(!show)continue;
            float a=i*2.39996f,r=.28f*Mathf.Sqrt((i+.5f)/lumps.Length);
            float peak=airy*.26f+(dough?.10f:0);
            t.localPosition=new Vector3(Mathf.Cos(a)*r,level+.095f+peak*Mathf.Sin(i*1.31f),Mathf.Sin(a)*r);
            float size=airy>.15f?.19f:dough?.24f:result==MixResult.Curdled?.09f:.058f;
            t.localScale=new Vector3(size,size*(dough||airy>.15f?1.8f:.5f),size);
        }
    }
    public float SurfaceY(Vector3 worldPoint)
    {
        if(!fill||!fill.gameObject.activeSelf)return transform.TransformPoint(new Vector3(0,-.27f,0)).y;
        // Contents are a flattened ellipsoid. Solve its vertical top at the
        // actual XZ, clamping the edge to its baseline inside the bowl.
        Vector3 p=fill.InverseTransformPoint(worldPoint);
        float y=Mathf.Sqrt(Mathf.Max(0,.25f-p.x*p.x-p.z*p.z));
        return fill.TransformPoint(new Vector3(p.x,y,p.z)).y;
    }
    void OnDestroy()
    {
        if(bowlMaterial)Destroy(bowlMaterial);if(fillMaterial)Destroy(fillMaterial);
        if(highlightMaterial)Destroy(highlightMaterial);if(bowlMesh)Destroy(bowlMesh);
    }
}
