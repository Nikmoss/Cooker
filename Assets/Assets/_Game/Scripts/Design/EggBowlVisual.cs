using UnityEngine;

public sealed class EggBowlVisual : MonoBehaviour
{
    Mesh bowlMesh,yolkMesh;
    Material bowlMaterial,yolkMaterial;
    BowlLiquidSurface liquid;
    readonly Transform[] yolks=new Transform[3];

    Transform Part(string name,Mesh mesh,Material material,Vector3 p,Vector3 s)
    {
        var go=new GameObject(name);go.transform.SetParent(transform,false);
        go.transform.localPosition=p;go.transform.localScale=s;
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials=new[]{material,material};
        return go.transform;
    }

    void Awake()
    {
        GetComponent<Renderer>().enabled=false;
        bowlMesh=EggMeshFactory.Bowl();yolkMesh=EggMeshFactory.Yolk();
        bowlMaterial=EggVisual.CreateMaterial("Brushed mixing bowl",new Color(.66f,.70f,.73f),.42f,.78f);
        yolkMaterial=EggVisual.CreateMaterial("Bowl yolks",new Color(1f,.48f,.04f),.78f);
        Part("Bowl art",bowlMesh,bowlMaterial,Vector3.zero,Vector3.one);
        liquid=new BowlLiquidSurface(transform,"Bowl contents");
        for(int i=0;i<3;i++)
        {
            yolks[i]=Part("Raw yolk",yolkMesh,yolkMaterial,Vector3.zero,new Vector3(.22f,.24f,.22f));
            yolks[i].gameObject.SetActive(false);
        }
    }

    public void Refresh(EggBowl bowl,bool mixing)
    {
        bool full=bowl.TotalGrams>.01f;
        liquid.Refresh(bowl.Batch,mixing?1f:0f);
        if (!full)
        {
            foreach(var y in yolks) y.gameObject.SetActive(false);
            return;
        }
        float level=liquid.LocalLevel;
        int count=bowl.Batch.OnlyEgg?Mathf.Clamp(Mathf.CeilToInt(bowl.YolkGrams/18.01f),0,3):0;
        float remain=1f-bowl.Mixing;
        for(int i=0;i<3;i++)
        {
            bool show=i<count && remain>.06f;
            yolks[i].gameObject.SetActive(show);
            if(!show) continue;
            float angle=i*2.0944f+(mixing?Time.time*6.2f:0f);
            float radius=count==1?0f:.19f;
            yolks[i].localPosition=new Vector3(Mathf.Cos(angle)*radius,Mathf.Min(.42f,level+.025f),Mathf.Sin(angle)*radius);
            yolks[i].localScale=new Vector3(.25f,.31f,.25f)*Mathf.Sqrt(remain);
        }
    }

    public float SurfaceY(Vector3 worldPoint)=>liquid.SurfaceY(worldPoint);
    public void Impact(Vector3 worldPoint,float grams,MixBatch batch){if(grams>0){liquid.SyncLevel(batch);liquid.Impact(worldPoint,grams);}}
    void OnDestroy()
    {
        if(bowlMesh)Destroy(bowlMesh);liquid?.Dispose();if(yolkMesh)Destroy(yolkMesh);
        if(bowlMaterial)Destroy(bowlMaterial);if(yolkMaterial)Destroy(yolkMaterial);
    }
}
