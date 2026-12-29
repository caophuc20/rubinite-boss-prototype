using UnityEngine;

/// <summary>Pulses a SpriteRenderer's alpha between minAlpha and maxAlpha with a sine (unscaled time).</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class AlphaPulse : MonoBehaviour
{
    public float minAlpha = 0.35f;
    public float maxAlpha = 0.7f;
    [Tooltip("Angular speed of the sine, in radians per second.")]
    public float speed = 0.8f;

    SpriteRenderer sr;

    void Awake() { sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        var c = sr.color;
        c.a = Mathf.Lerp(minAlpha, maxAlpha, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed));
        sr.color = c;
    }
}
