using UnityEngine;

[RequireComponent(typeof(Pan), typeof(AudioSource))]
public class PanAudio : MonoBehaviour
{
    public AudioClip sizzle, boil;
    Pan pan;
    AudioSource src;
    [Range(0, 1)] public float volume = 1;

    void Start()
    {
        pan = GetComponent<Pan>();
        src = GetComponent<AudioSource>();
        bool water = pan.liquid != null && pan.liquid.keepsWet;
        src.clip = water ? boil : sizzle;
        src.loop = true;
        src.volume = 0;
        src.Play();
    }

    void Update()
    {
        float target = 0;
        if (pan.liquid != null && pan.liquid.keepsWet)
            target = Mathf.InverseLerp(80, 100, pan.temperature) * 0.6f;
        else
        {
            float wet = 0;
            foreach (var f in FoodState.All)
            {
                int s = f.DownSide();
                if (pan.Contains(f) && (pan.OnBottom(f) || pan.Submerged(f, s)))
                    wet += f.moisture[s] + f.data.water * 0.3f;
            }

            if (pan.liquid != null)
                foreach (var f in FoodState.All)
                    if (pan.Contains(f))
                        for (int i = 0; i < 6; i++)
                            if (pan.Submerged(f, i)) wet += f.moisture[i];
            target = Mathf.Clamp01(wet * 1.5f) * Mathf.InverseLerp(100, 170, pan.temperature);
        }
        src.volume = Mathf.MoveTowards(src.volume, target * volume, 2 * Time.deltaTime);
    }
}