using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Visual-only flicker for a 2D point light (forge, lanterns, braziers): Perlin noise on intensity and outer radius
/// around the values the light had in Awake.
/// Time source: <see cref="useUnscaledTime"/> (default true) samples Time.unscaledTime, so the lights keep flickering
/// while the game is paused (travel menu, Time.timeScale = 0) and during hit-stop. Set it false to use Time.time,
/// which freezes the flicker whenever the game is paused. Nothing divides by delta time, so timeScale 0 is safe.
/// </summary>
[RequireComponent(typeof(Light2D))]
public class LightFlicker : MonoBehaviour
{
    [Tooltip("Intensity varies by +/- this fraction of the base intensity.")]
    public float intensityAmount = 0.15f;
    [Tooltip("Outer radius varies by +/- this fraction of the base radius.")]
    public float radiusAmount = 0.04f;
    public float speed = 6f;
    [Tooltip("True: Time.unscaledTime (keeps flickering under pause). False: Time.time (freezes with the game).")]
    public bool useUnscaledTime = true;

    Light2D light2D;
    float baseIntensity, baseRadius, seed;

    void Awake()
    {
        light2D = GetComponent<Light2D>();
        baseIntensity = light2D.intensity;
        baseRadius = light2D.pointLightOuterRadius;
        var p = transform.position;
        seed = Mathf.Abs(p.x * 12.9898f + p.y * 78.233f) % 100f;
    }

    void Update()
    {
        if (light2D == null) return;
        float t = (useUnscaledTime ? Time.unscaledTime : Time.time) * speed;
        float n1 = Mathf.PerlinNoise(seed, t) * 2f - 1f;
        float n2 = Mathf.PerlinNoise(t * 0.7f, seed + 31.7f) * 2f - 1f;
        light2D.intensity = baseIntensity * (1f + intensityAmount * n1);
        light2D.pointLightOuterRadius = baseRadius * (1f + radiusAmount * n2);
    }
}
