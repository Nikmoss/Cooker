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
        src.loop = true;
        src.volume = 0f;
        RefreshClip();
    }

    void RefreshClip()
    {
        bool onlyWater = pan.liquid != null && pan.liquid.keepsWet && (!pan.HasSauce || pan.HasWater);
        AudioClip clip = onlyWater ? boil : sizzle;
        if (src.clip == clip && src.isPlaying) return;
        src.Stop();
        src.clip = clip;
        if (clip != null) src.Play();
    }

    void Update()
    {
        RefreshClip();
        float target = 0f;
        bool onlyWater = pan.liquid != null && pan.liquid.keepsWet && (!pan.HasSauce || pan.HasWater);
        if (onlyWater)
            target = Mathf.InverseLerp(80f, 100f, pan.temperature) * 0.6f;
        else
        {
            float wet = 0f;
            foreach (var f in FoodState.All)
            {
                if (f == null || !pan.Contains(f)) continue;
                int s = f.DownSide();
                if (pan.Touches(f, s)) wet += f.moisture[s] + f.data.water * 0.3f;
                for (int i = 0; i < 6; i++)
                    if (pan.Submerged(f, i)) wet += f.moisture[i];
            }

            target = Mathf.Clamp01(wet * 1.5f) * Mathf.InverseLerp(100f, 170f, pan.temperature);
        }

        // Reuse the sizzle/boil sound for the transient in-game splash/foam response.
        target = Mathf.Max(target, pan.ReactionIntensity * 0.9f);
        src.volume = Mathf.MoveTowards(src.volume, target * volume, 2f * Time.deltaTime);
    }
}
