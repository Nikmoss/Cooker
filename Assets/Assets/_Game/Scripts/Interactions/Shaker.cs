using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Grabbable), typeof(Collider))]
public class Shaker : MonoBehaviour
{
    public SeasoningData seasoning;
    public AudioClip shake;
    [Range(0, 1)] public float volume = 1;
    AudioSource src;
    float timer;

    void Start()
    {
        src = gameObject.AddComponent<AudioSource>();
        src.clip = shake;
        src.loop = true;
        src.playOnAwake = false;
    }

    void Update()
    {
        src.volume = volume;
        bool held = !GetComponent<Collider>().enabled;
        bool shaking = held && Keyboard.current.spaceKey.isPressed;

        if (shaking && !src.isPlaying) src.Play();
        else if (!shaking) src.Stop();
        if (!shaking) return;

        timer += Time.deltaTime;
        if (timer < 0.08f) return;

        Vector2 r = Random.insideUnitCircle * 0.04f;
        Vector3 from = transform.position + new Vector3(r.x, 0, r.y);

        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit) &&
            hit.collider.TryGetComponent(out FoodState food))
        {
            Vector3 s = food.transform.lossyScale;
            float size = s.x * s.y * s.z / 0.003f;

            Vector3 n = food.transform.InverseTransformDirection(hit.normal);
            int side = 0;
            for (int i = 1; i < 6; i++)
                if (Vector3.Dot(n, FoodState.Sides[i]) > Vector3.Dot(n, FoodState.Sides[side]))
                    side = i;

            food.AddSeasoning(seasoning, seasoning.strength * timer / Mathf.Max(0.2f, size), side);
            Speck(hit.point, food.transform);
        }
        timer = 0;
    }

    void Speck(Vector3 point, Transform parent)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(g.GetComponent<Collider>());
        g.transform.position = point;
        g.transform.localScale = Vector3.one * 0.006f;
        g.transform.SetParent(parent, true);
        g.GetComponent<Renderer>().material.color = seasoning.color;
    }
}