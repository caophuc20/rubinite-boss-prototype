using UnityEngine;

/// <summary>Endless loop of an ambient sprite sheet (waterfall, caustics, rain tiles) on the SpriteRenderer of this
/// GameObject. Unlike SpriteFramePlayer it honours a duration per frame (frameMs, from the sheet's manifest.json) and
/// starts playing by itself when enabled. startFrame offsets tiled / stacked instances so their frames don't change in
/// step. Runs on unscaled time by default, so ambience keeps moving through the travel-menu pause and hit-stop
/// (like LightFlicker); clear unscaledTime to freeze it with the game.</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class AmbientSpriteLoop : MonoBehaviour
{
    public Sprite[] frames;
    [Tooltip("Duration of each frame in ms (parallel to frames). Missing entries use 100 ms.")]
    public float[] frameMs;
    public int startFrame;
    [Tooltip("Playback rate multiplier on frameMs (1 = manifest speed, 0.55 = each frame lasts 1/0.55 as long).")]
    public float playbackSpeed = 1f;
    [Tooltip("Advance on unscaled time (keeps animating while timeScale is 0).")]
    public bool unscaledTime = true;

    /// <summary>Index into frames of the sprite shown now (-1 before the first frame).</summary>
    public int CurrentFrame { get; private set; } = -1;

    SpriteRenderer sr;
    float t;

    float Ms(int i) => frameMs != null && i < frameMs.Length && frameMs[i] > 0f ? frameMs[i] : 100f;

    void OnEnable()
    {
        if (frames == null || frames.Length == 0) return;
        sr = GetComponent<SpriteRenderer>();
        t = 0f;
        Show(((startFrame % frames.Length) + frames.Length) % frames.Length);
    }

    void Update()
    {
        if (frames == null || frames.Length == 0 || CurrentFrame < 0) return;
        t += (unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime) * 1000f * playbackSpeed;
        int idx = CurrentFrame;
        int guard = frames.Length; // a long hitch skips at most one loop
        while (t >= Ms(idx) && guard-- > 0)
        {
            t -= Ms(idx);
            idx = (idx + 1) % frames.Length;
        }
        if (guard <= 0) t = 0f;
        if (idx != CurrentFrame) Show(idx);
    }

    void Show(int idx)
    {
        CurrentFrame = idx;
        sr.sprite = frames[idx];
    }
}
