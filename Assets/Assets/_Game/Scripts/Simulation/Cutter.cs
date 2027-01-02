using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[RequireComponent(typeof(GrabController))]
public class Cutter : MonoBehaviour
{
    [SerializeField] float bladeLength = 0.35f;
    [SerializeField, Min(.005f)] float minimumPieceWidth = .015f;
    [SerializeField, Range(0, .25f)] float midpointSnap = .12f;
    public AudioClip chop;
    [Range(0, 1)] public float chopVolume = 1;

    GrabController grab;
    bool across; // R switches the world-aligned cutting plane.
    bool rHeld = true, cHeld = true;
    readonly List<Cut> candidates = new();
    readonly List<LineRenderer> highlights = new();
    LineRenderer blade;
    Material bladeMaterial, validMaterial, invalidMaterial;
    Vector3 previewPoint;
    bool snapped;

    struct Cut
    {
        public FoodState food;
        public int axis;
        public float fraction;
        public Bounds bounds;
    }

    public int PreviewCount => candidates.Count;
    public bool Across => across;
    public bool SnappedToMidpoint => snapped;
    public Vector3 PreviewPoint => previewPoint;

    void Awake() => grab = GetComponent<GrabController>();

    void Start()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (!shader) shader = Shader.Find("Sprites/Default");
        bladeMaterial = MakeMaterial(shader, new Color(.93f,.77f,.35f));
        validMaterial = MakeMaterial(shader, new Color(.16f,1f,.64f));
        invalidMaterial = MakeMaterial(shader, new Color(.92f,.27f,.23f));
        blade = MakeLine("Knife path", .003f, bladeMaterial);
        blade.enabled = false;
    }

    Material MakeMaterial(Shader shader, Color color)
    {
        var m = new Material(shader);
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        return m;
    }

    LineRenderer MakeLine(string name, float width, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.startWidth = line.endWidth = width;
        line.sharedMaterial = material;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    static bool Edge(bool pressed, ref bool latch)
    {
        bool edge = pressed && !latch;
        latch = pressed;
        return edge;
    }

    // Grab updates its virtual pointer first. Planning and execution use the
    // same candidate snapshot in LateUpdate, eliminating preview/action drift.
    void LateUpdate()
    {
        var keyboard = Keyboard.current;
        bool rotate = Edge(keyboard != null && keyboard.rKey.isPressed, ref rHeld);
        bool cut = Edge(keyboard != null && keyboard.cKey.isPressed, ref cHeld);

        if (keyboard == null || !grab.InputActive || grab.Holding)
        {
            ClearPreview();
            return;
        }
        if (rotate) across = !across;
        var cam = Camera.main;
        if (!cam || !Physics.Raycast(cam.ScreenPointToRay(grab.Pointer), out RaycastHit hit))
        {
            ClearPreview();
            return;
        }
        var focus = hit.collider.GetComponent<FoodState>();
        bool free = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        PlanCut(hit.point, focus, across, !free);
        DrawPreview();
        if (cut) ExecutePreview();
    }

    // Public entry uses the same deterministic plan as the visible preview.
    // Useful to test exact placements and multi-piece cuts without private state.
    public int PlanCut(Vector3 point, FoodState focus, bool horizontal, bool snapToMiddle = true)
    {
        across = horizontal;
        candidates.Clear();
        snapped = false;
        int planeAxis = across ? 2 : 0;
        int bladeAxis = across ? 0 : 2;
        Vector3 normal = across ? Vector3.forward : Vector3.right;

        if (!Eligible(focus)) focus = FindFocus(point, planeAxis, bladeAxis);
        if (focus != null && snapToMiddle)
        {
            Bounds b = focus.GetComponent<Renderer>().bounds;
            float width = b.size[planeAxis];
            if (Mathf.Abs(point[planeAxis] - b.center[planeAxis]) <= width * midpointSnap)
            {
                point[planeAxis] = b.center[planeAxis];
                snapped = true;
            }
        }

        previewPoint = point;
        if (focus == null) return 0;
        foreach (var food in FoodState.All)
        {
            if (!Eligible(food) || food.data != focus.data) continue;
            Bounds bounds = food.GetComponent<Renderer>().bounds;
            // Do not cut an entire food item if the preview blade only clips
            // its corner. It must actually span the full width of that piece.
            if (bounds.min[bladeAxis] < point[bladeAxis] - bladeLength / 2f - .002f ||
                bounds.max[bladeAxis] > point[bladeAxis] + bladeLength / 2f + .002f) continue;
            if (point[planeAxis] <= bounds.min[planeAxis] || point[planeAxis] >= bounds.max[planeAxis]) continue;

            Transform t = food.transform;
            int axis = 0;
            float alignment = -1;
            for (int i = 0; i < 3; i++)
            {
                Vector3 localAxis = Vector3.zero;
                localAxis[i] = 1;
                float d = Mathf.Abs(Vector3.Dot(t.TransformDirection(localAxis), normal));
                if (d > alignment) { alignment = d; axis = i; }
            }
            if (alignment < .985f) continue; // no fictitious diagonal cut on tilted food.
            Vector3 planePoint = t.position;
            planePoint[planeAxis] = point[planeAxis];
            float fraction = t.InverseTransformPoint(planePoint)[axis];
            float width = Mathf.Abs(t.lossyScale[axis]);
            float a = (.5f + fraction) * width, b = (.5f - fraction) * width;
            // Actual thickness, not an arbitrary normalized 10% rejection.
            if (a < minimumPieceWidth - .0001f || b < minimumPieceWidth - .0001f) continue;
            candidates.Add(new Cut { food = food, axis = axis, fraction = fraction, bounds = bounds });
        }
        candidates.Sort((a,b) =>
        {
            int order = a.bounds.center[bladeAxis].CompareTo(b.bounds.center[bladeAxis]);
            return order != 0 ? order : a.food.GetInstanceID().CompareTo(b.food.GetInstanceID());
        });
        return candidates.Count;
    }

    static bool Eligible(FoodState food)
    {
        if (!food || food.amount <= .001f || !food.data || food.GetComponent<EggState>()) return false;
        if (FoodDropPhysics.Moving(food)||food.PhysicalProfile!=null&&!food.PhysicalProfile.canCut) return false;
        var col = food.GetComponent<Collider>();
        return col && col.enabled && food.GetComponent<Renderer>();
    }

    FoodState FindFocus(Vector3 p, int plane, int length)
    {
        // Clicking a gap between adjacent fries still finds the nearest
        // intersecting ingredient, but cannot select unrelated distant food.
        FoodState result = null;
        float best = float.PositiveInfinity;
        foreach (var food in FoodState.All)
        {
            if (!Eligible(food)) continue;
            Bounds b = food.GetComponent<Renderer>().bounds;
            float lateral = Mathf.Max(0, Mathf.Max(b.min[plane]-p[plane], p[plane]-b.max[plane]));
            float along = Mathf.Max(0, Mathf.Max(b.min[length]-p[length], p[length]-b.max[length]));
            if (lateral > .012f || along > bladeLength/2f) continue;
            float score = lateral * 4f + along + .02f * Mathf.Abs(b.center[length]-p[length]);
            if (score < best) { best = score; result = food; }
        }
        return result;
    }

    void DrawPreview()
    {
        if (!blade) return;
        blade.enabled = true;
        blade.sharedMaterial = candidates.Count > 0 ? bladeMaterial : invalidMaterial;
        Vector3 direction = across ? Vector3.right : Vector3.forward;
        float y = previewPoint.y + .006f;
        Vector3 center = new Vector3(previewPoint.x, y, previewPoint.z);
        blade.SetPosition(0, center - direction * bladeLength/2f);
        blade.SetPosition(1, center + direction * bladeLength/2f);

        while (highlights.Count < candidates.Count)
            highlights.Add(MakeLine("Valid cut segment", .006f, validMaterial));
        int axis = across ? 0 : 2;
        for (int i = 0; i < highlights.Count; i++)
        {
            LineRenderer line = highlights[i];
            line.enabled = i < candidates.Count;
            if (!line.enabled) continue;
            var b = candidates[i].bounds;
            Vector3 a = previewPoint, z = previewPoint;
            a.y = z.y = b.max.y + .005f;
            a[axis] = b.min[axis];
            z[axis] = b.max[axis];
            line.SetPosition(0,a);
            line.SetPosition(1,z);
        }
    }

    void ClearPreview()
    {
        candidates.Clear();
        snapped = false;
        if (blade) blade.enabled = false;
        foreach (var line in highlights) if (line) line.enabled = false;
    }

    // Execute exactly the candidates last previewed; never re-raycast.
    public int ExecutePreview()
    {
        if (grab != null && grab.Holding) { ClearPreview(); return 0; }
        int count = 0;
        foreach (var cut in candidates)
        {
            if (!Eligible(cut.food)) continue;
            var food = cut.food;
            int axis = cut.axis;
            float c = cut.fraction;
            int plus = axis == 0 ? 3 : axis == 1 ? 0 : 4;
            int minus = axis == 0 ? 2 : axis == 1 ? 1 : 5;
            float width = Mathf.Abs(food.transform.lossyScale[axis]);
            float gap = Mathf.Min(.004f, Mathf.Min(.5f+c,.5f-c)*width*.15f);
            // No frame with the original and the new colliders simultaneously
            // active. Clone both before removing this FoodState from the registry.
            var sourceCollider = food.GetComponent<Collider>();
            sourceCollider.enabled = false;
            Piece(food,axis,-.5f,c,plus,-gap);
            Piece(food,axis,c,.5f,minus,gap);
            food.gameObject.SetActive(false);
            Destroy(food.gameObject);
            count++;
        }
        Physics.SyncTransforms();
        ClearPreview();
        if (count > 0 && chop && Camera.main)
            AudioSource.PlayClipAtPoint(chop, Camera.main.transform.position, chopVolume);
        return count;
    }

    void Piece(FoodState src, int a, float from, float to, int cutSide, float gap)
    {
        Transform t = src.transform;
        Vector3 local = Vector3.zero;
        local[a] = (from + to) * .5f;
        Vector3 dir = Vector3.zero;
        dir[a] = 1;
        Vector3 pos = t.TransformPoint(local) + t.TransformDirection(dir) * gap;

        var copy = Instantiate(src.gameObject, t.parent).GetComponent<FoodState>();
        // A same-frame completed drop may still have its kinematic body
        // scheduled for destruction. Never inherit temporary drop ownership.
        if(copy.TryGetComponent<Rigidbody>(out var temporary))Destroy(temporary);
        foreach (Transform child in copy.transform) Destroy(child.gameObject);
        copy.name = src.name;
        Vector3 s = t.localScale;
        s[a] *= to - from;
        copy.transform.localScale = s;
        copy.transform.position = pos;

        copy.moisture = (float[])src.moisture.Clone();
        copy.browning = (float[])src.browning.Clone();
        copy.surface = (float[])src.surface.Clone();
        copy.surfaceTemp = (float[])src.surfaceTemp.Clone();
        copy.isCut = (bool[])src.isCut.Clone();
        copy.moisture[cutSide] = src.FreshCutMoisture;
        copy.browning[cutSide] = 0;
        copy.surface[cutSide] = 0;
        copy.surfaceTemp[cutSide] = src.core;
        copy.isCut[cutSide] = true;
        copy.InheritDoneness(src, cutSide);
        foreach (var d in copy.seasonings) d.sides[cutSide] = 0;
        copy.TasteSeasoning = src.TasteSeasoning.Slice(a,from,to,cutSide);
        copy.TasteCooking = src.TasteCooking.Slice(src.browning,src.transform.lossyScale,src.CookingFlavorBasisGrams,src.data.tasteSavoryPotential,a,from,to,cutSide);
        SeasoningVisualState.InheritCut(src, copy, a, from, to, cutSide);
        BreadingCoating.InheritCut(src, copy, a, from, to, cutSide);
        SurfaceMixtureCoating.InheritCut(src,copy,a,from,to,cutSide);
        FoodInfusion.InheritCut(src,copy,a,from,to,cutSide);
        MixPortionAppearance.InheritCut(src,copy,to-from);

        copy.InheritFatSlice(src, a, from, to);
        copy.meltInitialized = false;
        copy.GetComponent<Collider>().enabled = true;
    }

    void OnGUI()
    {
        if (!ServiceSession.KitchenHudVisible) return;
        if (grab.Holding || !grab.InputActive || !blade || !blade.enabled) return;
        string label = candidates.Count == 0 ? "No valid cut" :
            $"C: cut {candidates.Count} piece{(candidates.Count == 1 ? "" : "s")}{(snapped ? "  ·  MIDPOINT" : "")}";
        GUI.Label(new Rect(10, Screen.height - 54, 630, 24), $"{label}  |  R: direction  ·  Ctrl: free cut");
    }

    void OnDisable() => ClearPreview();
    void OnDestroy()
    {
        if (bladeMaterial) Destroy(bladeMaterial);
        if (validMaterial) Destroy(validMaterial);
        if (invalidMaterial) Destroy(invalidMaterial);
    }
}
