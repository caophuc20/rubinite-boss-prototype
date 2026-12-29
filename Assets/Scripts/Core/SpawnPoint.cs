using System.Collections.Generic;
using UnityEngine;

/// <summary>Named arrival point for scene travel (ids: Default, FromVillage, FromArena, FromSakura). Looked up by SceneEntry.</summary>
public class SpawnPoint : MonoBehaviour
{
    public const string DefaultId = "Default";

    public string id = DefaultId;

    static readonly List<SpawnPoint> all = new List<SpawnPoint>();

    void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    void OnDisable() { all.Remove(this); }

    /// <summary>Returns the spawn point with this id, or null. Falls back to a scene search when called before the
    /// points have registered (SceneEntry runs early in Awake).</summary>
    public static SpawnPoint Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var s in all)
            if (s != null && s.id == id) return s;
        foreach (var s in FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
            if (s.id == id) return s;
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => all.Clear();
}
