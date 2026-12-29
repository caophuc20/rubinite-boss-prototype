using System;
using UnityEngine;

/// <summary>
/// Player stamina, spent only by the dodge (PlayerController.TryDodge). Regenerates after a short delay since the last
/// dodge. Uses scaled time, so pause and hit-stop freeze both the delay and the regen.
/// </summary>
public class PlayerStamina : MonoBehaviour
{
    [SerializeField] float max = 100f;
    [SerializeField] float dodgeCost = 25f;
    [SerializeField] float regenPerSecond = 30f;
    [SerializeField] float regenDelay = 0.6f;

    public float Max => max;
    public float Current { get; private set; }
    /// <summary>The serialized base dodge cost.</summary>
    public float DodgeCost => dodgeCost;
    /// <summary>Multiplier on the dodge cost set by a buff (PlayerUltimate); 1 otherwise.</summary>
    public float CostMultiplier { get; set; } = 1f;
    /// <summary>What the next dodge costs (base cost x CostMultiplier).</summary>
    public float CurrentDodgeCost => dodgeCost * CostMultiplier;
    public bool CanDodge => Current >= CurrentDodgeCost;
    public bool IsFull => Current >= max;
    public event Action<float, float> OnChanged;
    /// <summary>Fired when a dodge was refused for lack of stamina.</summary>
    public event Action OnRefused;

    float lastSpendTime = float.NegativeInfinity;

    void Awake() => Current = max;

    /// <summary>Spends the dodge cost and returns true, or fires OnRefused and returns false.</summary>
    public bool TryConsumeDodge()
    {
        if (AdminCheats.InfiniteStamina) return true;
        if (!CanDodge) { OnRefused?.Invoke(); return false; }
        Current -= CurrentDodgeCost;
        lastSpendTime = Time.time;
        OnChanged?.Invoke(Current, max);
        return true;
    }

    public void Fill()
    {
        if (IsFull) return;
        Current = max;
        OnChanged?.Invoke(Current, max);
    }

    void Update()
    {
        if (IsFull || Time.time < lastSpendTime + regenDelay) return;
        Current = Mathf.Min(max, Current + regenPerSecond * Time.deltaTime);
        OnChanged?.Invoke(Current, max);
    }
}
