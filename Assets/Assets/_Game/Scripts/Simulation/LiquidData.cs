using UnityEngine;

[CreateAssetMenu(menuName = "Cooking/Liquid")]
public class LiquidData : ScriptableObject
{
    public string liquidName = "Liquid";
    public float maxTemp = 100;
    public bool keepsWet = true;      // νερό: ναι, λάδι: όχι
    public float heatTransfer = 8;
    public Material material;
    [Min(0.0001f)] public float levelPer100g = 0.01f;
    [Header("Cooking Behavior")]
    public bool limitsCoreTemperature;
    public float coreTemperatureLimit = 100f;
}