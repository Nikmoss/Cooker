using UnityEngine;

public sealed class EggBowlVisual : MonoBehaviour
{
    Mesh bowlMesh,liquidMesh,yolkMesh;
    Material bowlMaterial,liquidMaterial,yolkMaterial;
    Transform liquid;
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
        bowlMesh=EggMeshFactory.Bowl(); liquidMesh=EggMeshFactory.WhitePad(false,true);yolkMesh=EggMeshFactory.Yolk();
        bowlMaterial=EggVisual.CreateMaterial("Brushed mixing bowl",new Color(.66f,.70f,.73f),.42f,.78f);
        liquidMaterial=EggVisual.CreateMaterial("Bowl egg mixture",new Color(.92f,.86f,.66f),.65f);
        yolkMaterial=EggVisual.CreateMaterial("Bowl yolks",new Color(1f,.48f,.04f),.78f);
        Part("Bowl art",bowlMesh,bowlMaterial,Vector3.zero,Vector3.one);
        liquid=Part("Bowl contents",liquidMesh,liquidMaterial,new Vector3(0,-.10f,0),new Vector3(.86f,.34f,.86f));
        liquid.gameObject.SetActive(false);
        for(int i=0;i<3;i++)
        {
            yolks[i]=Part("Raw yolk",yolkMesh,yolkMaterial,Vector3.zero,new Vector3(.22f,.24f,.22f));
            yolks[i].gameObject.SetActive(false);
        }
    }

    public void Refresh(EggBowl bowl,bool mixing)
    {
        bool full=bowl.TotalGrams>.01f;
        liquid.gameObject.SetActive(full);
        if (!full)
        {
            foreach(var y in yolks) y.gameObject.SetActive(false);
            return;
        }
        float fraction=Mathf.Clamp01(bowl.TotalGrams/EggBowl.Capacity);
        float level=Mathf.Lerp(-.14f,.20f,fraction);
        liquid.localPosition=new Vector3(0,level,0);
        liquid.localScale=new Vector3(.78f+.11f*fraction,.20f+.42f*fraction,.78f+.11f*fraction);
        Color contents=bowl.Batch.OnlyEgg?
            Color.Lerp(new Color(.83f,.85f,.72f),new Color(1f,.66f,.10f),bowl.Mixing):
            VesselTransfer.ColorOf(bowl.Batch);
        EggVisual.Paint(liquidMaterial,contents,.67f,bowl.Batch.OnlyEgg?Mathf.Lerp(.36f,1f,bowl.Mixing):1f);
        int count=bowl.Batch.OnlyEgg?Mathf.Clamp(Mathf.CeilToInt(bowl.YolkGrams/18.01f),0,3):0;
        float remain=1f-bowl.Mixing;
        for(int i=0;i<3;i++)
        {
            bool show=i<count && remain>.06f;
            yolks[i].gameObject.SetActive(show);
            if(!show) continue;
            float angle=i*2.0944f+(mixing?Time.time*6.2f:0f);
            float radius=count==1?0f:.19f;
            yolks[i].localPosition=new Vector3(Mathf.Cos(angle)*radius,level+.04f,Mathf.Sin(angle)*radius);
            yolks[i].localScale=new Vector3(.25f,.31f,.25f)*Mathf.Sqrt(remain);
        }
    }

    void OnDestroy()
    {
        if(bowlMesh)Destroy(bowlMesh);if(liquidMesh)Destroy(liquidMesh);if(yolkMesh)Destroy(yolkMesh);
        if(bowlMaterial)Destroy(bowlMaterial);if(liquidMaterial)Destroy(liquidMaterial);if(yolkMaterial)Destroy(yolkMaterial);
    }
}
