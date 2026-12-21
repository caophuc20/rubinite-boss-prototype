using System.Collections.Generic;
using UnityEngine;

/// <summary>Something the player can study with Focus: supplies weak points, fill time, expose count, range and marks.</summary>
public interface IFocusTarget
{
    Vector2 FocusPosition { get; }
    float ObserveRange { get; }
    bool Observable { get; }
    float FillTime { get; }
    int ExposeCount { get; }
    BossWeakPoints WeakPoints { get; }
    SpriteRenderer[] ObservationMarks { get; }
}

/// <summary>Registry of active focus targets (targets register in OnEnable, unregister in OnDisable).</summary>
public static class FocusTargets
{
    static readonly List<IFocusTarget> all = new List<IFocusTarget>();

    public static IReadOnlyList<IFocusTarget> All => all;

    public static void Register(IFocusTarget t)
    {
        if (t != null && !all.Contains(t)) all.Add(t);
    }

    public static void Unregister(IFocusTarget t) => all.Remove(t);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => all.Clear();
}
