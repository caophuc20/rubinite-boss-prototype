using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Anything the player's ultimate form can paralyse. Resolved via GetComponentInParent from the struck collider.</summary>
public interface IParalyzable
{
    bool IsParalyzed { get; }
    /// <summary>Starts a paralysis. Refused (false) while already paralysed (no extension), during the immunity after
    /// the previous one, and when the owner's gate refuses (dead, phase transition, broken...).</summary>
    bool TryParalyze();
}

/// <summary>
/// Electrified paralysis status on an enemy root (boss, training dummy). Applied by PlayerUltimate when a strike lands in
/// the form. Lasts duration seconds (scaled time), then the enemy is immune for immunity seconds (anti-stunlock). The
/// owner reacts through IsParalyzed and the events (BossController freezes its brain, movement and animator).
/// Visuals, all created in Awake (bounded): a flickering cyan tint through the body material's _FlashColor/_FlashAmount
/// (a white hit flash at amount 1 from the owner wins for its frames), small VFX2 sparks crackling over the body, the
/// pvfx EMP shock ring on the ground under the feet (frames 0..holdEnd once, frames holdStart..holdEnd looped while
/// paralysed, then straight to the sheet's own fade-out frames at the end), a faint cyan Light2D and a "PARALYZED" label.
/// </summary>
[DefaultExecutionOrder(-100)] // the stun starts in a FixedUpdate (strike) and ends before every Update of the frame
public class Paralyzable : MonoBehaviour, IParalyzable
{
    public float duration = 1.2f;
    [Tooltip("After a paralysis ends: no new paralysis for this long (hits still deal damage).")]
    public float immunity = 2.5f;

    [Header("Visuals")]
    public LightningVfxSet vfx;
    [Tooltip("Body sprite; its material needs _FlashColor/_FlashAmount (Demo/SpriteFlash or SpriteFlashLit) for the tint.")]
    public SpriteRenderer body;
    public Color tintColor = new Color(0.45f, 0.95f, 1f, 1f);
    public float tintMin = 0.2f, tintMax = 0.4f;
    public float tintFlickerSpeed = 18f;

    [Tooltip("EMP shock ring scale (the sheet is 3 x 2 u at 1).")]
    public float fieldScale = 1.35f;
    public float fieldAlpha = 1f;
    public Vector2 fieldOffset = Vector2.zero;
    [Tooltip("World order on the Default layer: on the ground, under the enemy SortingGroup (0).")]
    public int fieldOrder = -28;
    [Tooltip("EMP frames looped while paralysed (the fully expanded, crackling ring).")]
    public int fieldHoldStart = 3, fieldHoldEnd = 7;

    [Tooltip("Sparks spawn in this box (local, around the body).")]
    public Vector2 sparkAreaCenter = new Vector2(0f, 0.85f);
    public Vector2 sparkAreaSize = new Vector2(1.0f, 1.5f);
    public int sparkPool = 4;
    public float sparkInterval = 0.1f;
    [Tooltip("VFX2 is 4 u long at scale 1.")]
    public float sparkScale = 0.16f;
    public float sparkFps = 26f;
    [Tooltip("Inside the enemy SortingGroup, in front of the body (0).")]
    public int sparkOrder = 15;

    public float labelHeight = 2.9f;
    public Color labelColor = new Color(0.55f, 0.95f, 1f, 1f);
    public float labelScale = 0.9f;

    public float lightIntensity = 0.7f;
    public float lightRadius = 2.5f;
    public float lightHeight = 0.9f;

    /// <summary>Owner gate (dead, phase transition, broken...); null = always allowed.</summary>
    [NonSerialized] public Func<bool> canParalyze;
    public event Action OnParalyzed;
    /// <summary>Fired when a paralysis ends: naturally, by End() or by Clear().</summary>
    public event Action OnRecovered;

    public bool IsParalyzed { get; private set; }
    public bool IsImmune => !IsParalyzed && Time.time < immuneUntil;
    public float Remaining => IsParalyzed ? Mathf.Max(0f, endsAt - Time.time) : 0f;
    public float ImmuneRemaining => IsImmune ? immuneUntil - Time.time : 0f;
    public int ParalyzeCount { get; private set; }
    public int RefusedCount { get; private set; }
    public SpriteRenderer Field => field;
    public int FieldFrame => fieldFrame;
    public Light2D StunLight => light2D;
    public float TintAmount => tintNow;
    /// <summary>Every object this component creates (fixed after Awake).</summary>
    public int PoolSize => 1 + (sparks != null ? sparks.Length : 0) + (light2D != null ? 1 : 0);

    static readonly int FlashId = Shader.PropertyToID("_FlashAmount");
    static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

    float endsAt, immuneUntil, sparkAt, fieldAcc, tintNow;
    int fieldFrame = -1, nextSpark;
    SpriteRenderer field;
    SpriteFramePlayer[] sparks;
    Light2D light2D;
    Material mat;
    bool matChecked;
    Color matColor0 = Color.white;

    void Awake()
    {
        if (vfx == null) return;
        // World object at the scene root: outside the enemy SortingGroup, so it lies on the ground under the sprite.
        var fgo = new GameObject("ParalysisField_" + name);
        field = fgo.AddComponent<SpriteRenderer>();
        if (vfx.material != null) field.sharedMaterial = vfx.material;
        field.sortingOrder = fieldOrder;
        field.enabled = false;
        fgo.transform.localScale = new Vector3(fieldScale, fieldScale, 1f);
        fgo.SetActive(false);

        var root = new GameObject("ParalysisFX").transform;
        root.SetParent(transform, false);
        sparks = new SpriteFramePlayer[Mathf.Max(0, sparkPool)];
        for (int i = 0; i < sparks.Length; i++)
        {
            var go = new GameObject("Spark_" + i);
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            if (vfx.material != null) sr.sharedMaterial = vfx.material;
            sr.sortingOrder = sparkOrder;
            sr.enabled = false;
            sparks[i] = go.AddComponent<SpriteFramePlayer>();
            go.SetActive(false);
        }

        var lgo = new GameObject("ParalysisLight");
        lgo.transform.SetParent(root, false);
        lgo.transform.localPosition = new Vector3(0f, lightHeight, 0f);
        light2D = lgo.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Point;
        light2D.color = tintColor;
        light2D.intensity = 0f;
        light2D.pointLightOuterRadius = lightRadius;
        light2D.pointLightInnerRadius = 0.2f;
        light2D.falloffIntensity = 0.7f;
        light2D.shadowsEnabled = false;
        var layers = SortingLayer.layers;
        var ids = new int[layers.Length];
        for (int i = 0; i < layers.Length; i++) ids[i] = layers[i].id;
        light2D.targetSortingLayers = ids;
        lgo.SetActive(false);
    }

    public bool TryParalyze()
    {
        if (!isActiveAndEnabled || IsParalyzed || Time.time < immuneUntil || (canParalyze != null && !canParalyze()))
        {
            RefusedCount++;
            return false;
        }
        IsParalyzed = true;
        endsAt = Time.time + duration;
        ParalyzeCount++;
        if (field != null)
        {
            field.transform.position = (Vector2)transform.position + fieldOffset;
            field.gameObject.SetActive(true);
            field.enabled = true;
            field.color = new Color(1f, 1f, 1f, fieldAlpha);
            fieldFrame = 0;
            fieldAcc = 0f;
            ShowFieldFrame();
        }
        sparkAt = Time.time;
        bool lights = SceneLighting.Instance == null || SceneLighting.Instance.lightsEnabled;
        if (light2D != null && lights) light2D.gameObject.SetActive(true);
        DamageNumber.Spawn((Vector2)transform.position + Vector2.up * labelHeight, "PARALYZED", labelColor, labelScale);
        OnParalyzed?.Invoke();
        return true;
    }

    /// <summary>Ends the paralysis now, as if it ran out: the immunity starts and the EMP ring plays its fade-out.</summary>
    public void End()
    {
        if (!IsParalyzed) return;
        IsParalyzed = false;
        immuneUntil = Time.time + immunity;
        RestoreTint();
        // The EMP ring goes straight to its own fade-out frames (holdEnd+1 .. last, about 0.5 s).
        if (fieldFrame >= 0 && fieldFrame <= fieldHoldEnd)
        {
            fieldFrame = fieldHoldEnd + 1;
            fieldAcc = 0f;
            ShowFieldFrame();
        }
        if (light2D != null) light2D.gameObject.SetActive(false);
        OnRecovered?.Invoke();
    }

    /// <summary>Hard reset (death, round over, disable): every visual hidden at once, no immunity.</summary>
    public void Clear()
    {
        bool was = IsParalyzed;
        IsParalyzed = false;
        immuneUntil = 0f;
        RestoreTint();
        HideField();
        if (sparks != null) foreach (var s in sparks) if (s != null) s.Stop(gameObject.activeInHierarchy);
        if (light2D != null)
        {
            if (gameObject.activeInHierarchy) light2D.gameObject.SetActive(false);
            else light2D.enabled = false;
        }
        if (was) OnRecovered?.Invoke();
    }

    void OnDisable() => Clear();

    void OnDestroy()
    {
        if (field != null) Destroy(field.gameObject);
    }

    void HideField()
    {
        fieldFrame = -1;
        if (field == null) return;
        field.enabled = false;
        field.gameObject.SetActive(false);
    }

    void ShowFieldFrame()
    {
        var frames = vfx.empRing;
        if (frames == null || fieldFrame < 0 || fieldFrame >= frames.Length) { HideField(); return; }
        field.sprite = frames[fieldFrame];
    }

    void Update()
    {
        if (IsParalyzed && Time.time >= endsAt) End();

        if (fieldFrame >= 0 && vfx != null)
        {
            // Frames 0..holdEnd once, holdStart..holdEnd looped while paralysed, then the tail frames to the end.
            fieldAcc += Time.deltaTime * LightningVfxSet.Fps(vfx.empRingMs);
            while (fieldAcc >= 1f && fieldFrame >= 0)
            {
                fieldAcc -= 1f;
                fieldFrame = fieldFrame == fieldHoldEnd && IsParalyzed ? fieldHoldStart : fieldFrame + 1;
                ShowFieldFrame();
            }
        }

        if (!IsParalyzed) return;
        if (sparks != null && sparks.Length > 0 && Time.time >= sparkAt)
        {
            sparkAt = Time.time + sparkInterval;
            SpawnSpark();
        }
        if (light2D != null && light2D.gameObject.activeSelf)
            light2D.intensity = lightIntensity * (0.6f + 0.4f * Mathf.PerlinNoise(Time.time * tintFlickerSpeed, 3.1f));
    }

    void SpawnSpark()
    {
        var s = sparks[nextSpark]; // round robin
        nextSpark = (nextSpark + 1) % sparks.Length;
        var p = sparkAreaCenter + new Vector2(UnityEngine.Random.Range(-0.5f, 0.5f) * sparkAreaSize.x, UnityEngine.Random.Range(-0.5f, 0.5f) * sparkAreaSize.y);
        s.transform.localPosition = p;
        s.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        float k = sparkScale * UnityEngine.Random.Range(0.8f, 1.2f);
        s.transform.localScale = new Vector3(k, k, 1f);
        s.Renderer.flipY = UnityEngine.Random.value < 0.5f;
        s.Play(vfx.slash, sparkFps, false, 0, 0.4f);
    }

    Material Mat()
    {
        if (!matChecked)
        {
            matChecked = true;
            // renderer.material returns the owner's instance when it already made one (BossController, TrainingDummy).
            if (body != null && body.sharedMaterial != null && body.sharedMaterial.HasProperty(FlashId) && body.sharedMaterial.HasProperty(FlashColorId))
            {
                mat = body.material;
                matColor0 = mat.GetColor(FlashColorId);
            }
        }
        return mat;
    }

    void LateUpdate()
    {
        if (!IsParalyzed) return;
        var m = Mat();
        if (m == null) return;
        // The owner's white hit flash (amount 1) shows for its frames; otherwise a flickering cyan tint.
        if (m.GetFloat(FlashId) >= 0.99f) { m.SetColor(FlashColorId, matColor0); return; }
        float n = Mathf.PerlinNoise(Time.time * tintFlickerSpeed, 0.37f);
        float flick = Mathf.Repeat(Time.time * tintFlickerSpeed * 0.5f, 1f) < 0.15f ? 1f : n; // brief bright pops
        tintNow = Mathf.Lerp(tintMin, tintMax, flick);
        m.SetColor(FlashColorId, tintColor);
        m.SetFloat(FlashId, tintNow);
    }

    void RestoreTint()
    {
        tintNow = 0f;
        if (mat == null) return;
        mat.SetColor(FlashColorId, matColor0);
        if (mat.GetFloat(FlashId) < 0.99f) mat.SetFloat(FlashId, 0f);
    }
}
