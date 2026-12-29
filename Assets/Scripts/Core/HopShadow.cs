using System;
using UnityEngine;

/// <summary>Visual only: shrinks a ground shadow as its body rises (the boss slam hop moves Body up to ~0.9, the player
/// jump moves Visual up to ~0.9). By default it changes scale only, never colour, so fades driven elsewhere
/// (BossController.DeathFade) keep working. With fadeMinFactor &lt; 1 it also fades: alpha = baseAlpha * lerp(1, fadeMinFactor, height).
/// Other scripts that want to change the shadow alpha then write baseAlpha instead (WaterWalker does).</summary>
public class HopShadow : MonoBehaviour
{
    public Transform body;
    public float maxHeight = 0.9f;
    [Range(0f, 1f)] public float minScale = 0.7f;
    [Tooltip("Alpha factor at maxHeight. 1 = never touch the colour (the boss).")]
    [Range(0f, 1f)] public float fadeMinFactor = 1f;
    /// <summary>Alpha on the ground; captured in Awake from the SpriteRenderer. Only used when fadeMinFactor &lt; 1.</summary>
    [NonSerialized] public float baseAlpha = 1f;

    Vector3 baseScale;
    float baseHeight;
    SpriteRenderer sr;

    void Awake()
    {
        baseScale = transform.localScale;
        baseHeight = body != null ? body.localPosition.y : 0f; // rest height (0 for the sprite boss, 1.3 for the placeholder)
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) baseAlpha = sr.color.a;
    }

    void LateUpdate()
    {
        if (body == null || maxHeight <= 0f) return;
        float k = Mathf.Clamp01((body.localPosition.y - baseHeight) / maxHeight);
        float s = Mathf.Lerp(1f, minScale, k);
        transform.localScale = new Vector3(baseScale.x * s, baseScale.y * s, baseScale.z);
        if (fadeMinFactor < 1f && sr != null)
        {
            var c = sr.color;
            c.a = baseAlpha * Mathf.Lerp(1f, fadeMinFactor, k);
            sr.color = c;
        }
    }
}
