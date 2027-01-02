using System.Collections.Generic;
using UnityEngine;

// A plated sauce is an independent garnish. The prototype tickets still grade
// their original food requirements, while this component measures sauce quality.
[RequireComponent(typeof(Plate), typeof(Collider))]
public class SaucePlate : MonoBehaviour
{
    const float MaxGrams = 150f;
    const float CellSize = .032f;
    readonly Dictionary<Vector2Int, Patch> patches = new();
    public SaucePortion Contents { get; private set; }
    public Material material;

    sealed class Patch
    {
        public SaucePortion portion;
        public Transform visual;
        public MaterialPropertyBlock properties = new();
    }

    public bool CanReceive(Vector3 worldPoint)
    {
        if (Contents.Grams >= MaxGrams - .001f) return false;
        Vector3 offset = worldPoint - transform.position;
        // The modeled plate has a flat center and a sloped rim. Keep every
        // small patch on the flat center, not hovering over the rim.
        if (new Vector2(offset.x, offset.z).magnitude > transform.lossyScale.x * .32f - .023f)
            return false;
        float top = GetComponent<Collider>().bounds.max.y;
        if (worldPoint.y < top || worldPoint.y > top + 1.2f) return false;
        // First version is a garnish on an exposed spot; no unsupported
        // sauce floating over or attached to food that can later be moved.
        foreach (var food in FoodState.All)
        {
            if (food == null || !food.GetComponent<Collider>().enabled) continue;
            Bounds bounds = food.GetComponent<Renderer>().bounds;
            if (bounds.min.y > top+.3f || bounds.max.y < top-.02f) continue;
            if (worldPoint.x >= bounds.min.x-.018f && worldPoint.x <= bounds.max.x+.018f &&
                worldPoint.z >= bounds.min.z-.018f && worldPoint.z <= bounds.max.z+.018f)
                return false;
        }
        return true;
    }

    public float Deposit(SaucePortion offered, Vector3 worldPoint)
    {
        if (offered.Grams <= .000001f || !CanReceive(worldPoint)) return 0f;
        SaucePortion accepted = offered.Fraction((MaxGrams-Contents.Grams)/offered.Grams);
        Vector3 offset = worldPoint-transform.position;
        var key = new Vector2Int(Mathf.RoundToInt(offset.x/CellSize), Mathf.RoundToInt(offset.z/CellSize));
        Vector3 position = transform.position+new Vector3(key.x*CellSize,0,key.y*CellSize);
        position.y = worldPoint.y;
        // Quantization may move a patch onto a food or the plate rim:
        // don't debit the spoon unless its actual deposited position is valid.
        if (!CanReceive(position)) return 0f;

        if (!patches.TryGetValue(key,out var patch))
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = "Plated sauce";
            obj.GetComponent<Collider>().enabled = false;
            Destroy(obj.GetComponent<Collider>());
            obj.transform.SetParent(transform, true);
            obj.transform.position = new Vector3(position.x, GetComponent<Collider>().bounds.max.y+.0015f,position.z);
            obj.GetComponent<Renderer>().sharedMaterial = material;
            patch = new Patch { visual = obj.transform };
            patches.Add(key,patch);
        }
        patch.portion = patch.portion.Plus(accepted);
        Contents = Contents.Plus(accepted);
        // Thin sauce spreads more than thick sauce. Bounds are small enough
        // to make continuous trails without spilling off the plate.
        float diameter = Mathf.Clamp(Mathf.Sqrt(patch.portion.Grams) *
            Mathf.Lerp(.031f,.019f,patch.portion.Thickness),.009f,.056f);
        Vector3 scale = transform.lossyScale;
        patch.visual.localScale = new Vector3(diameter/scale.x,
            Mathf.Lerp(.003f,.007f,patch.portion.Thickness)/scale.y,diameter/scale.z);
        patch.properties.SetColor("_BaseColor",patch.portion.Color);
        patch.visual.GetComponent<Renderer>().SetPropertyBlock(patch.properties);
        return accepted.Grams;
    }

    void OnGUI()
    {
        if (Contents.Grams < .05f) return;
        GUI.Label(new Rect(Screen.width-328, 226, 318, 24),
            $"Sauce garnish: {Contents.Grams:0.0}g | {Contents.Stage} | {Contents.Quality*100:0}%");
    }
}
