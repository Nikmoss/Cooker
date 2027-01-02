using System.Collections.Generic;
using UnityEngine;

// Actual ray-hit samples belong to the ingredient, not the shaker. This
// makes grains survive flipping, shrinking, and partitioning by the cutter.
// Nothing here is an authority for seasoning amounts or cooking.
[DisallowMultipleComponent]
public sealed class SeasoningVisualState : MonoBehaviour
{
    public const int LimitPerFood = 512;
    public const float MinimumSaltRemaining = .105f;

    [System.Serializable]
    public struct Deposit
    {
        public SeasoningData type;
        public int side;
        public Vector3 localPoint;
        public float size, angle, variation, visibleAt;
        public float remaining, toasted;
        [System.NonSerialized] public bool projected, onMesh;
        [System.NonSerialized] public Vector3 artPoint, artNormal;
    }

    public struct Grain
    {
        public Vector3 position, size;
        public Quaternion rotation;
        public Color color;
    }

    // Serialized so a cut clone has the component; InheritCut replaces the
    // list explicitly before Unity destroys the source object.
    [SerializeField] List<Deposit> deposits = new();
    Mesh projectedMesh;
    Vector3[] vertices, normals;
    readonly int[][] triangles = new int[6][];
    readonly Dictionary<SeasoningData,int> typeCounts=new();

    public int SampleCount => deposits.Count;

    public static bool IsPepper(SeasoningData type) =>
        type != null && type.FlavorIngredient==MixIngredient.Pepper;
    public static bool IsChili(SeasoningData type) =>
        type != null && type.FlavorIngredient==MixIngredient.Chili;

    public static void Record(FoodState food, SeasoningData type, int side, Vector3 proxyPoint,
                              float size, float angle, float variation, float visibleAt)
    {
        if (!food || !type || side < 0 || side >= 6) return;
        var state = food.GetComponent<SeasoningVisualState>();
        if (state == null) state = food.gameObject.AddComponent<SeasoningVisualState>();
        // Normalize tiny floating-point errors on the original BoxCollider.
        for (int axis = 0; axis < 3; axis++)
            proxyPoint[axis] = Mathf.Clamp(proxyPoint[axis], -.5f, .5f);
        state.Add(new Deposit {
            type = type, side = side, localPoint = proxyPoint, size = size,
            angle = angle, variation = variation, visibleAt = visibleAt,
            remaining = 1f, toasted = 0f
        });
    }

    void Add(Deposit deposit)
    {
        if (deposits.Count >= LimitPerFood)
        {
            // Prefer a dissolved sample. Otherwise a type below its fair
            // share takes space from the most populous other type; when at
            // its share, it replaces its own oldest sample. This keeps all
            // three authored seasoning colors visible under the same cap.
            int oldest = deposits.FindIndex(d => d.remaining < MinimumSaltRemaining);
            if (oldest < 0)
            {
                typeCounts.Clear();
                typeCounts[deposit.type]=0;
                foreach(var existing in deposits)
                {
                    if(!existing.type)continue;
                    typeCounts.TryGetValue(existing.type,out int count);
                    typeCounts[existing.type]=count+1;
                }
                bool own=SeasoningAppearance.EvictOwnType(typeCounts[deposit.type],LimitPerFood,typeCounts.Count);
                SeasoningData victim=deposit.type;
                if(!own)
                {
                    int biggest=-1;
                    foreach(var kv in typeCounts)
                        if(kv.Key!=deposit.type&&kv.Value>biggest){biggest=kv.Value;victim=kv.Key;}
                }
                oldest=deposits.FindIndex(d=>d.type==victim);
            }
            deposits.RemoveAt(oldest >= 0 ? oldest : 0);
        }
        deposits.Add(deposit);
    }

    public static void InheritCut(FoodState source, FoodState copy, int axis, float from, float to, int newFace)
    {
        var old = source.GetComponent<SeasoningVisualState>();
        if (old == null) return;
        var next = copy.GetComponent<SeasoningVisualState>();
        if (next == null) next = copy.gameObject.AddComponent<SeasoningVisualState>();
        next.deposits = new List<Deposit>(old.deposits.Count);
        foreach (var original in old.deposits)
        {
            if (!SeasoningAppearance.TryRemapCut(original.localPoint, original.side,
                axis, from, to, newFace, out Vector3 remapped)) continue;
            var d = original;
            d.localPoint = remapped;
            d.projected = false;
            d.onMesh = false;
            next.deposits.Add(d);
        }
        next.projectedMesh = null;
    }

    // The true art mesh is often smaller than the collider (rounded potato,
    // irregular steak). Ray-project once onto its face triangles; no colliders
    // or hovering grains are added. Projection is cached until a new cut
    // replaces the mesh. Mesh coordinates are food-root local.
    bool PrepareMesh()
    {
        Transform art = transform.Find("Cooker Food Art");
        var filter = art ? art.GetComponent<MeshFilter>() : null;
        Mesh mesh = filter ? filter.sharedMesh : null;
        if (mesh == null || mesh.subMeshCount < 6) return false;
        if (projectedMesh == mesh) return true;
        projectedMesh = mesh;
        vertices = mesh.vertices;
        normals = mesh.normals;
        for (int i = 0; i < 6; i++) triangles[i] = mesh.GetTriangles(i);
        for (int i = 0; i < deposits.Count; i++)
        {
            var d = deposits[i];
            d.projected = false;
            deposits[i] = d;
        }
        return true;
    }

    void Project(ref Deposit d)
    {
        var n = FoodState.Sides[d.side];
        Vector3 origin = d.localPoint + n * .8f;
        Vector3 direction = -n;
        float nearest = float.PositiveInfinity;
        int[] tris = triangles[d.side];
        d.projected = true;
        d.onMesh = false;
        for (int i = 0; i < tris.Length; i += 3)
        {
            int ia = tris[i], ib = tris[i+1], ic = tris[i+2];
            Vector3 a = vertices[ia], edge1 = vertices[ib] - a, edge2 = vertices[ic] - a;
            Vector3 p = Vector3.Cross(direction, edge2);
            float det = Vector3.Dot(edge1, p);
            if (Mathf.Abs(det) < .0000001f) continue;
            float inverse = 1f / det;
            Vector3 t = origin - a;
            float u = Vector3.Dot(t, p) * inverse;
            if (u < -.00001f || u > 1.00001f) continue;
            Vector3 q = Vector3.Cross(t, edge1);
            float v = Vector3.Dot(direction, q) * inverse;
            if (v < -.00001f || u + v > 1.00001f) continue;
            float distance = Vector3.Dot(edge2, q) * inverse;
            if (distance < 0f || distance >= nearest) continue;
            Vector3 normal = normals.Length == vertices.Length
                ? ((1f-u-v)*normals[ia] + u*normals[ib] + v*normals[ic]).normalized
                : Vector3.Cross(edge1, edge2).normalized;
            // Do not stick to the back of a curved corner.
            if (Vector3.Dot(normal, n) < .20f) continue;
            nearest = distance;
            d.artPoint = origin + direction * distance;
            d.artNormal = normal;
            d.onMesh = true;
        }
    }

    // Updates and emits only this seasoning type. The shaker assembles one
    // explicit world-space mesh regardless of food/cut count. Do not pack
    // settled grains through ParticleSystem mesh vertices/rotation streams.
    public int AppendGrains(FoodState food, SeasoningData type,
                            Grain[] grains, int count, float now, float dt)
    {
        bool ready = PrepareMesh();
        bool pepper = IsPepper(type), chili = IsChili(type);
        var normalMatrix = transform.localToWorldMatrix.inverse.transpose;
        for (int i = deposits.Count - 1; i >= 0; i--)
        {
            Deposit d = deposits[i];
            if (d.type != type || d.visibleAt > now) continue;
            float temperature = food.surfaceTemp[d.side], moisture = food.moisture[d.side];
            float elapsed = Mathf.Min(dt, Mathf.Max(0f, now - d.visibleAt));
            if (pepper||chili)
                d.toasted = SeasoningAppearance.PepperToast(d.toasted, temperature, moisture, elapsed);
            else
                d.remaining = SeasoningAppearance.SaltRemaining(d.remaining, temperature, moisture, elapsed);
            if (d.remaining < MinimumSaltRemaining)
            {
                deposits.RemoveAt(i);
                continue;
            }
            if (ready && !d.projected) Project(ref d);
            deposits[i] = d;
            if (!ready || !d.onMesh || count >= grains.Length) continue;

            Vector3 normal = normalMatrix.MultiplyVector(d.artNormal).normalized;
            float size = d.size * (pepper||chili ? 1f - .17f*d.toasted : Mathf.Sqrt(d.remaining));
            float warmth = d.variation;
            Color color = chili
                ? Color.Lerp(Color.Lerp(new Color(.49f,.065f,.018f),new Color(.97f,.28f,.055f),warmth),
                             new Color(.22f,.035f,.008f),d.toasted*.72f)
                : pepper
                ? Color.Lerp(Color.Lerp(new Color(.115f,.073f,.043f), new Color(.53f,.36f,.20f), warmth),
                             new Color(.065f,.038f,.025f), d.toasted*.88f)
                : Color.Lerp(Color.Lerp(new Color(.76f,.72f,.62f), new Color(1f,.98f,.90f), warmth),
                             new Color(.66f,.55f,.39f), 1f-d.remaining);
            Quaternion orientation = Quaternion.FromToRotation(Vector3.up, normal) *
                                     Quaternion.AngleAxis(d.angle, Vector3.up);
            grains[count++] = new Grain
            {
                position = transform.TransformPoint(d.artPoint) + normal * (size * .075f),
                size = new Vector3(size, size * Mathf.Lerp(.55f, 1.1f, d.variation)*(chili?.54f:1f),
                                   size * Mathf.Lerp(.60f, 1.16f, 1f-d.variation)),
                color = color,
                rotation = orientation
            };
        }
        return count;
    }
}
