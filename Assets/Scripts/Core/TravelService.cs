using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Scene travel between maps: the map table, the spawn-id handoff to the next scene's SceneEntry,
/// and the fade (TravelFader). The player is rebuilt with full HP on every scene load.
/// </summary>
public static class TravelService
{
    public struct MapInfo
    {
        public readonly string scene;
        public readonly string title;
        public readonly string label;

        public MapInfo(string scene, string title, string label)
        {
            this.scene = scene; this.title = title; this.label = label;
        }
    }

    static readonly MapInfo[] maps =
    {
        new MapInfo("BossArena", "Scarlet Arena", "Scarlet Arena (Boss)"),
        new MapInfo("Village", "Village of Ashvale", "Village of Ashvale"),
        new MapInfo("SakuraFalls", "Sakura Falls", "Sakura Falls"),
    };

    public static IReadOnlyList<MapInfo> Maps => maps;
    public static string CurrentScene => SceneManager.GetActiveScene().name;
    public static bool IsTraveling { get; internal set; }
    public static string PendingSpawnId { get; internal set; }

    internal static bool Arrived;

    public static bool CanLoad(string scene) => !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene);

    /// <summary>Returns the pending spawn id once (null when the scene was not entered through travel).</summary>
    public static string ConsumePendingSpawnId()
    {
        string id = PendingSpawnId;
        PendingSpawnId = null;
        return id;
    }

    /// <summary>Fades out, loads the scene and hands it the spawn id. Ignored while traveling or if the scene is not loadable.</summary>
    public static bool Travel(string scene, string spawnId)
    {
        if (IsTraveling || !CanLoad(scene)) return false;
        IsTraveling = true;
        TravelFader.Ensure().Run(scene, spawnId);
        return true;
    }

    /// <summary>Called by SceneEntry once the new scene has placed the player; starts the fade-in.</summary>
    public static void NotifyArrived() => Arrived = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsTraveling = false;
        PendingSpawnId = null;
        Arrived = false;
    }
}

/// <summary>Full-screen black fade used by TravelService. Created on demand and kept across scene loads.</summary>
public class TravelFader : MonoBehaviour
{
    const float FadeTime = 0.35f;
    const float ArriveTimeout = 2f;

    static TravelFader instance;

    Image image;

    public static TravelFader Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("TravelFader");
        DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var imgGo = new GameObject("Black", typeof(RectTransform));
        var rt = (RectTransform)imgGo.transform;
        rt.SetParent(go.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        instance = go.AddComponent<TravelFader>();
        instance.image = imgGo.AddComponent<Image>();
        instance.image.raycastTarget = false;
        instance.SetAlpha(0f);
        return instance;
    }

    void OnDestroy() { if (instance == this) instance = null; }

    public void Run(string scene, string spawnId) => StartCoroutine(Travel(scene, spawnId));

    IEnumerator Travel(string scene, string spawnId)
    {
        InputGate.Acquire(this);
        yield return Fade(0f, 1f);
        if (TimeController.Instance != null) TimeController.Instance.ResetTime();
        InputGate.Clear();
        TravelService.PendingSpawnId = spawnId;
        TravelService.Arrived = false;
        SceneManager.LoadScene(scene);
        float until = Time.unscaledTime + ArriveTimeout;
        while (!TravelService.Arrived && Time.unscaledTime < until) yield return null;
        yield return Fade(1f, 0f);
        TravelService.IsTraveling = false;
    }

    IEnumerator Fade(float from, float to)
    {
        float t = 0f;
        while (t < FadeTime)
        {
            SetAlpha(Mathf.Lerp(from, to, t / FadeTime));
            yield return null;
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f); // capped so a load hitch does not skip the fade
        }
        SetAlpha(to);
    }

    void SetAlpha(float a)
    {
        image.color = new Color(0f, 0f, 0f, a);
        image.enabled = a > 0f;
    }
}
