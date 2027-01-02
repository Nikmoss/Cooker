using UnityEngine;
public sealed class MixBowlVisual:MonoBehaviour
{
    Material bowlMaterial,highlightMaterial;
    Mesh bowlMesh;
    BowlLiquidSurface fill;
    readonly Transform[] lumps=new Transform[9];
    Transform stir;
    void Awake()
    {
        GetComponent<Renderer>().enabled=false;
        bowlMesh=EggMeshFactory.Bowl();
        bowlMaterial=EggVisual.CreateMaterial("Steel bowl",new Color(.62f,.70f,.77f),.44f,.83f);
        highlightMaterial=EggVisual.CreateMaterial("Swirl",new Color(.98f,.92f,.65f),.55f);
        var bowl=new GameObject("Open bowl");bowl.transform.SetParent(transform,false);
        bowl.AddComponent<MeshFilter>().sharedMesh=bowlMesh;
        bowl.AddComponent<MeshRenderer>().sharedMaterials=new[]{bowlMaterial,bowlMaterial};
        fill=new BowlLiquidSurface(transform,"Batch surface");
        stir=new GameObject("Mixture whirl").transform;stir.SetParent(transform,false);
        for(int i=0;i<lumps.Length;i++)
            lumps[i]=MixingSupply.Part(stir,"Aeration / curd / dough detail",PrimitiveType.Sphere,Vector3.zero,Vector3.one,highlightMaterial);
    }
    public void Refresh(MixBatch batch,float agitation)
    {
        bool nonempty=batch.Mass>.001f;
        fill.Refresh(batch,agitation);stir.gameObject.SetActive(nonempty);
        if(!nonempty)return;
        var result=batch.Result==MixResult.Unmixed?batch.Candidate:batch.Result;
        BowlLiquidSurface.Appearance(batch,out Color color,out _,out float smooth,out _);
        float airy=result==MixResult.Meringue?batch.Aeration:0;
        bool dough=result==MixResult.Dough;
        float level=fill.LocalLevel;
        EggVisual.Paint(highlightMaterial,Color.Lerp(color,Color.white,.20f),smooth);
        if(agitation>0)stir.Rotate(Vector3.up,agitation*130f*Time.deltaTime,Space.Self);
        bool show=result==MixResult.Curdled||result==MixResult.Split||dough||airy>.15f;
        for(int i=0;i<lumps.Length;i++)
        {
            var t=lumps[i];t.gameObject.SetActive(show);
            if(!show)continue;
            float a=i*2.39996f,r=BowlSurfacePolicy.Radius(level)*.73f*Mathf.Sqrt((i+.5f)/lumps.Length);
            float peak=airy*.26f+(dough?.10f:0);
            t.localPosition=new Vector3(Mathf.Cos(a)*r,Mathf.Min(.43f,level+.012f+peak*.25f*Mathf.Sin(i*1.31f)),Mathf.Sin(a)*r);
            float size=(airy>.15f?.12f:dough?.18f:result==MixResult.Curdled?.06f:.035f)*Mathf.Clamp01(batch.Mass/25f);
            t.localScale=new Vector3(size,size*(dough||airy>.15f?1.1f:.3f),size);
        }
    }
    public float SurfaceY(Vector3 worldPoint)=>fill.SurfaceY(worldPoint);
    public void Impact(Vector3 worldPoint,float grams,MixBatch batch){if(grams>0){fill.SyncLevel(batch);fill.Impact(worldPoint,grams);}}
    void OnDestroy()
    {
        if(bowlMaterial)Destroy(bowlMaterial);fill?.Dispose();
        if(highlightMaterial)Destroy(highlightMaterial);if(bowlMesh)Destroy(bowlMesh);
    }
}
