using System.Collections.Generic;
using UnityEngine;

// Visual-only finishing touches on the rear ledge, well outside the reachable
// cooking counter. The original dressing is found once and replaced by local
// procedural meshes, never by a static-batched renderer mesh. No physics or per-frame work.
[DisallowMultipleComponent]
public sealed class KitchenShelfDressing : MonoBehaviour
{
    readonly List<GameObject> additions = new();
    readonly List<MeshRenderer> replaced = new();
    Material linenMaterial, porcelainMaterial;
    Texture2D linenWeave;
    Mesh linenMesh, plateStackMesh;

    void Start()
    {
        GameObject rear = GameObject.Find("Rear ledge kitchen dressing");
        if (!rear) return;
        MeshRenderer[] original = rear.GetComponentsInChildren<MeshRenderer>(true);
        InstallLinen(rear.transform, original);
        InstallPlateStack(rear.transform, original);
    }

    void InstallLinen(Transform rear, MeshRenderer[] original)
    {
        MeshRenderer sample = null;
        foreach (MeshRenderer item in original)
        {
            if (item.name != "Folded linen layer" || !item.sharedMaterial) continue;
            sample = item;
            break;
        }
        if (!sample) return;

        // A static-batched MeshFilter can expose the entire combined scene
        // geometry. Build a fresh, correctly sized local unit mesh instead.
        linenMesh = BuildRoundedLinenMesh();
        linenWeave = MakeLinenTexture();
        linenMaterial = new Material(sample.sharedMaterial) { name = "Folded cotton • woven stripe" };
        linenMaterial.SetTexture("_BaseMap", linenWeave);
        linenMaterial.SetColor("_BaseColor", Color.white);
        linenMaterial.SetFloat("_Metallic", 0);
        linenMaterial.SetFloat("_Smoothness", .14f);

        // These are replacements for five art-only static mesh renderers;
        // fresh objects avoid moving geometry already included in static batches.
        foreach (MeshRenderer item in original)
        {
            if (!item.enabled || (item.name != "Folded linen layer" && item.name != "Linen blue stripe")) continue;
            item.enabled = false;
            replaced.Add(item);
        }

        // Ledges top is y=.130. Three staggered, rounded folds rest on it.
        // The narrow crease gaps read as a fabric stack, not a solid block.
        AddMesh(rear, "Folded cotton • lower fold", linenMesh, linenMaterial,
            new Vector3(-.838f, .140f, .945f), new Vector3(.272f, .018f, .180f), -1.5f);
        AddMesh(rear, "Folded cotton • middle fold", linenMesh, linenMaterial,
            new Vector3(-.829f, .159f, .950f), new Vector3(.267f, .016f, .176f), .8f);
        AddMesh(rear, "Folded cotton • top fold", linenMesh, linenMaterial,
            new Vector3(-.821f, .176f, .943f), new Vector3(.262f, .015f, .170f), -1.1f);
    }

    static Mesh BuildRoundedLinenMesh()
    {
        // Six locally normalized face grids with rounded edges, all within
        // [-.5,.5]^3. Shared analytical normals smooth the face seams. UVs
        // follow local X on top/front so the woven stripe folds continuously.
        const float core = .36f, radius = .14f;
        float[] grid = { -.5f, -.479f, -.44f, -.36f, 0f, .36f, .44f, .479f, .5f };
        Vector3[] normalsByFace = { Vector3.up, Vector3.down, Vector3.back, Vector3.forward, Vector3.left, Vector3.right };
        Vector3[] uByFace = { Vector3.right, Vector3.right, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        Vector3[] vByFace = { Vector3.back, Vector3.forward, Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        var verts = new List<Vector3>(6 * grid.Length * grid.Length);
        var normals = new List<Vector3>(verts.Capacity);
        var uv = new List<Vector2>(verts.Capacity);
        var indices = new List<int>(6 * (grid.Length - 1) * (grid.Length - 1) * 6);
        for (int face = 0; face < 6; ++face)
        {
            int start = verts.Count;
            for (int v = 0; v < grid.Length; ++v)
            for (int u = 0; u < grid.Length; ++u)
            {
                Vector3 p = .5f * normalsByFace[face] + grid[u] * uByFace[face] + grid[v] * vByFace[face];
                Vector3 center = new Vector3(Mathf.Clamp(p.x, -core, core),
                    Mathf.Clamp(p.y, -core, core), Mathf.Clamp(p.z, -core, core));
                Vector3 normal = (p - center).normalized;
                verts.Add(center + radius * normal);
                normals.Add(normal);
                uv.Add(face < 2 ? new Vector2(p.x + .5f, p.z + .5f) :
                    face < 4 ? new Vector2(p.x + .5f, p.y + .5f) :
                    new Vector2(p.z + .5f, p.y + .5f));
            }
            int stride = grid.Length;
            for (int v = 0; v < stride - 1; ++v)
            for (int u = 0; u < stride - 1; ++u)
            {
                int a = start + v * stride + u;
                int b = a + 1, c = a + stride, d = c + 1;
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(c); indices.Add(b); indices.Add(d);
            }
        }
        var mesh = new Mesh { name = "Original unit rounded linen fold", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Texture2D MakeLinenTexture()
    {
        const int size = 128;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; ++y)
        for (int x = 0; x < size; ++x)
        {
            float u = (x + .5f) / size;
            // A broad muted wine-red pair with a narrow pinstripe like
            // woven kitchen linens; no image files copied from references.
            bool stripe = (u > .18f && u < .236f) || (u > .261f && u < .282f);
            int weave = ((x + y) & 1) == 0 ? 3 : -3;
            weave += (x % 4 == 0 ? 2 : 0) + (y % 4 == 0 ? 2 : 0);
            pixels[y * size + x] = stripe
                ? new Color32((byte)(152 + weave), (byte)(71 + weave), (byte)(63 + weave), 255)
                : new Color32((byte)(226 + weave), (byte)(221 + weave), (byte)(209 + weave), 255);
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
        {
            name = "Original folded linen weave",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            hideFlags = HideFlags.DontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    void InstallPlateStack(Transform rear, MeshRenderer[] original)
    {
        Material ceramic = null;
        foreach (MeshRenderer item in original)
            if (item.name == "Ceramic storage canister" && item.sharedMaterial)
            {
                ceramic = item.sharedMaterial;
                break;
            }
        if (!ceramic) return;

        porcelainMaterial = new Material(ceramic) { name = "Rear ledge warm porcelain" };
        porcelainMaterial.SetColor("_BaseColor", new Color(.93f, .915f, .875f));
        porcelainMaterial.SetFloat("_Metallic", 0);
        porcelainMaterial.SetFloat("_Smoothness", .49f);

        // The ledge is 24cm deep; a 21.6cm stack fits without extending onto
        // the cooktop. Five nested glazes share one mesh and one material.
        plateStackMesh = BuildPlateStack();
        AddMesh(rear, "Clean side plates • decorative stack", plateStackMesh, porcelainMaterial,
            new Vector3(.055f, .130f, .943f), Vector3.one, 0);
    }

    static Mesh BuildPlateStack()
    {
        const int plates = 5, segments = 48;
        // Radial profile, underside near the centre -> foot -> rim -> glazed
        // interior back to the centre. Rounded profile bands form a realistic lip.
        // x = radius in metres, y = height above the shelf in metres.
        var profile = new[]
        {
            new Vector2(.0005f, .006f), new Vector2(.040f, .006f),
            new Vector2(.050f, .0005f), new Vector2(.061f, .0005f),
            new Vector2(.064f, .005f), new Vector2(.084f, .009f),
            new Vector2(.100f, .017f), new Vector2(.107f, .022f),
            new Vector2(.108f, .026f), new Vector2(.106f, .028f),
            new Vector2(.101f, .028f), new Vector2(.092f, .024f),
            new Vector2(.077f, .014f), new Vector2(.056f, .010f),
            new Vector2(.0005f, .010f)
        };
        var verts = new List<Vector3>(plates * segments * profile.Length);
        var uv = new List<Vector2>(verts.Capacity);
        var indices = new List<int>(plates * segments * (profile.Length - 1) * 6);
        for (int plate = 0; plate < plates; ++plate)
        {
            int start = verts.Count;
            float baseY = plate * .013f;
            // Millimetre offsets break an unnaturally perfect vertical stack.
            float ox = .0015f * Mathf.Sin(plate * 1.8f);
            float oz = .0012f * Mathf.Sin(plate * 2.4f);
            foreach (Vector2 ring in profile)
            for (int i = 0; i < segments; ++i)
            {
                float a = i * 2f * Mathf.PI / segments;
                float px = Mathf.Cos(a) * ring.x;
                float pz = Mathf.Sin(a) * ring.x;
                verts.Add(new Vector3(ox + px, baseY + ring.y, oz + pz));
                uv.Add(new Vector2(.5f + px / .216f, .5f + pz / .216f));
            }

            // Close both ends with tiny fans instead of open tubular rims.
            // End rings have near-zero radius to retain valid surface normals.
            for (int r = 0; r < profile.Length - 1; ++r)
            for (int i = 0; i < segments; ++i)
            {
                int next = (i + 1) % segments;
                int a = start + r * segments + i;
                int b = a + segments;
                int c = start + r * segments + next;
                int d = c + segments;
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(c); indices.Add(b); indices.Add(d);
            }
            int lowCenter = verts.Count;
            verts.Add(new Vector3(ox, baseY + profile[0].y, oz));
            uv.Add(Vector2.one * .5f);
            int highCenter = verts.Count;
            verts.Add(new Vector3(ox, baseY + profile[profile.Length - 1].y, oz));
            uv.Add(Vector2.one * .5f);
            int topRing = start + (profile.Length - 1) * segments;
            for (int i = 0; i < segments; ++i)
            {
                int next = (i + 1) % segments;
                indices.Add(lowCenter); indices.Add(start + i); indices.Add(start + next);
                indices.Add(highCenter); indices.Add(topRing + next); indices.Add(topRing + i);
            }
        }
        var mesh = new Mesh { name = "Original nested porcelain side plates", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    void AddMesh(Transform parent, string label, Mesh mesh, Material material,
                 Vector3 position, Vector3 scale, float yaw)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        obj.transform.localScale = scale;
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial = material;
        additions.Add(obj);
    }

    void OnDestroy()
    {
        foreach (GameObject obj in additions) if (obj) Destroy(obj);
        foreach (MeshRenderer renderer in replaced) if (renderer) renderer.enabled = true;
        if (plateStackMesh) Destroy(plateStackMesh);
        if (linenMesh) Destroy(linenMesh);
        if (porcelainMaterial) Destroy(porcelainMaterial);
        if (linenMaterial) Destroy(linenMaterial);
        if (linenWeave) Destroy(linenWeave);
    }
}
