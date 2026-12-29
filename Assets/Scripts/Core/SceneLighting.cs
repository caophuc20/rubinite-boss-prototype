using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Minimal on/off switch for the scene's 2D lighting (visual only). Lives on the "Lighting" root created by the builders.
/// Lights off: the global light returns to intensity 1 white and every point light is disabled (the pre-lighting look).
/// Shadows off: shadowsEnabled = false on the shadow-casting lights.
/// Rain / caustics: activate or deactivate the rain layer and the registered caustics objects.
/// Use the inspector toggles in play mode, or call SceneLighting.Instance.SetLights / SetShadows / SetRain / SetCaustics from code.
/// </summary>
public class SceneLighting : MonoBehaviour
{
    public static SceneLighting Instance { get; private set; }

    public bool lightsEnabled = true;
    public bool shadowsEnabled = true;

    public Light2D globalLight;
    public float litGlobalIntensity = 0.65f;
    public Color litGlobalColor = Color.white;
    [Tooltip("Every non-global light in the scene.")]
    public Light2D[] lights;
    [Tooltip("The lights that cast shadows when shadows are enabled.")]
    public Light2D[] shadowLights;

    [Header("Weather")]
    [Tooltip("Rain layer on/off (the RainWeather child of the Main Camera). On in the Village, off in the Boss Arena and Sakura Falls.")]
    public bool rainEnabled;
    public RainWeather rain;
    [Tooltip("Global light multiplier while it rains (lights enabled only).")]
    [Range(0.5f, 1f)] public float rainGlobalMultiplier = 0.85f;

    [Header("Water")]
    [Tooltip("Underwater caustics on/off (Sakura Falls lake, Village pond and stream). On by default; the Boss Arena has none.")]
    public bool causticsEnabled = true;
    [Tooltip("Every caustics renderer object in the scene, registered by the scene builder.")]
    public GameObject[] caustics;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }
    void Start() { Apply(); }
    // Deferred: activating renderers (caustics) inside OnValidate makes Unity warn "SendMessage cannot be called during OnValidate".
    void OnValidate()
    {
#if UNITY_EDITOR
        if (Application.isPlaying) UnityEditor.EditorApplication.delayCall += () => { if (this != null) Apply(); };
#endif
    }

    public void SetLights(bool on) { lightsEnabled = on; Apply(); }
    public void SetShadows(bool on) { shadowsEnabled = on; Apply(); }
    public void SetRain(bool on) { rainEnabled = on; Apply(); }
    public void SetCaustics(bool on) { causticsEnabled = on; Apply(); }

    /// <summary>True when the scene has at least one registered caustics object.</summary>
    public bool HasCaustics
    {
        get
        {
            if (caustics != null)
                foreach (var c in caustics)
                    if (c != null) return true;
            return false;
        }
    }

    public void Apply()
    {
        if (caustics != null)
            foreach (var c in caustics)
                if (c != null && c.activeSelf != causticsEnabled) c.SetActive(causticsEnabled);
        bool raining = rainEnabled && rain != null;
        if (rain != null && rain.gameObject.activeSelf != rainEnabled) rain.gameObject.SetActive(rainEnabled);
        if (globalLight != null)
        {
            globalLight.intensity = lightsEnabled ? litGlobalIntensity * (raining ? rainGlobalMultiplier : 1f) : 1f;
            globalLight.color = lightsEnabled ? litGlobalColor : Color.white;
        }
        if (lights != null)
            foreach (var l in lights)
                if (l != null) l.enabled = lightsEnabled;
        if (shadowLights != null)
            foreach (var l in shadowLights)
                if (l != null) l.shadowsEnabled = shadowsEnabled;
    }
}
