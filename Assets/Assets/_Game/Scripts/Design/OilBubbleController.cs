using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class OilBubbleController : MonoBehaviour
{
    public Pan pan;

    [Header("Bubble Settings")]
    public float bubblesWithoutFood = 1.5f;
    public float bubblesPerWetSide = 18f;
    public float minimumOilTemperature = 90f;

    private ParticleSystem particles;
    private ParticleSystem.EmissionModule emission;

    void Start()
    {
        particles = GetComponent<ParticleSystem>();
        emission = particles.emission;

        if (pan == null)
            pan = GetComponentInParent<Pan>();
    }

    void Update()
    {
        if (pan == null || pan.liquid == null)
        {
            emission.rateOverTime = 0f;
            return;
        }
        float temperatureFactor = 0f;

        if (pan.liquid.maxTemp > minimumOilTemperature)
        {
            temperatureFactor = Mathf.InverseLerp(
                minimumOilTemperature,
                pan.liquid.maxTemp,
                pan.temperature
            );
        }

        float wetness = 0f;
        bool foodInside = false;

      foreach (FoodState food in FoodState.All)
{
    if (food == null)
        continue;

    for (int i = 0; i < 6; i++)
    {
                if (pan.Submerged(food, i))
                {
                    foodInside = true;
                    wetness += Mathf.Clamp01(food.moisture[i]) * 2f
         + food.data.water * 0.3f;

                }
            }
}

        float rate;

        if (!foodInside)
        {
            rate = bubblesWithoutFood;
        }
        else
        {
            rate = bubblesWithoutFood + wetness * bubblesPerWetSide;
        }

        rate *= temperatureFactor;

        emission.rateOverTime = rate;

    }
}