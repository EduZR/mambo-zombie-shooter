using UnityEngine;

// Gentle Perlin-noise flicker for campfire / brazier point lights.
[RequireComponent(typeof(Light))]
public class CampfireFlicker : MonoBehaviour
{
    public float baseIntensity = 1.8f;
    private Light targetLight;
    private float seed;

    void Awake()
    {
        targetLight = GetComponent<Light>();
        seed = Random.Range(0f, 100f);
    }

    void Update()
    {
        if (targetLight == null) return;
        float noise = Mathf.PerlinNoise(seed, Time.time * 5.5f);
        targetLight.intensity = baseIntensity * Mathf.Lerp(0.84f, 1.16f, noise);
    }
}
