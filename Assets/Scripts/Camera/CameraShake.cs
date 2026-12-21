using UnityEngine;

/// <summary>Screen shake on unscaled time. Overlapping shakes keep the strongest amplitude instead of stacking.</summary>
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    float amplitude;
    float duration;
    float remaining;
    float seed;

    public Vector3 Offset { get; private set; }

    void Awake()
    {
        Instance = this;
        seed = Random.value * 100f;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public void Shake(float amp, float dur)
    {
        float currentAmp = remaining > 0f ? amplitude * (remaining / duration) : 0f;
        if (amp >= currentAmp)
        {
            amplitude = amp;
            duration = Mathf.Max(0.01f, dur);
            remaining = duration;
        }
    }

    /// <summary>Called by CameraFollow2D after clamping.</summary>
    public Vector3 Tick()
    {
        if (remaining <= 0f) { Offset = Vector3.zero; return Offset; }
        remaining -= Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(remaining / duration) * amplitude;
        float t = Time.unscaledTime * 35f;
        float x = (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(seed + 50f, t) - 0.5f) * 2f;
        Offset = new Vector3(x, y, 0f) * k;
        return Offset;
    }
}
