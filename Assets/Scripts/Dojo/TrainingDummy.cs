using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Dojo training dummy: a strike target and focus target with weak points. Shows floating damage numbers,
/// flashes and plays Hit on every strike, breaks at breakThreshold accumulated damage and rebuilds itself.
/// </summary>
public class TrainingDummy : MonoBehaviour, IStrikeTarget, IFocusTarget
{
    public float breakThreshold = 100f;
    public float rebuildDelay = 2f;
    public float observeRange = 8f;
    public float fillTime = 2.5f;
    public int exposeCount = 1;

    [Header("References")]
    public Animator animator;
    public SpriteRenderer body;
    public BossWeakPoints weakPoints;
    [Tooltip("Small marks above the dummy that light up as observation builds.")]
    public SpriteRenderer[] marks;
    [Tooltip("Damage numbers spawn at the top of this collider.")]
    public Collider2D hurtbox;

    /// <summary>(amount, weakPoint) for every strike received while not broken.</summary>
    public event Action<float, bool> OnStruck;
    public float Accumulated { get; private set; }
    public bool IsBroken { get; private set; }

    public bool CanBeStruck => !IsBroken;
    public Vector2 FocusPosition => transform.position;
    public float ObserveRange => observeRange;
    public bool Observable => !IsBroken;
    public float FillTime => fillTime;
    public int ExposeCount => exposeCount;
    public BossWeakPoints WeakPoints => weakPoints;
    public SpriteRenderer[] ObservationMarks => marks;

    static readonly int HIdle = Animator.StringToHash("Idle");
    static readonly int HHit = Animator.StringToHash("Hit");
    static readonly int HBreaking = Animator.StringToHash("Breaking");
    static readonly int FlashId = Shader.PropertyToID("_FlashAmount");
    static readonly Color WeakColor = new Color(1f, 0.82f, 0.25f, 1f);
    const float FlashTime = 0.08f;

    Material flashMat;
    bool hasFlash;
    Color baseColor = Color.white;
    float flashLeft; // unscaled, so the flash ends during hit-stop
    bool hitPlaying;
    int hitFrame;
    Paralyzable paralysis;

    void Awake()
    {
        if (weakPoints == null) weakPoints = GetComponent<BossWeakPoints>();
        // Electrified paralysis is visual only on the dummy (tint, EMP field, sparks); refused while broken.
        paralysis = GetComponent<Paralyzable>();
        if (paralysis != null) paralysis.canParalyze = () => !IsBroken;
        if (body != null)
        {
            if (animator == null) animator = body.GetComponent<Animator>();
            hasFlash = body.sharedMaterial != null && body.sharedMaterial.HasProperty(FlashId);
            if (hasFlash) flashMat = body.material; // per-dummy instance
            baseColor = body.color;
        }
    }

    void OnEnable() => FocusTargets.Register(this);
    void OnDisable() => FocusTargets.Unregister(this);

    public void ReceiveStrike(float amount, bool weakPoint, Vector2 point)
    {
        if (IsBroken) return;

        Vector2 at = hurtbox != null
            ? new Vector2(transform.position.x, hurtbox.bounds.max.y)
            : (Vector2)transform.position + Vector2.up * 1.6f;
        string amountText = amount.ToString("0.##");
        if (weakPoint) DamageNumber.Spawn(at, "WEAK POINT\n" + amountText, WeakColor, 1.4f);
        else DamageNumber.Spawn(at, amountText, Color.white);

        flashLeft = FlashTime;
        SetFlash(true);
        Play(HHit);
        hitPlaying = true;
        hitFrame = Time.frameCount;

        Accumulated += amount;
        OnStruck?.Invoke(amount, weakPoint);
        if (Accumulated >= breakThreshold) StartCoroutine(BreakRoutine());
    }

    IEnumerator BreakRoutine()
    {
        IsBroken = true;
        hitPlaying = false;
        if (weakPoints != null) weakPoints.HideAll();
        if (paralysis != null) paralysis.Clear();
        Play(HBreaking); // non-looping clip: the Animator holds the last frame
        yield return new WaitForSeconds(ClipLength("Breaking", 0.75f) + rebuildDelay);
        Play(HIdle);
        Accumulated = 0f;
        IsBroken = false;
        if (SpriteLibrary.Instance != null)
            ShapeFX.Spawn(SpriteLibrary.Instance.Ring, (Vector2)transform.position + Vector2.up * 0.75f, new Color(0.8f, 1f, 1f, 0.9f), 0.6f, 2.4f, 0.4f, 30);
    }

    float ClipLength(string clipName, float fallback)
    {
        var ctrl = animator != null ? animator.runtimeAnimatorController : null;
        if (ctrl == null) return fallback;
        foreach (var c in ctrl.animationClips) if (c != null && c.name == clipName) return c.length;
        return fallback;
    }

    void Play(int hash)
    {
        if (animator != null && animator.runtimeAnimatorController != null) animator.Play(hash, 0, 0f);
    }

    void SetFlash(bool on)
    {
        if (body == null) return;
        if (hasFlash) flashMat.SetFloat(FlashId, on ? 1f : 0f);
        else body.color = on ? Color.white : baseColor;
    }

    void Update()
    {
        if (flashLeft > 0f)
        {
            flashLeft -= Time.unscaledDeltaTime;
            if (flashLeft <= 0f) SetFlash(false);
        }
        if (hitPlaying && animator != null && Time.frameCount > hitFrame)
        {
            var info = animator.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash == HHit && info.normalizedTime >= 1f)
            {
                hitPlaying = false;
                Play(HIdle);
            }
        }
    }

    void OnDestroy()
    {
        if (flashMat != null) Destroy(flashMat);
    }
}
