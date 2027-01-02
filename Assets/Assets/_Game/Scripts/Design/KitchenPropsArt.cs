using System.Collections.Generic;
using UnityEngine;

// Visual-only replacements. Physics and simulation continue using each original
// root mesh/collider/scale; the imported Blender children never have colliders.
public static class KitchenPropsArt
{
    const string ModelPath = "CookerArt/Models/";
    const string TexturePath = "CookerArt/Textures/";
    static readonly Dictionary<string, Material> materials = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearCache()
    {
        foreach (var m in materials.Values) if (m) Object.Destroy(m);
        materials.Clear();
    }

    public static void Install()
    {
        foreach (var pan in Pan.All)
        {
            if (pan == null) continue;
            string model = pan.key == UnityEngine.InputSystem.Key.H ? "Skillet" :
                pan.key == UnityEngine.InputSystem.Key.J ? "Stockpot" : "Fryer";
            float diameter = pan.transform.lossyScale.x;
            Replace(pan.transform, model, Vector3.one * diameter,
                pan.transform.lossyScale.y);
        }
        foreach (var plate in Object.FindObjectsByType<Plate>(FindObjectsSortMode.None))
        {
            var size = plate.GetComponent<Renderer>().bounds.size;
            float top = plate.GetComponent<Collider>().bounds.max.y - plate.transform.position.y;
            Replace(plate.transform, "Plate", Vector3.one * size.x, top);
        }
        foreach (var shaker in Object.FindObjectsByType<Shaker>(FindObjectsSortMode.None))
        {
            var size = shaker.GetComponent<Renderer>().bounds.size;
            // The runtime chili supply owns its red jar/cap art; never
            // substitute a white salt model just because it is not pepper.
            if(SeasoningVisualState.IsChili(shaker.seasoning))continue;
            string name = SeasoningVisualState.IsPepper(shaker.seasoning) ? "Pepper" : "Salt";
            Replace(shaker.transform, name, size, 0);
        }
        foreach (var bottle in Object.FindObjectsByType<LiquidPourer>(FindObjectsSortMode.None))
        {
            var size = bottle.GetComponent<Renderer>().bounds.size;
            Replace(bottle.transform, bottle.name.ToLowerInvariant().Contains("water") ? "WaterBottle" : "OilBottle", size, 0);
        }
    }

    static void Replace(Transform root, string asset, Vector3 size, float topOffset)
    {
        if (root.Find("Cooker Art") != null) return;
        var model = Resources.Load<GameObject>(ModelPath + asset);
        if (!model) return; // Keep proxy visible if an art asset is unavailable.
        Vector3 s = root.lossyScale;
        if (s.x <= 0 || s.y <= 0 || s.z <= 0) return;
        GameObject obj;
        if (asset == "Plate")
        {
            // Compensate the flattened physical plate scale before applying the
            // imported FBX root's axis/unit conversion. A wrapper keeps the art
            // upright and circular without changing the proxy or collider.
            var wrapper = new GameObject("Cooker Art");
            wrapper.transform.SetParent(root, false);
            wrapper.transform.localPosition = new Vector3(0, topOffset / s.y, 0);
            wrapper.transform.localScale = new Vector3(size.x / s.x, size.y / s.y, size.z / s.z);
            obj = Object.Instantiate(model, wrapper.transform, false);
            var artRenderers = obj.GetComponentsInChildren<MeshRenderer>();
            if (artRenderers.Length > 0)
            {
                Bounds artBounds = artRenderers[0].bounds;
                for (int i = 1; i < artRenderers.Length; i++) artBounds.Encapsulate(artRenderers[i].bounds);
                float diameter = Mathf.Max(artBounds.size.x, artBounds.size.z);
                if (diameter > 0.00001f) wrapper.transform.localScale *= size.x / diameter;
            }
        }
        else
        {
            obj = Object.Instantiate(model, root, false);
            obj.name = "Cooker Art";
            obj.transform.localPosition = new Vector3(0, topOffset / s.y, 0);
            obj.transform.localRotation = asset == "Skillet" ? Quaternion.Euler(0, 180f, 0) : Quaternion.identity;
            obj.transform.localScale = new Vector3(size.x / s.x, size.y / s.y, size.z / s.z);
        }
        foreach (var renderer in obj.GetComponentsInChildren<MeshRenderer>())
        {
            var old = renderer.sharedMaterials;
            for (int i = 0; i < old.Length; i++)
                if (old[i] && MaterialFor(old[i].name) is Material replacement) old[i] = replacement;
            renderer.sharedMaterials = old;
        }
        foreach (var collider in obj.GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
            Object.Destroy(collider);
        }
        root.GetComponent<Renderer>().enabled = false;
    }

    public static Material FoodMaterial(IngredientData ingredient)
    {
        if(ingredient.appearanceProfile)return ProfileMaterial(ingredient.appearanceProfile);
        switch (ingredient.Appearance)
        {
            case FoodAppearance.Butter:
                return Create("ButterFood", Color.white, 0, .30f, "ButterGrain");
            case FoodAppearance.Steak:
                return Create("MeatFood", Color.white, 0, .36f, "MeatGrain", "MeatNormal", .48f);
            case FoodAppearance.ChickenBreast:
                return Create("ChickenFood", Color.white, 0, .30f, "MeatGrain", "MeatNormal", .19f);
            case FoodAppearance.Salmon:
                return Create("SalmonFood", Color.white, 0, .38f, "MeatGrain", "MeatNormal", .17f);
            case FoodAppearance.Carrot:
                return Create("CarrotFood", Color.white, 0, .26f, "PotatoGrain", "PotatoNormal", .16f);
            case FoodAppearance.Onion:
                return Create("OnionFood", Color.white, 0, .30f, "PotatoGrain", "PotatoNormal", .12f);
            default:
                return Create("VegetableFood", Color.white, 0, .25f, "PotatoGrain", "PotatoNormal", .38f);
        }
    }

    static Material ProfileMaterial(IngredientAppearanceProfile profile)
    {
        string key="ProfileFood:"+profile.GetInstanceID();
        if(materials.TryGetValue(key,out var cached)&&cached)return cached;
        var shader=Resources.Load<Shader>("CookerArt/SteakFat");
        if(!shader)shader=Shader.Find("Universal Render Pipeline/Lit");
        var m=new Material(shader){name=profile.name+" (Cooker Profile)"};
        m.SetColor("_BaseColor",Color.white);m.SetFloat("_FoodKind",6f);m.SetFloat("_FatEnabled",0f);
        m.SetFloat("_Metallic",0f);m.SetFloat("_Smoothness",profile.drySmoothness);
        void Texture(string property,Texture2D texture){if(texture&&m.HasProperty(property))m.SetTexture(property,texture);}
        Texture("_BaseMap",profile.skinMap);Texture("_SkinMap",profile.skinMap);Texture("_SkinNormal",profile.skinNormal);
        Texture("_BumpMap",profile.skinNormal);Texture("_InteriorMap",profile.cutMap);Texture("_InteriorNormal",profile.cutNormal);
        Texture("_CrustMap",profile.crustMap);Texture("_CrustNormal",profile.crustNormal);
        m.SetFloat("_BumpScale",profile.normalStrength);m.SetFloat("_CrustBumpScale",profile.crustNormalStrength);
        materials[key]=m;return m;
    }

    static Material MaterialFor(string name)
    {
        // FBX material names identify the authored parts, independent of submesh order.
        switch (name.Split('.')[0].Trim())
        {
            case "CastIron": return Create(name, new Color(.105f,.11f,.115f), .55f,.39f,"IronGrain","IronNormal",.30f);
            case "Copper": return Create(name, new Color(.68f,.36f,.20f), .78f,.42f,"BrushedMetal","MetalNormal",.20f);
            case "BrushedSteel": return Create(name, new Color(.72f,.75f,.77f), .82f,.47f,"BrushedMetal","MetalNormal",.24f);
            case "DarkSteel": return Create(name, new Color(.19f,.21f,.22f), .78f,.40f,"BrushedMetal","MetalNormal",.20f);
            case "Walnut": return Create(name, new Color(.42f,.23f,.12f), 0,.26f,"WoodGrain");
            case "Porcelain": return Create(name, new Color(.125f,.132f,.145f), 0,.43f,"CeramicGrain","CeramicNormal",.032f);
            case "RimAccent": return Create(name, new Color(.10f,.105f,.115f), .08f,.48f);
            case "SaltCeramic": return Create(name, new Color(.89f,.87f,.79f), 0,.60f);
            case "PepperCeramic": return Create(name, new Color(.21f,.25f,.25f), 0,.54f);
            case "OilGlass": return Create(name, new Color(.35f,.48f,.10f), .12f,.75f);
            case "WaterGlass": return Create(name, new Color(.22f,.58f,.66f), .08f,.75f);
            case "PaperLabel": return Create(name, new Color(.83f,.79f,.66f), 0,.22f);
            case "CapDark": return Create(name, new Color(.15f,.16f,.14f), .2f,.34f);
            case "Holes": return Create(name, new Color(.025f,.027f,.025f), 0,.05f);
            default: return null;
        }
    }

    static Material Create(string name, Color color, float metal, float smooth, string texture = null,
                           string normal = null, float strength = 1)
    {
        if (materials.TryGetValue(name, out var cached) && cached) return cached;
        bool organic = name.EndsWith("Food") && name != "ButterFood";
        Shader shader = organic ? Resources.Load<Shader>("CookerArt/SteakFat") : null;
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var m = new Material(shader) { name = name + " (Cooker Art)" };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        if (texture != null)
        {
            var tex = Resources.Load<Texture2D>(TexturePath + texture);
            if (tex) m.SetTexture("_BaseMap", tex);
        }
        if (normal != null)
        {
            var tex = Resources.Load<Texture2D>(TexturePath + normal);
            if (tex)
            {
                m.SetTexture("_BumpMap", tex);
                m.SetFloat("_BumpScale", strength);
                m.EnableKeyword("_NORMALMAP");
            }
        }
        if (organic && m.HasProperty("_CrustMap"))
        {
            bool meat = name == "MeatFood";
            bool protein = meat || name == "ChickenFood" || name == "SalmonFood";
            string prefix = protein ? "Meat" : "Potato";
            m.SetTexture("_CrustMap", Resources.Load<Texture2D>(TexturePath + prefix + "CrustMap"));
            m.SetTexture("_CrustNormal", Resources.Load<Texture2D>(TexturePath + prefix + "CrustNormal"));
            m.SetFloat("_CrustBumpScale", meat ? .43f : name=="VegetableFood" ? .32f : .20f);
            if (meat)
            {
                m.SetTexture("_InteriorMap", Resources.Load<Texture2D>(TexturePath + "MeatInteriorMap"));
                m.SetTexture("_InteriorNormal", Resources.Load<Texture2D>(TexturePath + "MeatInteriorNormal"));
                // Steak-only sear map; keep the shared MeatCrustNormal used by
                // poultry/fish and the existing coating shader path untouched.
                // A/B toggle is on the material, not the physical food state.
                if (m.HasProperty("_SteakSearedDetailEnabled"))
                {
                    var searMap = Resources.Load<Texture2D>(TexturePath + "SteakSearedDetailMap");
                    var searNormal = Resources.Load<Texture2D>(TexturePath + "SteakSearedDetailNormal");
                    bool available = searMap != null && searNormal != null;
                    if (available)
                    {
                        m.SetTexture("_SteakSearedDetailMap", searMap);
                        m.SetTexture("_SteakSearedDetailNormal", searNormal);
                        m.SetFloat("_SteakSearedNormalScale", .62f);
                    }
                    m.SetFloat("_SteakSearedDetailEnabled", available ? 1f : 0f);
                }
            }
            else if (name == "VegetableFood")
            {
                m.SetTexture("_SkinMap", Resources.Load<Texture2D>(TexturePath + "PotatoSkinMap"));
                m.SetTexture("_SkinNormal", Resources.Load<Texture2D>(TexturePath + "PotatoSkinNormal"));
            }
        }
        materials[name] = m;
        return m;
    }
}





