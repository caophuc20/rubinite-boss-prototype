using System;
using UnityEngine;

/// <summary>Plays a sprite array on the SpriteRenderer of this GameObject at a fixed fps on scaled time (or unscaled time
/// when unscaledTime is set). A one-shot fades
/// its alpha over the last fadeTail01 of its life, then deactivates the GameObject and fires OnFinished; a loop runs
/// until Stop. Alpha = baseAlpha x fade; the renderer colour's rgb is kept. reverse plays the same sprites from the last
/// frame to the first (startFrame then counts from the end).</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteFramePlayer : MonoBehaviour
{
    [Range(0f, 1f)] public float baseAlpha = 1f;
    [Tooltip("Advance on unscaled time (keeps playing at full speed through slow-mo, hit-stop and pause).")]
    public bool unscaledTime;

    public bool IsPlaying { get; private set; }
    public event Action<SpriteFramePlayer> OnFinished;
    /// <summary>Index into the sprite array of the frame shown now (-1 before the first Play).</summary>
    public int CurrentFrame { get; private set; } = -1;
    public bool Reversed => reverse;

    SpriteRenderer sr;
    Sprite[] frames;
    float fps, fadeTail01, t;
    bool loop, reverse;
    int startFrame;

    public SpriteRenderer Renderer => sr != null ? sr : (sr = GetComponent<SpriteRenderer>());

    public void Play(Sprite[] sprites, float framesPerSecond, bool looping, int start = 0, float fadeTail = 0f, bool reversed = false)
    {
        if (sprites == null || sprites.Length == 0) { Stop(); return; }
        frames = sprites;
        fps = Mathf.Max(0.01f, framesPerSecond);
        loop = looping;
        reverse = reversed;
        startFrame = Mathf.Clamp(start, 0, sprites.Length - 1);
        fadeTail01 = Mathf.Clamp01(fadeTail);
        t = 0f;
        IsPlaying = true;
        gameObject.SetActive(true);
        Renderer.enabled = true;
        Apply();
    }

    /// <summary>Hides the effect. deactivate false only disables the renderer (safe while the hierarchy is being
    /// deactivated or destroyed).</summary>
    public void Stop(bool deactivate = true)
    {
        IsPlaying = false;
        if (Renderer != null) Renderer.enabled = false;
        if (deactivate) gameObject.SetActive(false);
    }

    void Update()
    {
        if (!IsPlaying) return;
        t += unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (!loop && t >= frames.Length / fps)
        {
            Stop();
            OnFinished?.Invoke(this);
            return;
        }
        Apply();
    }

    void Apply()
    {
        int n = frames.Length;
        int f = (int)(t * fps);
        int idx = loop ? (startFrame + f) % n : Mathf.Min(n - 1, startFrame + f);
        if (reverse) idx = n - 1 - idx;
        CurrentFrame = idx;
        Renderer.sprite = frames[idx];
        float a = baseAlpha;
        if (!loop && fadeTail01 > 0f)
        {
            float life01 = t * fps / n;
            float k = Mathf.Clamp01((1f - life01) / fadeTail01);
            a *= k;
        }
        var c = Renderer.color; c.a = a;
        Renderer.color = c;
    }
}
