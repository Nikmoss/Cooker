using System;
using UnityEngine;

// A reusable original-volume art description. Nothing here determines food
// identity, scoring, grams, colliders, or its thermal/physical traits.
[CreateAssetMenu(menuName="Cooking/Appearance Profile")]
public sealed class IngredientAppearanceProfile:ScriptableObject
{
    [Serializable]
    public class ShapeLobe
    {
        public Vector3 center=Vector3.one*.5f;
        public Vector3 radius=Vector3.one*.49f;
        public Vector3 rotation;
        [Range(1.2f,6f)] public float power=2f;
        [Range(0,12)] public int lobes;
        [Range(0,.15f)] public float lobing;
        [Range(-.75f,.75f)] public float taper;
        [Range(0,2)] public int taperAxis=1;
        public Color exteriorTint=Color.white,interiorTint=Color.white;

        public float Metric(Vector3 q)
        {
            Vector3 p=q-center;
            if(rotation.sqrMagnitude>.00001f)p=Quaternion.Inverse(Quaternion.Euler(rotation))*p;
            p=new Vector3(p.x/Mathf.Max(.008f,Mathf.Abs(radius.x)),p.y/Mathf.Max(.008f,Mathf.Abs(radius.y)),p.z/Mathf.Max(.008f,Mathf.Abs(radius.z)));
            int axis=Mathf.Clamp(taperAxis,0,2),a=(axis+1)%3,b=(axis+2)%3;
            float taperScale=Mathf.Max(.25f,1f+taper*Mathf.Clamp(p[axis],-1f,1f));
            float radial=taperScale;
            if(lobes>0&&lobing>.0001f)radial*=1f+lobing*Mathf.Cos(Mathf.Atan2(p[b],p[a])*lobes);
            p[a]/=radial;p[b]/=radial;
            float n=Mathf.Clamp(power,1.2f,6f);
            return Mathf.Pow(Mathf.Abs(p.x),n)+Mathf.Pow(Mathf.Abs(p.y),n)+Mathf.Pow(Mathf.Abs(p.z),n);
        }
    }
    [Serializable]
    public class PigmentVolume
    {
        public Vector3 center=Vector3.one*.5f;
        public Vector3 radius=Vector3.one*.15f;
        public Vector3 rotation;
        public Color tint=Color.white;
        [Range(0,1)] public float strength=1f;
        public bool exterior=true,interior=true;
        public float Weight(Vector3 q)
        {
            Vector3 p=q-center;
            if(rotation.sqrMagnitude>.00001f)p=Quaternion.Inverse(Quaternion.Euler(rotation))*p;
            p=new Vector3(p.x/Mathf.Max(.005f,Mathf.Abs(radius.x)),p.y/Mathf.Max(.005f,Mathf.Abs(radius.y)),p.z/Mathf.Max(.005f,Mathf.Abs(radius.z)));
            return Mathf.Clamp01(strength)*Mathf.SmoothStep(0f,1f,1f-p.sqrMagnitude);
        }
    }
    [Header("Shape in original normalized ingredient coordinates (0–1)")]
    public Vector3 anchor=Vector3.one*.5f;
    [Range(13,41)] public int gridResolution=25;
    public ShapeLobe[] shape=new[]{new ShapeLobe()};
    public PigmentVolume[] pigments=Array.Empty<PigmentVolume>();
    [Range(0,.12f)] public float unionBlend=.025f;
    [Header("Authored material")]
    public Color rawSkin=Color.white,cookedSkin=Color.white;
    public Texture2D skinMap,skinNormal,cutMap,cutNormal,crustMap,crustNormal;
    [Range(0,1)] public float drySmoothness=.27f,wetSmoothness=.63f;
    [Range(0,1)] public float normalStrength=.25f,crustNormalStrength=.24f;
    [Range(.25f,5f)] public float textureScale=1f;
    public int GridSize=>Mathf.Clamp(gridResolution,13,41);
    public float Metric(Vector3 q)
    {
        if(shape==null||shape.Length==0)return ((q-Vector3.one*.5f)*2f).sqrMagnitude;
        float m=float.PositiveInfinity,k=Mathf.Clamp(unionBlend,0f,.12f);
        foreach(var lobe in shape)
        {
            if(lobe==null)continue;
            float v=lobe.Metric(q);
            if(float.IsPositiveInfinity(m)){m=v;continue;}
            if(k>.0001f){float h=Mathf.Max(k-Mathf.Abs(v-m),0f)/k;m=Mathf.Min(v,m)-h*h*k*.25f;}
            else m=Mathf.Min(m,v);
        }
        return float.IsInfinity(m)?((q-Vector3.one*.5f)*2f).sqrMagnitude:m;
    }
    public Color Tint(Vector3 q,bool exterior)
    {
        Color c=Color.white;float best=float.PositiveInfinity;
        if(shape!=null)foreach(var lobe in shape)
        {
            if(lobe==null)continue;float metric=lobe.Metric(q);
            if(metric<best){best=metric;c=exterior?lobe.exteriorTint:lobe.interiorTint;}
        }
        if(pigments!=null)foreach(var region in pigments)
            if(region!=null&&(exterior?region.exterior:region.interior))
                c=Color.Lerp(c,region.tint,region.Weight(q));
        c.a=1f;return c;
    }
}
