using System;
using UnityEngine;

/// <summary>Boss HP. Fires OnPhase2 once at or below the phase threshold.</summary>
public class BossHealth : MonoBehaviour, IStrikeTarget
{
    [SerializeField] float max = 100f;
    [Range(0f, 1f)] public float phase2Threshold = 0.5f;

    public float Max => max;
    public float Current { get; private set; }
    public bool IsPhase2 { get; private set; }
    public bool IsDead => Current <= 0f;
    public bool Invulnerable { get; set; }
    public bool CanBeStruck => !IsDead;

    public event Action<float, float> OnChanged;
    public event Action<float> OnDamaged;
    public event Action OnPhase2;
    public event Action OnDied;

    void Awake() { Current = max; }
    void Start() => OnChanged?.Invoke(Current, max);

    public void ReceiveStrike(float amount, bool weakPoint, Vector2 point) => TakeDamage(amount);

    public void TakeDamage(float amount)
    {
        if (IsDead || Invulnerable || amount <= 0f) return;
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;
        Current = Mathf.Max(0f, Current - amount);
        OnChanged?.Invoke(Current, max);
        OnDamaged?.Invoke(amount);

        if (!IsPhase2 && Current > 0f && Current <= max * phase2Threshold)
        {
            IsPhase2 = true;
            OnPhase2?.Invoke();
        }
        if (IsDead) OnDied?.Invoke();
    }

    /// <summary>Admin panel: sets HP to f x Max (ignores Invulnerable). Fires OnPhase2 once at or below the threshold and
    /// OnDied at 0 (the normal victory path). Raising HP again does not undo phase 2. No-op when dead or the round is over.</summary>
    public void AdminSetHealth01(float f)
    {
        if (IsDead) return;
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;
        Current = Mathf.Clamp01(f) * max;
        OnChanged?.Invoke(Current, max);
        if (!IsPhase2 && Current > 0f && Current <= max * phase2Threshold)
        {
            IsPhase2 = true;
            OnPhase2?.Invoke();
        }
        if (IsDead) OnDied?.Invoke();
    }
}
