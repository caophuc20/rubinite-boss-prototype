using System;
using UnityEngine;

/// <summary>A glowing weak point on a strike target (boss, dummy). Exposed for a limited time; a Strike shatters it.</summary>
public class WeakPoint : MonoBehaviour
{
    public float shatterDamage = 15f;
    public SpriteRenderer core;
    public SpriteRenderer ring;
    public CircleCollider2D hitbox;

    public bool IsExposed { get; private set; }
    public float Remaining => IsExposed ? Mathf.Max(0f, closeAt - Time.time) : 0f;
    public event Action<WeakPoint> OnClosed;
    public event Action<WeakPoint> OnShattered;

    IStrikeTarget owner;
    float closeAt, openedAt, ringBaseScale = 0.95f;
    static readonly Color CoreColor = new Color(0.35f, 1f, 1f, 1f);
    static readonly Color RingColor = new Color(0.6f, 1f, 1f, 0.8f);

    void Awake()
    {
        if (ring != null) ringBaseScale = ring.transform.localScale.x;
        owner = GetComponentInParent<IStrikeTarget>();
        if (hitbox == null) hitbox = GetComponent<CircleCollider2D>();
        SetVisible(false);
    }

    void SetVisible(bool v)
    {
        if (core != null) core.enabled = v;
        if (ring != null) ring.enabled = v;
        if (hitbox != null) hitbox.enabled = v;
    }

    public void Expose(float duration)
    {
        IsExposed = true;
        openedAt = Time.time;
        closeAt = Time.time + duration;
        SetVisible(true);
        if (SpriteLibrary.Instance != null)
            ShapeFX.Spawn(SpriteLibrary.Instance.Ring, transform.position, CoreColor, 1.6f, 0.5f, 0.3f, 21);
    }

    public void Close()
    {
        if (!IsExposed) return;
        IsExposed = false;
        SetVisible(false);
        OnClosed?.Invoke(this);
    }

    /// <summary>Deals shatterDamage x damageMultiplier to the owner (the multiplier comes from a player buff).</summary>
    public void Shatter(float damageMultiplier = 1f)
    {
        if (!IsExposed) return;
        IsExposed = false;
        SetVisible(false);
        var lib = SpriteLibrary.Instance;
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.PI * 2f + UnityEngine.Random.Range(-0.3f, 0.3f);
            Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(4f, 8f);
            ShapeFX.Spawn(lib.Square, transform.position, CoreColor, 0.22f, 0.05f, 0.45f, 30, v, true, UnityEngine.Random.Range(0f, 90f));
        }
        ShapeFX.Spawn(lib.Ring, transform.position, Color.white, 0.4f, 2.4f, 0.3f, 31, default, true);
        owner?.ReceiveStrike(shatterDamage * damageMultiplier, true, transform.position);
        OnShattered?.Invoke(this);
        OnClosed?.Invoke(this);
    }

    void Update()
    {
        if (!IsExposed) return;
        if (Time.time >= closeAt) { Close(); return; }
        float t = Time.time - openedAt;
        float pulse = 1f + 0.18f * Mathf.Sin(t * 12f);
        if (ring != null)
        {
            ring.transform.localScale = Vector3.one * ringBaseScale * pulse;
            // Blink faster in the last second as a warning that the window is closing.
            float rem = closeAt - Time.time;
            var c = RingColor;
            if (rem < 1f) c.a = Mathf.Repeat(Time.time * 8f, 1f) > 0.5f ? 0.9f : 0.2f;
            ring.color = c;
        }
        if (core != null) core.color = Color.Lerp(CoreColor, Color.white, 0.5f + 0.5f * Mathf.Sin(t * 12f));
    }
}
