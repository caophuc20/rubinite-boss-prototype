using UnityEngine;

/// <summary>Spawns ripples from WaterFxPool.Instance at this point every interval seconds, jittered inside a
/// flattened circle (used at the waterfall base). life only applies to the static ring fallback.</summary>
public class WaterRippleEmitter : MonoBehaviour
{
    public float interval = 0.4f;
    public float jitterRadius = 0.5f;
    public float startScale = 0.9f;
    public float endScale = 1.4f;
    public float life = 1.4f;
    public float alpha = 0.55f;
    public Color color = Color.white;

    float timer;

    void Update()
    {
        var pool = WaterFxPool.Instance;
        if (pool == null || interval <= 0f) return;
        timer += Time.deltaTime;
        if (timer < interval) return;
        timer -= interval;
        var j = Random.insideUnitCircle * jitterRadius;
        pool.SpawnRipple((Vector2)transform.position + new Vector2(j.x, j.y * 0.5f), startScale, endScale, life, alpha, color);
    }
}
