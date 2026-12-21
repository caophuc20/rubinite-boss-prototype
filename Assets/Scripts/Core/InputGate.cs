using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Blocks player actions (move, dodge, focus, strike) while any owner holds it (dialogue, travel menu, fades).
/// Cleared on every scene load.
/// </summary>
public static class InputGate
{
    static readonly HashSet<object> owners = new HashSet<object>();

    public static bool IsBlocked => owners.Count > 0;
    /// <summary>Time.frameCount of the last Acquire/Release/Clear that changed the gate.</summary>
    public static int LastChangeFrame { get; private set; } = -1;

    public static void Acquire(object owner)
    {
        if (owner != null && owners.Add(owner)) LastChangeFrame = Time.frameCount;
    }

    public static void Release(object owner)
    {
        if (owner != null && owners.Remove(owner)) LastChangeFrame = Time.frameCount;
    }

    public static void Clear()
    {
        if (owners.Count == 0) return;
        owners.Clear();
        LastChangeFrame = Time.frameCount;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        owners.Clear();
        LastChangeFrame = -1;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => Clear();
}
