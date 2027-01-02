using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Physical docking and a visible rotating beater. Snap an upright bowl
// near the base; N controls a seated bowl without pixel-perfect raycast focus.
// It can keep whisking while the player meters oil into the bowl.
[RequireComponent(typeof(Collider))]
public sealed class StandMixer : MonoBehaviour
{
    public static readonly List<StandMixer> All=new();
    const float SnapRadius=.095f,DockRadius=.045f,DockHeightTolerance=.018f;
    public bool Running {get;private set;}
    public MixBowl Docked {get;private set;}
    GrabController grab;
    Transform beater;
    bool held=true;
    Collider body;
    Material indicator;
    AudioSource motor;
    void OnEnable()=>All.Add(this);
    void OnDisable(){All.Remove(this);if(motor){motor.Stop();motor.volume=0f;}}
    void Awake(){body=GetComponent<Collider>();}
    void Start(){grab=FindAnyObjectByType<GrabController>();motor=KitchenSfx.CreateLoop(transform,KitchenSound.MixerMotor);}
    public void Configure(Transform blade,Material light){beater=blade;indicator=light;}

    public static bool TrySnapTarget(MixBowl bowl,Vector3 desired,out Vector3 target)
    {
        target=desired;
        if(!bowl||!bowl.Upright)return false;
        StandMixer best=null;float bestDistance=SnapRadius*SnapRadius;
        foreach(var mixer in All)
        {
            if(!mixer||!mixer.isActiveAndEnabled||!mixer.body||!mixer.body.enabled||
                (mixer.Docked&&mixer.Docked!=bowl))continue;
            Vector3 d=desired-mixer.transform.position;
            float distance=d.x*d.x+d.z*d.z;
            if(distance>bestDistance)continue;
            best=mixer;bestDistance=distance;
        }
        if(!best)return false;
        target.x=best.transform.position.x;target.z=best.transform.position.z;
        return true;
    }

    void RefreshDock()
    {
        Docked=null;
        if(!body||!body.enabled)return;
        foreach(var bowl in MixBowl.All)
        {
            if(!bowl||bowl.IsHeld||!bowl.Upright)continue;
            var col=bowl.GetComponent<Collider>();
            if(!col||!col.enabled)continue;
            Vector3 d=col.bounds.center-body.bounds.center;
            if(d.x*d.x+d.z*d.z>DockRadius*DockRadius)continue;
            if(Mathf.Abs(col.bounds.min.y-body.bounds.max.y)>DockHeightTolerance)continue;
            Docked=bowl;break;
        }
    }

    // Single mixer needs no aiming. If more are added later, choose the
    // seated mixer closest to the real virtual cursor rather than toggling all.
    bool SelectedForKey()
    {
        if(!Docked||!grab||!grab.InputActive)return false;
        if(All.Count==1||!Camera.main)return true;
        StandMixer selected=null;float nearest=float.PositiveInfinity;
        foreach(var mixer in All)
        {
            if(!mixer)continue;
            mixer.RefreshDock();
            if(!mixer.Docked)continue;
            Vector3 screen=Camera.main.WorldToScreenPoint(mixer.transform.position+Vector3.up*.12f);
            if(screen.z<=0)continue;
            float distance=((Vector2)screen-grab.Pointer).sqrMagnitude;
            if(distance>=nearest)continue;
            selected=mixer;nearest=distance;
        }
        return selected==this;
    }

    void Update()
    {
        RefreshDock();
        if(!Docked)Running=false;
        bool key=Keyboard.current!=null&&Keyboard.current.nKey.isPressed;
        bool edge=key&&!held;held=key;
        if(edge&&SelectedForKey())Toggle();
        if(beater&&Running)beater.Rotate(Vector3.up,900f*Time.deltaTime,Space.Self);
        KitchenSfx.DriveLoop(motor,Running&&Docked&&grab&&grab.InputActive,.25f,3.8f,1.8f);
        if(indicator)indicator.SetColor("_BaseColor",Running?new Color(.15f,.95f,.38f):new Color(.24f,.2f,.15f));
    }
    public bool Toggle()
    {
        if(!Docked)return false;
        Running=!Running;return true;
    }
    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        if(!grab||!grab.InputActive||!Camera.main)return;
        Vector3 p=Camera.main.WorldToScreenPoint(transform.position+Vector3.up*.27f);
        if(p.z<=0)return;
        float width=Screen.width<1100?182f:214f;
        float x=Mathf.Clamp(p.x-width*.5f,6f,Screen.width-width-6f);
        float y=Mathf.Clamp(Screen.height-p.y-37f,72f,Screen.height-65f);
        string state=!Docked?"MIXER  |  Drop bowl on base":Running?"MIXER  |  Running • N stop":"MIXER  |  Ready • N start";
        GUI.Box(new Rect(x,y,width,25f),state);
    }
}
