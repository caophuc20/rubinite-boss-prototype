using UnityEngine;

/// <summary>
/// Rubinite-style 3/4 top-down camera: SmoothDamp follow of the player with optional velocity look-ahead,
/// framing biased toward the player-boss midpoint when a boss is set (optional), clamped to the bounds,
/// with shake added after the clamp.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    public Transform player;
    [Tooltip("Optional. When set and near, framing is biased toward the player-boss midpoint.")]
    public Transform boss;
    public Rect arenaBounds = new Rect(-16f, -10f, 32f, 20f);
    public float smoothTime = 0.18f;
    [Range(0f, 1f)] public float bossBias = 0.4f;
    public float bossFrameDistance = 14f;
    public float lookUpOffset = 0.6f; // characters' pivots are at their feet

    [Header("Look-ahead (0 = off)")]
    public float lookAhead = 0f;
    public Rigidbody2D playerBody;
    public float lookAheadRefSpeed = 5f;
    public float lookAheadSmooth = 0.35f;

    Camera cam;
    CameraShake shake;
    Vector3 velocity;
    Vector3 basePos;
    Vector2 lookCurrent, lookVelocity;

    void Awake()
    {
        cam = GetComponent<Camera>();
        shake = GetComponent<CameraShake>();
        basePos = transform.position;
    }

    void Start()
    {
        if (playerBody == null && player != null) playerBody = player.GetComponent<Rigidbody2D>();
        if (player != null) basePos = Clamp(Desired());
        transform.position = basePos;
    }

    /// <summary>Jumps straight to the current framing (after a teleport or respawn).</summary>
    public void SnapToTarget()
    {
        if (player == null) return;
        lookCurrent = Vector2.zero;
        lookVelocity = Vector2.zero;
        basePos = Clamp(Desired());
        velocity = Vector3.zero;
        transform.position = basePos;
    }

    Vector3 Desired()
    {
        Vector2 p = player.position;
        Vector2 target = p;
        if (boss != null && boss.gameObject.activeInHierarchy && Vector2.Distance(p, boss.position) < bossFrameDistance)
        {
            Vector2 mid = (p + (Vector2)boss.position) * 0.5f;
            target = Vector2.Lerp(p, mid, bossBias);
        }
        target += lookCurrent;
        target.y += lookUpOffset;
        return new Vector3(target.x, target.y, -10f);
    }

    void UpdateLookAhead()
    {
        Vector2 goal = Vector2.zero;
        if (lookAhead > 0f && playerBody != null)
        {
            Vector2 v = playerBody.linearVelocity;
            float speed = v.magnitude;
            if (speed > 0.001f)
                goal = v / speed * (Mathf.Clamp01(speed / Mathf.Max(0.01f, lookAheadRefSpeed)) * lookAhead);
        }
        lookCurrent = Vector2.SmoothDamp(lookCurrent, goal, ref lookVelocity, lookAheadSmooth, Mathf.Infinity, Time.unscaledDeltaTime);
    }

    Vector3 Clamp(Vector3 pos)
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        pos.x = arenaBounds.width <= halfW * 2f ? arenaBounds.center.x : Mathf.Clamp(pos.x, arenaBounds.xMin + halfW, arenaBounds.xMax - halfW);
        pos.y = arenaBounds.height <= halfH * 2f ? arenaBounds.center.y : Mathf.Clamp(pos.y, arenaBounds.yMin + halfH, arenaBounds.yMax - halfH);
        pos.z = -10f;
        return pos;
    }

    void LateUpdate()
    {
        if (player != null)
        {
            UpdateLookAhead();
            Vector3 desired = Clamp(Desired());
            basePos = Vector3.SmoothDamp(basePos, desired, ref velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            basePos = Clamp(basePos);
        }
        Vector3 offset = shake != null ? shake.Tick() : Vector3.zero;
        transform.position = basePos + offset;
    }
}
