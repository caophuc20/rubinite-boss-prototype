using UnityEngine;

/// <summary>
/// Drives the player sprite: picks the Animator state with Animator.Play (the controller has no parameters or
/// transitions), flips the sprite toward the facing (which follows movement, and the cursor during a strike), plays a
/// white hurt flash, leaves dash afterimages and shows the fallen pose on death.
/// Priority: dead &gt; attack (Attack then AttackRecover) &gt; Dash &gt; jump (Rise, Air, Fall by jump progress) &gt; Land &gt;
/// locomotion (Idle / Walk / Run by speed).
/// </summary>
[DefaultExecutionOrder(50)]
public class PlayerAnimator : MonoBehaviour
{
    [Header("References")]
    public PlayerController controller;
    public PlayerStrike strike;
    public PlayerHealth health;
    public SpriteRenderer body;
    public Animator animator;
    [Tooltip("The Visual child (rotated for the death pose).")]
    public Transform visual;
    [Tooltip("Shown on death (the static standing frame, rotated to lie down).")]
    public Sprite deathSprite;

    [Header("Locomotion")]
    public float idleSpeed = 0.2f;
    [Tooltip("Below this speed Walk plays, at or above it Run (normal move speed is 5, focus 2).")]
    public float runSpeed = 3f;

    [Header("Jump phases (fraction of the jump)")]
    public float riseEnd = 0.33f;
    public float fallStart = 0.67f;

    [Header("Effects")]
    public float flashTime = 0.1f;
    public float afterimageInterval = 0.045f;
    public Color afterimageColor = new Color(0.55f, 0.8f, 1f, 0.45f);
    public float afterimageLife = 0.22f;
    public Color deathTint = new Color(0.75f, 0.75f, 0.75f, 1f);

    /// <summary>Name of the state last played (for tests and debugging).</summary>
    public string CurrentState { get; private set; } = "Idle";

    static readonly int HIdle = Animator.StringToHash("Idle");
    static readonly int HWalk = Animator.StringToHash("Walk");
    static readonly int HRun = Animator.StringToHash("Run");
    static readonly int HDash = Animator.StringToHash("Dash");
    static readonly int HRise = Animator.StringToHash("JumpRise");
    static readonly int HAir = Animator.StringToHash("JumpAir");
    static readonly int HFall = Animator.StringToHash("JumpFall");
    static readonly int HLand = Animator.StringToHash("Land");
    static readonly int HAttack = Animator.StringToHash("Attack");
    static readonly int HRecover = Animator.StringToHash("AttackRecover");
    static readonly int FlashId = Shader.PropertyToID("_FlashAmount");

    Rigidbody2D rb;
    int current = HIdle, playFrame = -1;
    int attackPhase; // 0 none, 1 Attack, 2 AttackRecover
    float facingSign = 1f, flashLeft, afterimageTimer;
    int lastHp = int.MinValue;
    bool dead, hasFlash;
    Material flashMat;
    Color baseColor = Color.white;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (controller == null) controller = GetComponent<PlayerController>();
        if (strike == null) strike = GetComponent<PlayerStrike>();
        if (health == null) health = GetComponent<PlayerHealth>();
        if (visual == null) visual = transform.Find("Visual");
        if (body == null && visual != null) body = visual.GetComponent<SpriteRenderer>();
        if (animator == null && body != null) animator = body.GetComponent<Animator>();
        if (body != null)
        {
            hasFlash = body.sharedMaterial != null && body.sharedMaterial.HasProperty(FlashId);
            if (hasFlash) flashMat = body.material; // per-player instance
            baseColor = body.color;
        }
    }

    void OnEnable()
    {
        if (strike != null) strike.OnStrikeStarted += StrikeStarted;
        if (health != null) { health.OnChanged += HealthChanged; health.OnDied += Died; }
    }

    void OnDisable()
    {
        if (strike != null) strike.OnStrikeStarted -= StrikeStarted;
        if (health != null) { health.OnChanged -= HealthChanged; health.OnDied -= Died; }
    }

    void OnDestroy()
    {
        if (flashMat != null) Destroy(flashMat);
    }

    void StrikeStarted()
    {
        attackPhase = 1;
        Play(HAttack, "Attack", true);
    }

    void HealthChanged(int cur, int max)
    {
        if (lastHp != int.MinValue && cur < lastHp)
        {
            flashLeft = flashTime;
            SetFlash(true);
        }
        lastHp = cur;
    }

    void Died()
    {
        dead = true;
        attackPhase = 0;
        if (animator != null) animator.enabled = false;
        if (body != null)
        {
            if (deathSprite != null) body.sprite = deathSprite;
            body.color = new Color(baseColor.r * deathTint.r, baseColor.g * deathTint.g, baseColor.b * deathTint.b, baseColor.a);
        }
        if (visual != null)
        {
            var p = visual.localPosition; p.y = 0f; visual.localPosition = p;
            // Falls backward, away from the side it faces; the sprite pivot is the feet.
            visual.localRotation = Quaternion.Euler(0f, 0f, facingSign > 0f ? 90f : -90f);
        }
        CurrentState = "Dead";
    }

    void SetFlash(bool on)
    {
        if (body == null) return;
        if (hasFlash) flashMat.SetFloat(FlashId, on ? 1f : 0f);
        else body.color = on ? Color.white : baseColor;
    }

    void Play(int hash, string name, bool restart = false)
    {
        if (hash == current && !restart) return;
        current = hash;
        CurrentState = name;
        playFrame = Time.frameCount;
        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null) animator.Play(hash, 0, 0f);
    }

    bool CurrentFinished()
    {
        if (animator == null || !animator.isActiveAndEnabled || Time.frameCount <= playFrame) return false;
        var info = animator.GetCurrentAnimatorStateInfo(0);
        return info.shortNameHash == current && info.normalizedTime >= 1f;
    }

    void Update()
    {
        if (flashLeft > 0f)
        {
            flashLeft -= Time.unscaledDeltaTime; // unscaled, so the flash ends during hit-stop
            if (flashLeft <= 0f) SetFlash(false);
        }
        if (dead || controller == null) return;

        float fx = controller.Facing.x;
        if (Mathf.Abs(fx) > 0.1f) facingSign = Mathf.Sign(fx);
        if (body != null) body.flipX = facingSign < 0f;

        if (controller.IsDodging)
        {
            afterimageTimer -= Time.deltaTime;
            if (afterimageTimer <= 0f)
            {
                afterimageTimer = afterimageInterval;
                SpawnAfterimage();
            }
        }
        else afterimageTimer = 0f;

        if (attackPhase == 1 && current == HAttack && CurrentFinished()) { attackPhase = 2; Play(HRecover, "AttackRecover"); }
        else if (attackPhase == 2 && current == HRecover && CurrentFinished()) attackPhase = 0;
        if (attackPhase != 0 && !controller.IsDodging && !controller.IsJumping) return;
        attackPhase = 0;

        if (controller.IsDodging) { Play(HDash, "Dash"); return; }
        if (controller.IsJumping)
        {
            float t = controller.JumpT01;
            if (t >= fallStart) Play(HFall, "JumpFall");
            else if (t >= riseEnd) Play(HAir, "JumpAir");
            else Play(HRise, "JumpRise");
            return;
        }
        if (controller.IsLanding) { Play(HLand, "Land"); return; }

        float speed = rb != null ? rb.linearVelocity.magnitude : 0f;
        if (speed < idleSpeed) Play(HIdle, "Idle");
        else if (speed < runSpeed) Play(HWalk, "Walk");
        else Play(HRun, "Run");
    }

    void SpawnAfterimage()
    {
        if (body == null || body.sprite == null || visual == null) return;
        var fx = ShapeFX.Spawn(body.sprite, visual.position, afterimageColor, 1f, 1f, afterimageLife, 0);
        var sr = fx.GetComponent<SpriteRenderer>();
        sr.flipX = body.flipX;
        sr.sortingLayerID = body.sortingLayerID;
    }
}
