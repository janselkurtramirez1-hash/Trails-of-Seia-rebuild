using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Light2D))]
public class LightFlicker : MonoBehaviour
{
    [Range(0f, 0.6f)] public float amount = 0.12f;
    public float speed = 2.2f;
    public SpriteRenderer glow;

    Light2D _light;
    float _baseIntensity;
    float _baseAlpha;
    float _seed;

    void Awake()
    {
        _light = GetComponent<Light2D>();
        _baseIntensity = _light.intensity;
        if (glow != null) _baseAlpha = glow.color.a;
        _seed = Random.value * 100f;
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(_seed, Time.time * speed);
        float k = 1f - amount + amount * 2f * n;
        _light.intensity = _baseIntensity * k;
        if (glow != null)
        {
            Color c = glow.color;
            c.a = _baseAlpha * Mathf.Lerp(0.85f, 1f, n);
            glow.color = c;
        }
    }
}
