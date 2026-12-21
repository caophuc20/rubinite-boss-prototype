using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Minimal on/off switch for the scene's 2D lighting (visual only). Lives on the "Lighting" root created by the builders.
/// Lights off: the global light returns to intensity 1 white and every point light is disabled (the pre-lighting look).
/// Shadows off: shadowsEnabled = false on the shadow-casting lights.
/// Use the inspector toggles in play mode, or call SceneLighting.Instance.SetLights / SetShadows from code.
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

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }
    void Start() { Apply(); }
    void OnValidate() { if (Application.isPlaying) Apply(); }

    public void SetLights(bool on) { lightsEnabled = on; Apply(); }
    public void SetShadows(bool on) { shadowsEnabled = on; Apply(); }

    public void Apply()
    {
        if (globalLight != null)
        {
            globalLight.intensity = lightsEnabled ? litGlobalIntensity : 1f;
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
