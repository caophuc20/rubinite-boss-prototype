using UnityEngine;

/// <summary>Short-lived placeholder effect: moves, scales and fades a sprite, then destroys itself.</summary>
public class ShapeFX : MonoBehaviour
{
    SpriteRenderer sr;
    Vector3 startScale, endScale;
    Vector2 velocity;
    Color color;
    float life, t;
    bool unscaled;

    public static ShapeFX Spawn(Sprite sprite, Vector2 pos, Color color, float startSize, float endSize, float life,
        int order = 30, Vector2 velocity = default, bool unscaled = false, float rotation = 0f)
    {
        var sr = SpriteLibrary.CreateShape("FX", null, sprite, color, Vector2.one * startSize, order, unlit: true);
        sr.transform.position = pos;
        sr.transform.rotation = Quaternion.Euler(0, 0, rotation);
        var fx = sr.gameObject.AddComponent<ShapeFX>();
        fx.sr = sr;
        fx.color = color;
        fx.startScale = Vector3.one * startSize;
        fx.endScale = Vector3.one * endSize;
        fx.life = Mathf.Max(0.01f, life);
        fx.velocity = velocity;
        fx.unscaled = unscaled;
        return fx;
    }

    void Update()
    {
        float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
        t += dt;
        float k = Mathf.Clamp01(t / life);
        transform.localScale = Vector3.Lerp(startScale, endScale, 1f - (1f - k) * (1f - k));
        transform.position += (Vector3)(velocity * dt);
        velocity *= Mathf.Max(0f, 1f - 4f * dt);
        var c = color; c.a = color.a * (1f - k);
        sr.color = c;
        if (k >= 1f) Destroy(gameObject);
    }
}
