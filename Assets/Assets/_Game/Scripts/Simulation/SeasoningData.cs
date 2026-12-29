using UnityEngine;

[CreateAssetMenu(menuName = "Cooking/Seasoning")]
public class SeasoningData : ScriptableObject
{
    public Color color = Color.white;
    public float strength = 0.8f; // πόσο προσθέτει κάθε δευτερόλεπτο
}