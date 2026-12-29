using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Water-walking feedback for the player. Each frame it checks whether the feet (the root position) are on a
/// WaterSurface. While on water it spawns ripples (faster while moving), footstep droplets, splashes on dodge start,
/// dodge end, strike, jump take-off and jump landing, shows a faint wobbling reflection of the Visual sprites (the player
/// has one animated SpriteRenderer; its copy follows the current frame, flipX and the jump height, mirrored about the feet),
/// fades the drop shadow and slows normal movement by waterSpeedMultiplier. While airborne in a jump no move ripples or
/// step splashes spawn. On land none of this happens and the shadow and speed are restored. When the shadow has a
/// HopShadow (the jump shrink/fade), the water blend is written to its baseAlpha instead of the colour.
/// </summary>
public class WaterWalker : MonoBehaviour
{
    [Header("References")]
    public PlayerController controller;
    public PlayerStrike strike;
    [Tooltip("The player's 'Visual' transform; its SpriteRenderers are mirrored into the reflection.")]
    public Transform visual;
    [Tooltip("The player's 'Shadow' drop shadow; it fades out while on water.")]
    public SpriteRenderer shadow;
    [Tooltip("Falls back to WaterFxPool.Instance.")]
    public WaterFxPool pool;
    public Rigidbody2D body;
    [Tooltip("Unlit material for the reflection copies (falls back to the pool material).")]
    public Material reflectionMaterial;

    [Header("Movement")]
    public float waterSpeedMultiplier = 0.9f;

    [Header("Ripples")]
    [Tooltip("Animated ripples last 1.2 s, so the walking rate is lower than the old 0.35/0.12 s (which drew a long streak).")]
    public float moveRippleIntervalSlow = 0.5f;
    public float moveRippleIntervalFast = 0.28f;
    public float idleRippleInterval = 0.9f;
    [Tooltip("Only for the static ring fallback; animated ripples last one pass of their frames.")]
    public float rippleLife = 1.1f;
    public float rippleStartScale = 1.15f;
    public float rippleEndScale = 1.35f;
    public float rippleAlpha = 0.75f;
    public Color rippleColor = Color.white;
    public float stepRippleStartScale = 0.7f;
    public float stepRippleEndScale = 0.85f;

    [Header("Splashes")]
    public float stepDistance = 0.6f;
    public int stepDroplets = 3;
    public int dodgeStartDroplets = 8;
    public int dodgeEndDroplets = 6;
    public int strikeDroplets = 5;
    public float strikeSplashDistance = 0.7f;
    public int jumpStartDroplets = 4;
    public int jumpLandDroplets = 8;

    [Header("Reflection")]
    public float reflectionAlpha = 0.32f;
    public Color reflectionTint = new Color(0.6f, 0.8f, 1f, 1f);
    public float wobbleAmp = 0.04f;
    public float wobbleOffset = 0.03f;
    public float wobbleFreq = 3.5f;
    public int reflectionSortingOrder = -39;

    [Header("Shadow")]
    public float shadowAlphaOnWater = 0.12f;
    [Tooltip("Seconds to blend the reflection and shadow between land and water.")]
    public float blendTime = 0.15f;

    /// <summary>True while the feet are on a WaterSurface (updated every frame).</summary>
    public bool OnWater { get; private set; }

    const float MovingSpeed = 0.2f;
    const float TeleportDistance = 2f;

    Transform reflectionRoot;
    readonly List<SpriteRenderer> sources = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> copies = new List<SpriteRenderer>();
    float blend, rippleTimer, stepAccum, shadowBaseAlpha;
    bool shadowCaptured;
    HopShadow shadowHop;
    Vector2 lastPos;

    WaterFxPool Pool => pool != null ? pool : WaterFxPool.Instance;
    Vector2 Feet => transform.position;

    void Awake()
    {
        if (controller == null) controller = GetComponent<PlayerController>();
        if (strike == null) strike = GetComponent<PlayerStrike>();
        if (body == null) body = GetComponent<Rigidbody2D>();
        if (visual == null) visual = transform.Find("Visual");
        if (shadow == null)
        {
            var s = transform.Find("Shadow");
            if (s != null) shadow = s.GetComponent<SpriteRenderer>();
        }
        if (shadow != null) shadowHop = shadow.GetComponent<HopShadow>();
    }

    void OnEnable()
    {
        if (controller != null)
        {
            controller.OnDodgeStarted += DodgeStarted; controller.OnDodgeEnded += DodgeEnded;
            controller.OnJumpStarted += JumpStarted; controller.OnJumpLanded += JumpLanded;
        }
        if (strike != null) strike.OnStrikeResolved += StrikeResolved;
        lastPos = Feet;
    }

    void OnDisable()
    {
        if (controller != null)
        {
            controller.OnDodgeStarted -= DodgeStarted;
            controller.OnDodgeEnded -= DodgeEnded;
            controller.OnJumpStarted -= JumpStarted;
            controller.OnJumpLanded -= JumpLanded;
            controller.surfaceSpeedMultiplier = 1f;
        }
        if (strike != null) strike.OnStrikeResolved -= StrikeResolved;
        OnWater = false;
        blend = 0f;
        ApplyBlend();
    }

    void Start()
    {
        if (shadow != null) { shadowBaseAlpha = shadowHop != null ? shadowHop.baseAlpha : shadow.color.a; shadowCaptured = true; }
        BuildReflection();
        ApplyBlend();
    }

    void BuildReflection()
    {
        if (visual == null) return;
        reflectionRoot = new GameObject("Reflection").transform;
        reflectionRoot.SetParent(transform, false);
        reflectionRoot.localScale = new Vector3(1f, -1f, 1f);
        var mat = reflectionMaterial != null ? reflectionMaterial : Pool != null ? Pool.material : null;
        foreach (var src in visual.GetComponentsInChildren<SpriteRenderer>(true))
        {
            var go = new GameObject(src.name);
            go.transform.SetParent(reflectionRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = mat != null ? mat : src.sharedMaterial;
            sr.sortingLayerID = src.sortingLayerID;
            sr.sortingOrder = reflectionSortingOrder;
            sources.Add(src);
            copies.Add(sr);
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Vector2 pos = Feet;
        OnWater = WaterSurface.AnyContains(pos);
        if (controller != null) controller.surfaceSpeedMultiplier = OnWater ? waterSpeedMultiplier : 1f;
        blend = Mathf.MoveTowards(blend, OnWater ? 1f : 0f, blendTime > 0f ? dt / blendTime : 1f);

        float moved = (pos - lastPos).magnitude;
        lastPos = pos;
        if (moved > TeleportDistance) moved = 0f;

        if (!OnWater || dt <= 0f)
        {
            rippleTimer = 0f;
            stepAccum = 0f;
            return;
        }

        var p = Pool;
        if (p == null) return;
        if (controller != null && controller.IsAirborne)
        {
            stepAccum = 0f;
            return;
        }

        float speed = body != null ? body.linearVelocity.magnitude : moved / dt;
        float maxSpeed = controller != null && controller.moveSpeed > 0f ? controller.moveSpeed : 5f;
        bool moving = speed > MovingSpeed;
        float interval = moving ? Mathf.Lerp(moveRippleIntervalSlow, moveRippleIntervalFast, Mathf.Clamp01(speed / maxSpeed)) : idleRippleInterval;
        rippleTimer += dt;
        if (rippleTimer >= interval)
        {
            rippleTimer = 0f;
            p.SpawnRipple(pos, rippleStartScale, rippleEndScale, rippleLife, rippleAlpha, rippleColor);
        }

        bool action = (controller != null && controller.IsDodging) || (strike != null && strike.IsStriking);
        if (action) { stepAccum = 0f; return; }
        stepAccum += moved;
        if (stepAccum >= stepDistance)
        {
            stepAccum = 0f;
            p.SpawnDroplets(pos, stepDroplets, 0.3f, 0.8f);
            p.SpawnRipple(pos, stepRippleStartScale, stepRippleEndScale, 0.6f, rippleAlpha * 0.6f, rippleColor);
        }
    }

    void LateUpdate()
    {
        ApplyBlend();
        if (reflectionRoot == null || blend <= 0f) return;

        float w = Mathf.Sin(Time.time * wobbleFreq * Mathf.PI * 2f);
        reflectionRoot.localPosition = new Vector3(wobbleOffset * Mathf.Sin(Time.time * wobbleFreq * Mathf.PI * 1.4f + 1f), 0f, 0f);
        reflectionRoot.localScale = new Vector3(1f + wobbleAmp * w, -1f, 1f);

        for (int i = 0; i < copies.Count; i++)
        {
            var src = sources[i];
            var dst = copies[i];
            if (src == null || dst == null) continue;
            dst.enabled = src.enabled && src.gameObject.activeInHierarchy;
            dst.sprite = src.sprite;
            dst.flipX = src.flipX;
            dst.flipY = src.flipY;
            // Pose relative to the player root; the mirrored root flips it about the feet.
            var st = src.transform;
            var tt = dst.transform;
            tt.localPosition = transform.InverseTransformPoint(st.position);
            tt.localRotation = Quaternion.Inverse(transform.rotation) * st.rotation;
            var ls = st.lossyScale;
            var rs = transform.lossyScale;
            tt.localScale = new Vector3(rs.x != 0f ? ls.x / rs.x : ls.x, rs.y != 0f ? ls.y / rs.y : ls.y, 1f);
            var c = src.color;
            dst.color = new Color(c.r * reflectionTint.r, c.g * reflectionTint.g, c.b * reflectionTint.b,
                c.a * reflectionTint.a * reflectionAlpha * blend);
        }
    }

    void ApplyBlend()
    {
        if (reflectionRoot != null) reflectionRoot.gameObject.SetActive(blend > 0f);
        if (shadow != null && shadowCaptured)
        {
            float a = Mathf.Lerp(shadowBaseAlpha, shadowAlphaOnWater, blend);
            if (shadowHop != null) shadowHop.baseAlpha = a;
            else
            {
                var c = shadow.color;
                c.a = a;
                shadow.color = c;
            }
        }
    }

    void Splash(Vector2 pos, int droplets, float speedMin, float speedMax, float rippleScale)
    {
        var p = Pool;
        if (p == null) return;
        p.SpawnDroplets(pos, droplets, speedMin, speedMax);
        p.SpawnRipple(pos, rippleStartScale, rippleScale, rippleLife, rippleAlpha, rippleColor);
    }

    void DodgeStarted()
    {
        if (WaterSurface.AnyContains(Feet)) Splash(Feet, dodgeStartDroplets, 0.8f, 1.8f, rippleEndScale * 1.5f);
    }

    void DodgeEnded()
    {
        if (WaterSurface.AnyContains(Feet)) Splash(Feet, dodgeEndDroplets, 0.6f, 1.4f, rippleEndScale * 1.2f);
    }

    void JumpStarted()
    {
        if (WaterSurface.AnyContains(Feet)) Splash(Feet, jumpStartDroplets, 0.4f, 1f, rippleEndScale);
    }

    void JumpLanded()
    {
        if (WaterSurface.AnyContains(Feet)) Splash(Feet, jumpLandDroplets, 0.7f, 1.6f, rippleEndScale * 1.4f);
    }

    void StrikeResolved(bool shattered)
    {
        if (!WaterSurface.AnyContains(Feet)) return;
        Vector2 facing = controller != null ? controller.Facing : Vector2.down;
        Vector2 at = Feet + facing * strikeSplashDistance;
        if (!WaterSurface.AnyContains(at)) at = Feet;
        Splash(at, strikeDroplets, 0.5f, 1.2f, rippleEndScale);
    }
}
