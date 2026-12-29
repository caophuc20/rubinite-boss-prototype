using System;
using UnityEngine;

/// <summary>Player mana: starts full, regenerates passively on scaled time. The ultimate form (PlayerUltimate) spends a
/// full bar and pauses the regen while it lasts.</summary>
public class PlayerMana : MonoBehaviour
{
    [SerializeField] float max = 100f;
    [SerializeField] float regenPerSecond = 5f;

    public float Max => max;
    public float Current { get; private set; }
    public bool IsFull => Current >= max;
    public event Action<float, float> OnChanged;
    /// <summary>Stops the passive regen (Add still works).</summary>
    public bool RegenPaused { get; set; }

    void Awake() => Current = max;

    public bool TrySpend(float amount)
    {
        if (amount < 0f || Current < amount) return false;
        if (AdminCheats.InfiniteMana) return true;
        Current -= amount;
        OnChanged?.Invoke(Current, max);
        return true;
    }

    /// <summary>Adds mana (clamped to max) and returns the amount actually added.</summary>
    public float Add(float amount)
    {
        if (amount <= 0f || IsFull) return 0f;
        float before = Current;
        Current = Mathf.Min(max, Current + amount);
        OnChanged?.Invoke(Current, max);
        return Current - before;
    }

    void Update()
    {
        if (IsFull || RegenPaused) return;
        Current = Mathf.Min(max, Current + regenPerSecond * Time.deltaTime);
        OnChanged?.Invoke(Current, max);
    }
}
