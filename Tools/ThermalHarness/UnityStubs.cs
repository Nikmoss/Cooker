using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
namespace UnityEngine {
    public class DisallowMultipleComponent:Attribute{}
    public class RequireComponent:Attribute{public RequireComponent(Type t){}}
    public class HeaderAttribute:Attribute{public HeaderAttribute(string s){}}
    public class MinAttribute:Attribute{public MinAttribute(float f){}}
    public class RangeAttribute:Attribute{public RangeAttribute(float a,float b){}}
    public class HideInInspectorAttribute:Attribute{}
    public class SerializeField:Attribute{}
    public class TextAreaAttribute:Attribute{}
    public class CreateAssetMenuAttribute:Attribute{public string menuName;}
    public class Object {
        public string name;
        internal bool destroyed;
        public static implicit operator bool(Object o)=>o is not null && !o.destroyed;
        public static void Destroy(Object o){
            if(o is GameObject go){foreach(var c in go.Components){c.GetType().GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.Invoke(c,null);c.destroyed=true;} go.destroyed=true;}
            else if(o is Collider c)c.enabled=false;
            if(o is not null)o.destroyed=true;
        }
    }
    public class ScriptableObject:Object{}
    public enum PrimitiveType { Cylinder, Cube, Quad }
    public class GameObject:Object {
        internal readonly List<Component> Components=new();
        public readonly Transform transform=new();
        public GameObject(){transform.gameObject=this;}
        public bool activeSelf=true; public void SetActive(bool active){activeSelf=active;}
        public T AddComponent<T>() where T:Component,new()=>Add(new T());
        public T Add<T>(T c) where T:Component {c.gameObject=this; Components.Add(c);return c;}
        public T GetComponent<T>() where T:Component=>Components.OfType<T>().FirstOrDefault();
        public static GameObject CreatePrimitive(PrimitiveType p){var g=new GameObject();g.Add(new Renderer());g.Add(new Collider());return g;}
    }
    public class Component:Object {public GameObject gameObject;public Transform transform=>gameObject.transform;public T GetComponent<T>() where T:Component=>gameObject.GetComponent<T>(); public bool TryGetComponent<T>(out T found) where T:Component{found=GetComponent<T>();return found!=null;}}
    public class MonoBehaviour:Component{}
    public class Transform:Object {
        public GameObject gameObject; public T GetComponent<T>() where T:Component=>gameObject.GetComponent<T>();
        public Vector3 position,localScale=Vector3.one,localPosition;
        public bool flipped;
        public int quarterTurnsX;
        int Turns=>((quarterTurnsX+(flipped?2:0))%4+4)%4;
        public Vector3 lossyScale=>localScale;
        public Vector3 worldSize=>Turns%2==0?localScale:new(localScale.x,localScale.z,localScale.y);
        public void SetParent(Transform p,bool world){}
        static Vector3 RotateX(Vector3 v,int q)=>q switch {
            1=>new(v.x,-v.z,v.y),2=>new(v.x,-v.y,-v.z),3=>new(v.x,v.z,-v.y),_=>v};
        public Vector3 TransformDirection(Vector3 v)=>RotateX(v,Turns);
        public Vector3 TransformPoint(Vector3 v)=>position+TransformDirection(new(v.x*localScale.x,v.y*localScale.y,v.z*localScale.z));
        public Vector3 InverseTransformPoint(Vector3 p){var v=RotateX(p-position,(4-Turns)%4);return new(v.x/localScale.x,v.y/localScale.y,v.z/localScale.z);}
    }
    public struct Vector3 {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 zero=>new(0,0,0);public float this[int i]{get=>i==0?x:i==1?y:z;set{if(i==0)x=value;else if(i==1)y=value;else z=value;}}
        public static Vector3 up=>new(0,1,0);public static Vector3 down=>new(0,-1,0);public static Vector3 left=>new(-1,0,0);public static Vector3 right=>new(1,0,0);public static Vector3 forward=>new(0,0,1);public static Vector3 back=>new(0,0,-1);public static Vector3 one=>new(1,1,1);
        public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        public static Vector3 operator+(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator-(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator*(Vector3 a,float f)=>new(a.x*f,a.y*f,a.z*f);
    }
    public struct Vector2{public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}public float magnitude=>MathF.Sqrt(x*x+y*y);}
    public struct Bounds{public Vector3 min,max,center; public Bounds(Vector3 c,Vector3 s){center=c;min=c-s*.5f;max=c+s*.5f;}}
    public class Collider:Component{public bool enabled=true; public Bounds bounds=>new(transform.position,transform.worldSize);}
    public class Renderer:Component{public Bounds bounds=>new(transform.position,transform.worldSize);public Material sharedMaterial;public void SetPropertyBlock(MaterialPropertyBlock block){}}
    public class Material:Object{public bool HasProperty(string name)=>true;public Color GetColor(string name)=>Color.white;public float GetFloat(string name)=>0;}
    public class MaterialPropertyBlock{public void SetColor(string name,Color color){} public void SetFloat(string name,float value){}}
    public struct Color{public float a; public Color(float r,float g,float b,float a=1){this.a=a;}public static Color white=>new(1,1,1);public static Color Lerp(Color a,Color b,float t)=>a;}
    public static class Mathf{
        public static float Min(params float[] values)=>values.Min();public static float Max(float a,float b)=>MathF.Max(a,b);public static float Min(float a,float b)=>MathF.Min(a,b);public static float Abs(float a)=>MathF.Abs(a);public static float Pow(float a,float b)=>MathF.Pow(a,b);public static float Exp(float a)=>MathF.Exp(a);
        public static float Clamp(float a,float min,float max)=>Math.Clamp(a,min,max);public static float Clamp01(float a)=>Math.Clamp(a,0,1);public static float InverseLerp(float a,float b,float v)=>a==b?0:Clamp01((v-a)/(b-a));
        public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
        public static float MoveTowards(float a,float b,float max)=>MathF.Abs(b-a)<=max?b:a+MathF.Sign(b-a)*max;
    }
    public static class Time{public static float deltaTime;public static int frameCount;}
    public struct Rect{public Rect(float x,float y,float w,float h){}}
    public static class GUI{public static void Label(Rect r,string s){}}
}
namespace UnityEngine.Serialization{public class FormerlySerializedAsAttribute:Attribute{public FormerlySerializedAsAttribute(string s){}}}
namespace UnityEngine.InputSystem{
    public enum Key{H,J,K,B,LeftShift,RightShift}
    public class KeyControl{public bool wasPressedThisFrame;public bool isPressed;}
    public class Keyboard{public static Keyboard current=new();readonly Dictionary<Key,KeyControl> keys=new();public KeyControl this[Key k]=>keys.TryGetValue(k,out var v)?v:keys[k]=new();public KeyControl bKey=>this[Key.B];public KeyControl leftShiftKey=>this[Key.LeftShift];public KeyControl rightShiftKey=>this[Key.RightShift];}
}

// Actual generic appearance is tested in Unity, not this physical harness.
public sealed class IngredientAppearanceProfile : UnityEngine.ScriptableObject {}

// Actual owned MixBatch is exercised in oven rules; renderer/portion proxy is native Unity coverage.
public sealed class MixPortionAppearance:UnityEngine.Component
{
    public MixBatch Batch{get;private set;}
    public void Configure(MixBatch part)=>Batch=part;
}
// Presentation-only smooth liquid geometry is exercised in actual Unity.
public static class PanLiquidArt { public static void Apply(UnityEngine.GameObject visual) {} public static void Setup(object pan) {} public static void UpdateLayer(UnityEngine.GameObject visual,object pan,bool fat) {} }
// The scene-installed basket and all of its actual colliders are native Unity coverage.
public static class FryerBasket { public static void Install(object pan) {} }


// Mode fixture explicitly switches only the new Free Cooking sauce paths.
public static class CookerGameFlow {public static bool IsFreeCooking {get;set;}}
// Native PanMixture geometry is exercised in actual Unity, not this thermal-only fixture.
#if COOKER_THERMAL_PAN_STUB
public class PanMixture : UnityEngine.Component
{
    Pan pan;
    public static PanMixture FindOrAdd(Pan target)=>new PanMixture{pan=target};
    public bool TryTemperatureAt(UnityEngine.Vector3 point,out float temperature){temperature=pan.temperature;return false;}
    public bool HasAqueousCarrierAt(UnityEngine.Vector3 point)=>false;
    public bool TryAcceptFlavor(UnityEngine.Vector3 point,string id,TasteLoad load,double basis=0)=>false;
    public float Accept(MixBatch offered,float requested,UnityEngine.Vector3 point)
    {
        if(!pan.CanReceivePour(point))return 0;
        float accepted=UnityEngine.Mathf.Min(requested,offered.Mass,pan.FreeLiquidDepth/.0001f);
        pan.MixtureReservedDepth+=accepted*.0001f;
        return accepted;
    }
}

#endif
