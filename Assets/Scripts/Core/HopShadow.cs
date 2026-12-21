using UnityEngine;

/// <summary>Visual only: shrinks a ground shadow as its body rises (the boss slam hop moves Body up to ~0.9).
/// Changes scale only, never colour, so fades driven elsewhere (BossController.DeathFade) keep working.</summary>
public class HopShadow : MonoBehaviour
{
    public Transform body;
    public float maxHeight = 0.9f;
    [Range(0f, 1f)] public float minScale = 0.7f;

    Vector3 baseScale;
    float baseHeight;

    void Awake()
    {
        baseScale = transform.localScale;
        baseHeight = body != null ? body.localPosition.y : 0f; // rest height (0 for the sprite boss, 1.3 for the placeholder)
    }

    void LateUpdate()
    {
        if (body == null || maxHeight <= 0f) return;
        float k = Mathf.Clamp01((body.localPosition.y - baseHeight) / maxHeight);
        float s = Mathf.Lerp(1f, minScale, k);
        transform.localScale = new Vector3(baseScale.x * s, baseScale.y * s, baseScale.z);
    }
}
