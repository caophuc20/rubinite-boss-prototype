using System.Collections.Generic;
using UnityEngine;

/// <summary>A pending boss hit that the player could perfect-dodge.</summary>
public interface IThreat
{
    bool Contains(Vector2 p);
    /// <summary>Seconds (scaled) until the threat would hit.</summary>
    float TimeToHit { get; }
}

/// <summary>Registry of pending boss hits, used for perfect-dodge detection.</summary>
public static class ThreatRegistry
{
    static readonly List<IThreat> threats = new List<IThreat>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => threats.Clear();

    public static void Register(IThreat t)
    {
        if (t != null && !threats.Contains(t)) threats.Add(t);
    }

    public static void Unregister(IThreat t) => threats.Remove(t);

    public static bool AnyImminent(Vector2 pos, float window)
    {
        for (int i = threats.Count - 1; i >= 0; i--)
        {
            var t = threats[i];
            if (t == null || (t is Object o && o == null)) { threats.RemoveAt(i); continue; }
            // Contains first: projectiles compute TimeToHit relative to the last queried point.
            if (!t.Contains(pos)) continue;
            float tth = t.TimeToHit;
            if (tth >= 0f && tth <= window) return true;
        }
        return false;
    }

    public static void Clear() => threats.Clear();
}
