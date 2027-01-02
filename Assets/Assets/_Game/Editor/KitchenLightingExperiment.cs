#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Opt-in, editor-only bake tool for an isolated lighting experiment.
// Never executes on import or Play Mode; no gameplay or camera code.
public static class KitchenLightingExperiment
{
    const string ScenePath = "Assets/Scenes/Kitchen.unity";
    const string ArtPath = "Assets/Assets/_Game/Art/Environment";
    const string BakePath = ArtPath + "/Lighting";
    const string SettingsPath = BakePath + "/KitchenMixedIndirect.asset";
    static readonly Dictionary<Mesh, Mesh> unwrapped = new();

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    // Intended for -executeMethod in a clean, separate worktree.
    public static void Prepare()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Lighting experiment needs Edit Mode.");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Check(scene.IsValid() && scene.path == ScenePath, "Kitchen scene not loaded.");
        if (!AssetDatabase.IsValidFolder(BakePath))
            AssetDatabase.CreateFolder(ArtPath, "Lighting");

        var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(SettingsPath);
        if (!settings)
        {
            settings = new LightingSettings { name = "Kitchen mixed indirect - preview" };
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        settings.bakedGI = true;
        settings.realtimeGI = false;
        settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
        settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
        settings.lightmapResolution = 28;
        settings.lightmapMaxSize = 1024;
        settings.directSampleCount = 32;
        settings.indirectSampleCount = 128;
        settings.environmentSampleCount = 128;
        settings.maxBounces = 3;
        settings.minBounces = 2;
        Lightmapping.lightingSettings = settings;
        EditorUtility.SetDirty(settings);

        var key = RequireLight("Kitchen warm window key");
        key.lightmapBakeType = LightmapBakeType.Mixed;
        // Real-time direct illumination and moving-object shadows remain.
        key.shadows = LightShadows.Soft;
        SetFill("Kitchen cool bounce fill", .22f);
        SetFill("Neutral soft fill", .14f);
        Record(key);

        var environment = GameObject.Find("KitchenEnvironment");
        Check(environment != null, "Expected environment prefab instance.");
        unwrapped.Clear();
        int baked = 0, excluded = 0, clones = 0;
        foreach (var renderer in environment.GetComponentsInChildren<MeshRenderer>(true))
        {
            var obj = renderer.gameObject;
            var flags = GameObjectUtility.GetStaticEditorFlags(obj);
            bool replacedOrDynamic = obj.name == "Folded linen layer" ||
                obj.name == "Linen blue stripe" || obj.name == "Blue flame crown";
            if (replacedOrDynamic)
            {
                GameObjectUtility.SetStaticEditorFlags(obj, flags &
                    ~(StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic));
                Record(obj);
                excluded++;
                continue;
            }
            // Only already-fixed environment art is eligible. No automatic
            // conversion of food, pans, runtime props or unknown objects.
            if (!renderer.enabled || !obj.activeInHierarchy ||
                (flags & StaticEditorFlags.ContributeGI) == 0) continue;
            BakeRenderer(renderer, ref clones);
            baked++;
        }

        // Two fixed physical worktops are verified by name; their collider,
        // transform and root geometry stay exactly the same. Add only GI and
        // reflection flags, not batching, navmesh or other static flags.
        foreach (string name in new[] { "Counter", "Right prep counter" })
        {
            var obj = GameObject.Find(name);
            Check(obj != null && obj.GetComponent<BoxCollider>() && obj.GetComponent<MeshRenderer>() &&
                  !obj.GetComponent<Rigidbody>() && !obj.GetComponent<Grabbable>(),
                  "Unexpected fixed worktop structure: " + name);
            var col = obj.GetComponent<BoxCollider>();
            var before = col.bounds;
            var flags = GameObjectUtility.GetStaticEditorFlags(obj);
            GameObjectUtility.SetStaticEditorFlags(obj, flags |
                StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            Record(obj);
            BakeRenderer(obj.GetComponent<MeshRenderer>(), ref clones);
            Check((col.bounds.center - before.center).sqrMagnitude < 1e-10f &&
                  (col.bounds.size - before.size).sqrMagnitude < 1e-10f,
                  "Worktop collider changed: " + name);
            baked++;
        }

        // Remove stale probe groups only by our own unique names, for repeatable
        // preparation; do not touch user-authored groups.
        var probes = ReplaceExperimentObject("Cooker lighting | counter probes");
        var group = probes.AddComponent<LightProbeGroup>();
        var positions = new List<Vector3>(135);
        foreach (float y in new[] { .12f, .36f, .78f })
        foreach (float x in new[] { -.86f, -.42f, .02f, .46f, .88f, 1.30f, 1.72f, 2.14f, 2.56f })
        foreach (float z in new[] { -.52f, -.17f, .18f, .53f, .76f })
            positions.Add(new Vector3(x, y, z));
        group.probePositions = positions.ToArray();

        // Local static HDR reflections; no real-time six-face capture. The
        // existing analytic environment remains the fallback outside these boxes.
        AddReflection("Cooker lighting | stove reflection", new Vector3(.02f,.44f,.12f),
            new Vector3(2.35f,1.55f,1.80f));
        AddReflection("Cooker lighting | prep reflection", new Vector3(1.86f,.44f,.12f),
            new Vector3(2.25f,1.55f,1.80f));

        // Assert that no movable simulation object was inadvertently baked.
        foreach (var mover in UnityEngine.Object.FindObjectsByType<Grabbable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Check((GameObjectUtility.GetStaticEditorFlags(mover.gameObject) &
                (StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic)) == 0,
                "Movable object marked for bake: " + mover.name);

        AssetDatabase.SaveAssets();
        Check(EditorSceneManager.SaveScene(scene), "Unable to save prepared scene.");
        Debug.Log($"COOKER_LIGHTING_PREPARED renderers={baked} excluded={excluded} uniqueUvs={clones} probes={positions.Count}");
    }

    public static void Bake()
    {
        Prepare();
        // Synchronous editor-only bake. A failed bake is not a playable result.
        var timer = System.Diagnostics.Stopwatch.StartNew();
        Check(Lightmapping.Bake(), "Unity lighting bake did not complete successfully.");
        AssetDatabase.SaveAssets();
        Check(EditorSceneManager.SaveScene(SceneManager.GetActiveScene()), "Cannot save baked scene.");
        Inspect();
        Debug.Log($"COOKER_LIGHTING_BAKE seconds={timer.Elapsed.TotalSeconds:F1}");
    }

    // Validate persisted engine output on a separate editor reopen as well.
    public static void Inspect()
    {
        if (SceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var maps = LightmapSettings.lightmaps;
        var lightProbes = LightmapSettings.lightProbes;
        var reflectionProbes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int valid = 0;
        foreach (var probe in reflectionProbes)
        {
            if (!probe.name.StartsWith("Cooker lighting |", StringComparison.Ordinal)) continue;
            if (probe.mode == ReflectionProbeMode.Baked && probe.bakedTexture) valid++;
        }
        Debug.Log($"COOKER_LIGHTING_OUTPUT maps={maps.Length} probes={(lightProbes ? lightProbes.count : 0)} reflectionBakes={valid} lightingData={Lightmapping.lightingDataAsset != null}");
        Check(Lightmapping.lightingDataAsset != null && maps.Length > 0 && lightProbes && lightProbes.count > 0 && valid == 2,
            "Incomplete stored lighting data; do not publish.");
    }

    static Light RequireLight(string n)
    {
        var obj = GameObject.Find(n);
        Check(obj != null, "Missing light " + n);
        var light = obj.GetComponent<Light>();
        Check(light != null && light.type == LightType.Directional, "Unexpected light type on " + n);
        return light;
    }

    static void SetFill(string n, float intensity)
    {
        var light = RequireLight(n);
        light.lightmapBakeType = LightmapBakeType.Realtime;
        light.intensity = intensity;
        Record(light);
    }

    static void BakeRenderer(MeshRenderer renderer, ref int clones)
    {
        Check(!renderer.GetComponent<Rigidbody>() && !renderer.GetComponent<Grabbable>(),
            "Refusing to bake moving item: " + renderer.name);
        var filter = renderer.GetComponent<MeshFilter>();
        Check(filter && filter.sharedMesh, "Missing mesh: " + renderer.name);
        var source = filter.sharedMesh;
        // Unity-imported layouts can be preserved; custom meshes with no UV2
        // are cloned so original art/physics assets never change.
        if (source.uv2.Length != source.vertexCount)
        {
            if (!unwrapped.TryGetValue(source, out var clone))
            {
                // A stable unique path per original mesh asset or built-in mesh.
                string assetPath = AssetDatabase.GetAssetPath(source);
                string guid = AssetDatabase.AssetPathToGUID(assetPath);
                string name = string.Join("_", source.name.Split(Path.GetInvalidFileNameChars()));
                var path = BakePath + "/GI_" + name + "_" + (string.IsNullOrEmpty(guid) ? "builtin" : guid.Substring(0,8)) + ".asset";
                clone = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!clone)
                {
                    clone = UnityEngine.Object.Instantiate(source);
                    clone.name = source.name + " (lightmap UV2)";
                    Check(Unwrapping.GenerateSecondaryUVSet(clone), "Failed UV2 unwrap " + source.name);
                    Check(clone.uv2.Length == clone.vertexCount &&
                          clone.subMeshCount == source.subMeshCount &&
                          clone.bounds == source.bounds, "UV unwrap altered bounds/slots for " + source.name);
                    for (int i = 0; i < source.subMeshCount; i++)
                        Check(clone.GetIndexCount(i) == source.GetIndexCount(i), "UV unwrap altered triangle count");
                    AssetDatabase.CreateAsset(clone, path);
                }
                unwrapped.Add(source, clone);
                clones++;
            }
            filter.sharedMesh = clone;
            Record(filter);
        }
        renderer.receiveGI = ReceiveGI.Lightmaps;
        renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        Record(renderer);
    }

    static GameObject ReplaceExperimentObject(string n)
    {
        var old = GameObject.Find(n);
        if (old) UnityEngine.Object.DestroyImmediate(old);
        return new GameObject(n);
    }

    static void AddReflection(string n, Vector3 position, Vector3 size)
    {
        var obj = ReplaceExperimentObject(n);
        obj.transform.position = position;
        var probe = obj.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Baked;
        probe.renderDynamicObjects = false;
        probe.hdr = true;
        probe.resolution = 128;
        probe.boxProjection = true;
        probe.size = size;
        probe.blendDistance = .38f;
        probe.nearClipPlane = .04f;
        probe.farClipPlane = 8f;
        probe.importance = 1;
    }

    static void Record(UnityEngine.Object target)
    {
        EditorUtility.SetDirty(target);
        if (PrefabUtility.IsPartOfPrefabInstance(target))
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }
}
#endif
