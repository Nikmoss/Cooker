using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// A real mass-owning mixing vessel, not a seasoning or recipe checkbox.
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Grabbable),typeof(Collider))]
public sealed class EggBowl : MonoBehaviour
{
    public static readonly List<EggBowl> All = new();
    public const float Capacity=EggMixModel.Capacity;
    readonly EggMixModel mixture=new();
    public float WhiteGrams=>mixture.WhiteGrams;
    public float YolkGrams=>mixture.YolkGrams;
    public float DiscardedShellGrams=>mixture.DiscardedShellGrams;
    public float TotalGrams=>mixture.TotalGrams;
    public float Mixing=>mixture.Mixing;
    public float Temperature=>mixture.Temperature;
    public bool Beaten=>mixture.Beaten;
    Collider body;
    GrabController grab;
    EggBowlVisual visual;
    bool spaceHeld=true;
    float noticeUntil;string notice="";

    void OnEnable()=>All.Add(this);
    void OnDisable()=>All.Remove(this);
    void Awake()
    {
        body=GetComponent<Collider>();
        visual=gameObject.AddComponent<EggBowlVisual>();
    }
    void Start()=>grab=FindAnyObjectByType<GrabController>();

    public bool CanReceiveAt(Vector3 point)
    {
        if (!body || !body.enabled) return false;
        Vector3 d=point-transform.position;
        return new Vector2(d.x,d.z).magnitude<.075f &&
               d.y>=.02f && d.y<1.10f;
    }

    public bool TryAcceptEgg(EggState egg,GrabController controller)
    {
        if (!egg || !controller || !mixture.CanAccept(egg.Model) ||
            !CanReceiveAt(egg.transform.position)) return false;
        if (!controller.TryConsumeHeldSingle(egg.GetComponent<Grabbable>())) return false;
        // CanAccept was checked before releasing the held egg. This transfer
        // is synchronous: neither the bowl nor ingredient can change in between.
        mixture.Accept(egg.Model);
        egg.gameObject.SetActive(false);
        Destroy(egg.gameObject);
        return true;
    }

    // Consumption only after the destination has capacity for the actual
    // edible aliquot (no shell waste is transferred to a coating).
    public EggCookingModel TakeForCoating(float requestedGrams)=>mixture.TakeForCoating(requestedGrams);

    public bool TryPourIntoSkillet()
    {
        if (!Beaten || !EggSupply.TryFindBeatenPan(transform.position,TotalGrams,out Pan pan,
                                                  out Vector3 center,out Vector3 size)) return false;
        var model=mixture.PreviewTransfer();
        var created=EggSupply.Create(center,size,model);
        if (!created) return false;
        mixture.CommitTransfer();
        return true;
    }

    void Update()
    {
        var keyboard=Keyboard.current;
        bool space=keyboard!=null && keyboard.spaceKey.isPressed;
        bool edge=space&&!spaceHeld;spaceHeld=space;
        bool held=body && !body.enabled && grab && grab.HoldsSingle(GetComponent<Grabbable>());
        bool mixing=held && grab.InputActive && keyboard!=null && keyboard.mKey.isPressed &&
                    TotalGrams>.001f && !Beaten;
        if (mixing)
            mixture.AdvanceMix(Time.deltaTime);
        if (held && grab.InputActive && edge)
        {
            if (BreadingSupply.HandleWashPour(this,out string washNotice))
            {
                notice=washNotice;
                noticeUntil=Time.time+2.3f;
            }
            else if (!TryPourIntoSkillet())
            {
                notice=Beaten?"Move over an open shallow skillet or egg wash tray":"Hold M to beat the eggs first";
                noticeUntil=Time.time+2.3f;
            }
        }
        visual.Refresh(this,mixing);
    }

    void OnGUI()
    {
        if (!body || body.enabled) return;
        GUI.Box(new Rect(10,Screen.height-112,420,53),"");
        GUI.Label(new Rect(18,Screen.height-110,410,22),
            $"Mixing bowl: {TotalGrams:0}/{Capacity:0}g | {(Beaten?"Beaten":$"Beat {Mixing*100:0}%")}");
        GUI.Label(new Rect(18,Screen.height-88,410,22),Time.time<noticeUntil?notice:
            TotalGrams<=.01f?"Hold egg above bowl and press X":
            Beaten?"SPACE over skillet or egg wash tray":"Hold M to beat the eggs");
    }
}
