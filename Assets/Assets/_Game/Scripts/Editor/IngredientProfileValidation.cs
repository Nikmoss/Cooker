using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Authoring check, not a scene migration. Old disabled profiles are exempt.
public static class IngredientProfileValidation
{
    [MenuItem("Cooker/Validate Ingredient Profiles")]
    public static void ValidateAll()
    {
        var ids=new Dictionary<string,IngredientData>();
        int checkedCount=0,errors=0,warnings=0;
        foreach(string guid in AssetDatabase.FindAssets("t:IngredientData"))
        {
            var data=AssetDatabase.LoadAssetAtPath<IngredientData>(AssetDatabase.GUIDToAssetPath(guid));
            if(!data||data.physicalProfile==null||!data.physicalProfile.enabled)continue;
            checkedCount++;
            var p=data.physicalProfile;
            if(!data.ValidatePhysical(out string issue)){Debug.LogError($"{data.name}: {issue}",data);errors++;}
            if(!string.IsNullOrEmpty(p.stableId))
            {
                if(ids.TryGetValue(p.stableId,out IngredientData existing))
                    {Debug.LogError($"{data.name}: duplicate physical ID '{p.stableId}' ({existing.name})",data);errors++;}
                else ids.Add(p.stableId,data);
            }
            if(!data.appearanceProfile){Debug.LogError($"{data.name}: generic physical ingredient needs an appearance profile",data);errors++;}
            if(p.referenceMassGrams>0&&p.EstimatedMassGrams>0&&
               Mathf.Abs(p.referenceMassGrams-p.EstimatedMassGrams)/p.referenceMassGrams>.35f)
            {
                Debug.LogWarning($"{data.name}: authored mass {p.referenceMassGrams:0.0}g differs from density/geometry estimate {p.EstimatedMassGrams:0.0}g; review stylized proxy fill",data);
                warnings++;
            }
        }
        Debug.Log($"Cooker ingredient validation: {checkedCount} generic assets, {errors} errors, {warnings} warnings");
    }
}
