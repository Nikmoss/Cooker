using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Physical docking and a visible rotating beater. Toggle N while pointing at
// dock/bowl; it can keep whisking while the player meters oil into the bowl.
[RequireComponent(typeof(Collider))]
public sealed class StandMixer : MonoBehaviour
{
    public static readonly List<StandMixer> All=new();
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
    void Update()
    {
        Docked=null;
        foreach(var bowl in MixBowl.All)
        {
            if(!bowl||bowl.IsHeld||!bowl.Upright)continue;
            Vector3 d=bowl.transform.position-transform.position;
            if(d.x*d.x+d.z*d.z>.025f*.025f)continue;
            if(Mathf.Abs(bowl.transform.position.y-MixingSupply.BowlSize.y*.5f-body.bounds.max.y)>.012f)continue;
            Docked=bowl;break;
        }
        if(!Docked)Running=false;
        bool key=Keyboard.current!=null&&Keyboard.current.nKey.isPressed;
        bool edge=key&&!held;held=key;
        if(edge&&Docked&&Focused())Toggle();
        if(beater&&Running)beater.Rotate(Vector3.up,900f*Time.deltaTime,Space.Self);
        KitchenSfx.DriveLoop(motor,Running&&Docked&&grab&&grab.InputActive,.25f,3.8f,1.8f);
        if(indicator)indicator.SetColor("_BaseColor",Running?new Color(.15f,.95f,.38f):new Color(.24f,.2f,.15f));
    }
    public bool Toggle()
    {
        if(!Docked)return false;
        Running=!Running;return true;
    }
    bool Focused()
    {
        if(!grab||!grab.InputActive||grab.Holding||!Camera.main)return false;
        return Physics.Raycast(Camera.main.ScreenPointToRay(grab.Pointer),out RaycastHit hit,5f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
            (hit.collider==body||(Docked&&hit.collider.GetComponent<MixBowl>()==Docked));
    }
    void OnGUI()
    {
        if(!Focused())return;
        GUI.Label(new Rect(10,Screen.height-174,560,24),
            !Docked?"Place mixing bowl on mixer base":
            Running?"Stand mixer running • N stop (meter ingredients while running)":"Stand mixer • N start");
    }
}
