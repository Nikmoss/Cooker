using UnityEngine;
using UnityEngine.InputSystem;

// Decorative indicator only. No colliders, temperature or input changes.
[RequireComponent(typeof(MeshRenderer))]
public sealed class KitchenBurnerArt : MonoBehaviour
{
    [SerializeField] Key vesselKey;
    Pan vessel;
    MeshRenderer flames;
    Vector3 baseScale;

    public void Configure(Key key) => vesselKey = key;

    void Awake()
    {
        flames = GetComponent<MeshRenderer>();
        baseScale = transform.localScale;
        flames.enabled = false;
    }

    void Update()
    {
        if (!vessel)
            foreach (Pan pan in Pan.All)
                if (pan && pan.key == vesselKey) { vessel = pan; break; }
        bool active = vessel && vessel.on;
        flames.enabled = active;
        if (active)
        {
            float strength = vessel.heatLevel == HeatIntensity.Low ? .55f :
                vessel.heatLevel == HeatIntensity.Medium ? .78f : 1f;
            transform.localScale = new Vector3(baseScale.x,
                baseScale.y * strength * (1f + .06f * Mathf.Sin(Time.time * 17f)), baseScale.z);
        }
    }
}
