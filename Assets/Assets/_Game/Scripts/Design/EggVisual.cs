using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Each piece uses a bounded number of original low-poly meshes, no extra
// colliders and no generalized FoodVisual/steak shader dependency.
public sealed class EggVisual : MonoBehaviour
{
    Transform art;
    Transform whitePart;
    Material whiteTop,whiteBottom,yolkMaterial,shellMaterial;
    readonly List<Mesh> ownedMeshes=new();
    readonly List<Material> ownedMaterials=new();
    Texture2D shellTexture;
    EggCookingModel model;
    readonly List<Transform> curds=new();

    public static Material CreateMaterial(string name,Color color,float smooth,float metal=0f)
    {
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader=Shader.Find("Standard");
        var m=new Material(shader){name=name};
        m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smooth);
        m.SetFloat("_Metallic",metal);
        return m;
    }

    public static void Paint(Material m,Color color,float smooth,float alpha=1f)
    {
        if (!m) return;
        color.a=alpha;
        m.SetColor("_BaseColor",color);
        m.SetFloat("_Smoothness",smooth);
        bool transparent=alpha<.97f;
        bool wasTransparent=m.GetFloat("_Surface")>.5f;
        if (transparent==wasTransparent) return;
        m.SetFloat("_Surface",transparent?1f:0f);
        m.SetFloat("_Blend",0);
        m.SetFloat("_ZWrite",transparent?0f:1f);
        m.SetFloat("_SrcBlend",(float)(transparent?BlendMode.SrcAlpha:BlendMode.One));
        m.SetFloat("_DstBlend",(float)(transparent?BlendMode.OneMinusSrcAlpha:BlendMode.Zero));
        m.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha",(float)(transparent?BlendMode.OneMinusSrcAlpha:BlendMode.Zero));
        m.SetOverrideTag("RenderType",transparent?"Transparent":"Opaque");
        m.renderQueue=transparent?(int)RenderQueue.Transparent:(int)RenderQueue.Geometry;
        if (transparent) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetShaderPassEnabled("ShadowCaster",!transparent);
    }

    static Texture2D ShellTexture()
    {
        const int n=64;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Procedural shell pores",wrapMode=TextureWrapMode.Repeat,
            filterMode=FilterMode.Bilinear};
        var pixels=new Color32[n*n];
        uint state=0x87542a9du;
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            state^=state<<13;state^=state>>17;state^=state<<5;
            float u=(state&0xffff)/65535f;
            float shade=u>.965f?.73f+.12f*u:.92f+.08f*u;
            pixels[y*n+x]=new Color(shade,shade,shade,1f);
        }
        tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
    }

    Material Own(string name,Color color,float smooth)
    {
        Material m=CreateMaterial(name,color,smooth);ownedMaterials.Add(m);return m;
    }

    Transform Part(string name,Mesh mesh,Material bottom,Material top,Vector3 position,Vector3 scale)
    {
        var go=new GameObject(name);go.transform.SetParent(art,false);
        go.transform.localPosition=position;go.transform.localScale=scale;
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials=new[]{bottom,top};
        if(!ownedMeshes.Contains(mesh)) ownedMeshes.Add(mesh);
        return go.transform;
    }

    public void SetModel(EggCookingModel value)
    {
        if (model==value && art && value.Form==builtForm) return;
        Clear();model=value;builtForm=value.Form;
        art=new GameObject("Cooker Egg Art").transform;
        art.SetParent(transform,false);
        GetComponent<Renderer>().enabled=false;
        if (value.Form==EggForm.Shell)
        {
            float shade=(Mathf.Abs(GetInstanceID())%5)/4f;
            shellMaterial=Own("Egg shell",Color.Lerp(new Color(.82f,.68f,.50f),new Color(.91f,.80f,.63f),shade),.27f);
            shellTexture=ShellTexture();
            shellMaterial.SetTexture("_BaseMap",shellTexture);
            Part("Egg shell",EggMeshFactory.Whole(),shellMaterial,shellMaterial,Vector3.zero,Vector3.one);
        }
        else if (value.Form==EggForm.Peeled || value.Form==EggForm.BoiledHalf)
        {
            whiteTop=Own("Boiled white",new Color(.96f,.95f,.87f),.36f);
            whitePart=Part("Boiled white",value.Form==EggForm.Peeled?EggMeshFactory.Whole():EggMeshFactory.Half(),
                whiteTop,whiteTop,Vector3.zero,Vector3.one);
            if(value.Form==EggForm.BoiledHalf)
            {
                yolkMaterial=Own("Exposed boiled yolk",new Color(.97f,.61f,.10f),.38f);
                Part("Cut yolk",EggMeshFactory.WhitePad(false,true),yolkMaterial,yolkMaterial,
                     new Vector3(.012f,.51f,-.025f),new Vector3(.61f,.024f,.56f));
            }
        }
        else if(value.Form==EggForm.Fried || value.Form==EggForm.Poached)
        {
            bool poach=value.Form==EggForm.Poached;
            whiteTop=Own("Egg white top",Color.white,.58f);
            whiteBottom=Own("Egg white underside",Color.white,.55f);
            whitePart=Part("Egg white",EggMeshFactory.WhitePad(poach),whiteBottom,whiteTop,Vector3.zero,Vector3.one);
            yolkMaterial=Own("Egg yolk",new Color(1f,.50f,.037f),.79f);
            if(poach)
                Part("Yolk beneath poached white",EggMeshFactory.Yolk(),yolkMaterial,yolkMaterial,
                    new Vector3(0,-.04f,0),new Vector3(.54f,.52f,.54f));
            else
                Part("Yolk dome",EggMeshFactory.Yolk(),yolkMaterial,yolkMaterial,
                    new Vector3(.014f,.19f,-.023f),new Vector3(.43f,.57f,.44f));
        }
        else if(value.Form==EggForm.Scrambled)
        {
            whiteTop=Own("Scrambled curds",new Color(.96f,.70f,.18f),.47f);
            whiteBottom=whiteTop;
            Mesh curdMesh=EggMeshFactory.WhitePad(true);
            // Shared geometry per piece, irregular mound of cooked curds.
            for(int i=0;i<13;i++)
            {
                float a=i*2.39996323f,r=.34f*Mathf.Sqrt((i+.4f)/13f);
                Vector3 p=new Vector3(r*Mathf.Cos(a),-.13f+.05f*Mathf.Sin(i*2.1f),r*Mathf.Sin(a));
                var curd=Part("Soft curd",curdMesh,whiteTop,whiteTop,p,
                    new Vector3(.28f+.09f*Mathf.Sin(i*2.8f),.72f+.15f*Mathf.Cos(i*1.7f),.32f+.08f*Mathf.Cos(i*1.9f)));
                curd.localRotation=Quaternion.Euler(0,a*Mathf.Rad2Deg,0);
                curds.Add(curd);
            }
        }
        else
        {
            whiteTop=Own("Beaten egg top",new Color(.99f,.69f,.16f),.63f);
            whiteBottom=Own("Beaten egg underneath",new Color(.99f,.69f,.16f),.63f);
            whitePart=Part("Beaten egg / omelette",EggMeshFactory.WhitePad(false,true),whiteBottom,whiteTop,
                Vector3.zero,Vector3.one);
        }
        Refresh(value,false);
    }

    EggForm builtForm;
    static Color WhiteColor(float set,float brown)
    {
        Color c=Color.Lerp(new Color(.86f,.86f,.77f),new Color(.98f,.95f,.83f),set);
        c=Color.Lerp(c,new Color(.63f,.33f,.09f),Mathf.InverseLerp(.08f,.75f,brown));
        return Color.Lerp(c,new Color(.12f,.064f,.025f),Mathf.InverseLerp(.8f,1.5f,brown));
    }

    public void Refresh(EggCookingModel value,bool stir)
    {
        if (!art || value.Form!=builtForm) return;
        if (value.Form==EggForm.Shell)
        {
            if(value.ShellScorch>.05f)
                Paint(shellMaterial,Color.Lerp(new Color(.87f,.73f,.55f),new Color(.28f,.13f,.06f),value.ShellScorch),.24f);
            return;
        }
        if (value.Form==EggForm.Peeled || value.Form==EggForm.BoiledHalf)
        {
            if(yolkMaterial)
                Paint(yolkMaterial,Color.Lerp(new Color(1f,.47f,.025f),new Color(.96f,.78f,.24f),value.YolkSet),
                    Mathf.Lerp(.78f,.25f,value.YolkSet));
            return;
        }
        if (value.Form==EggForm.Fried || value.Form==EggForm.Poached)
        {
            Paint(whiteTop,WhiteColor(value.TopSet,value.TopBrown),Mathf.Lerp(.70f,.34f,value.TopSet),
                Mathf.Lerp(.34f,1f,Mathf.Sqrt(value.TopSet)));
            Paint(whiteBottom,WhiteColor(value.BottomSet,value.BottomBrown),Mathf.Lerp(.66f,.31f,value.BottomSet),
                Mathf.Lerp(.34f,1f,Mathf.Sqrt(value.BottomSet)));
            if (whitePart)
            {
                float spread=Mathf.Lerp(.65f,1f,value.Spread);
                whitePart.localScale=new Vector3(spread,1f,spread);
            }
            Paint(yolkMaterial,Color.Lerp(new Color(1f,.47f,.032f),new Color(.98f,.73f,.16f),value.YolkSet),
                Mathf.Lerp(.81f,.32f,value.YolkSet));
        }
        else
        {
            Color MixColor(float set,float brown)
            {
                Color c=Color.Lerp(new Color(1f,.52f,.065f),new Color(1f,.79f,.24f),set);
                return Color.Lerp(c,new Color(.32f,.14f,.035f),Mathf.InverseLerp(.15f,1.3f,brown));
            }
            Paint(whiteTop,MixColor(value.MixedSet,value.TopBrown),Mathf.Lerp(.72f,.30f,value.MixedSet));
            if (whiteBottom!=whiteTop)
                Paint(whiteBottom,MixColor(value.MixedSet,value.BottomBrown),Mathf.Lerp(.65f,.29f,value.MixedSet));
            if (whitePart && value.Form==EggForm.Beaten)
            {
                float spread=Mathf.Lerp(.65f,1f,value.Spread);
                whitePart.localScale=new Vector3(spread,1f,spread);
            }
            if(stir && value.Form==EggForm.Scrambled)
                for(int i=0;i<curds.Count;i++)
                    curds[i].localRotation=Quaternion.Euler(0,i*137.5f+Mathf.Sin(Time.time*11f+i)*12f,0);
        }
    }

    void Clear()
    {
        if (art){art.gameObject.SetActive(false);Destroy(art.gameObject);}
        foreach(var mesh in ownedMeshes) if(mesh) Destroy(mesh);
        foreach(var material in ownedMaterials) if(material) Destroy(material);
        ownedMeshes.Clear();ownedMaterials.Clear();curds.Clear();
        if(shellTexture) Destroy(shellTexture);
        shellTexture=null;whitePart=null;whiteTop=whiteBottom=yolkMaterial=shellMaterial=null;
    }
    void OnDestroy()=>Clear();
}
