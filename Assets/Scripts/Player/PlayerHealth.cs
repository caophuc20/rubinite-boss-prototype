using System;
using UnityEngine;

/// <summary>Player HP (5 hits) with post-hit invulnerability and a sprite blink.</summary>
public class PlayerHealth : MonoBehaviour
{
    [SerializeField] int max = 5;
    public float hitInvulnerability = 1f;
    public SpriteRenderer[] blinkRenderers;
    public PlayerController controller;
    public FocusSystem focus;

    public int Max => max;
    public int Current { get; private set; }
    public bool IsDead => Current <= 0;
    /// <summary>Ignores all damage while true (set by GameManager in Village mode).</summary>
    public bool Invulnerable { get; set; }
    public event Action<int, int> OnChanged;
    public event Action OnDied;

    float invulnUntil;

    void Awake()
    {
        Current = max;
        if (controller == null) controller = GetComponent<PlayerController>();
        if (focus == null) focus = GetComponent<FocusSystem>();
        if (blinkRenderers == null || blinkRenderers.Length == 0) blinkRenderers = GetComponentsInChildren<SpriteRenderer>();
    }

    void Start() => OnChanged?.Invoke(Current, max);

    /// <summary>Returns false if the hit was ignored (invulnerable, dodging, i-frames, dead, or game over).
    /// groundOnly: a ground attack (the boss slam) that misses while the player is airborne in a jump.</summary>
    public bool TryDamage(int amount, bool groundOnly = false)
    {
        if (groundOnly && controller != null && controller.IsAirborne) return false;
        if (Invulnerable || AdminCheats.GodMode || IsDead || Time.time < invulnUntil) return false;
        if (controller != null && (controller.IsDodging || controller.IsInvulnerable)) return false;
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return false;

        Current = Mathf.Max(0, Current - amount);
        invulnUntil = Time.time + hitInvulnerability;
        if (focus != null && focus.IsFocusing) focus.Interrupt();
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.25f, 0.2f);
        if (TimeController.Instance != null) TimeController.Instance.HitStop(0.05f);
        OnChanged?.Invoke(Current, max);

        if (IsDead)
        {
            if (controller != null) controller.LockMovement(999f);
            var rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            foreach (var r in blinkRenderers) if (r != null) r.enabled = true;
            if (GetComponent<PlayerAnimator>() == null) transform.localScale = new Vector3(1.2f, 0.4f, 1f); // squashed "fallen" placeholder; PlayerAnimator shows the sprite death pose
            OnDied?.Invoke();
        }
        return true;
    }

    /// <summary>Restores HP (clamped to max). Returns the HP actually restored: 0 when dead or already full.</summary>
    public int Heal(int amount)
    {
        if (IsDead || amount <= 0 || Current >= max) return 0;
        int before = Current;
        Current = Mathf.Min(max, Current + amount);
        OnChanged?.Invoke(Current, max);
        return Current - before;
    }

    void Update()
    {
        if (IsDead) return;
        bool blinking = Time.time < invulnUntil;
        bool visible = !blinking || Mathf.Repeat(Time.time * 12f, 1f) > 0.5f;
        foreach (var r in blinkRenderers) if (r != null) r.enabled = visible;
    }
}
