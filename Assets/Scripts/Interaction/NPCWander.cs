using UnityEngine;

/// <summary>Ambient NPC wander: walks to random points within radius of its start, idles between walks,
/// and stands still while the player is close or input is blocked (dialogue, menus).</summary>
[RequireComponent(typeof(Rigidbody2D))]
public class NPCWander : MonoBehaviour
{
    public float radius = 3.5f;
    public float speed = 1.2f;
    public float idleMin = 1.5f;
    public float idleMax = 3.5f;
    public float stopNearPlayer = 1.5f;
    public Transform player;

    Rigidbody2D rb;
    Vector2 home, target;
    float idleUntil;
    bool walking;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        home = rb.position;
        idleUntil = Time.time + Random.Range(idleMin, idleMax);
    }

    void Start()
    {
        if (player == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) player = p.transform;
        }
    }

    void FixedUpdate()
    {
        if (InputGate.IsBlocked) return;
        if (player != null && Vector2.Distance(player.position, rb.position) < stopNearPlayer) return;

        if (!walking)
        {
            if (Time.time < idleUntil) return;
            target = home + Random.insideUnitCircle * radius;
            walking = true;
        }

        Vector2 next = Vector2.MoveTowards(rb.position, target, speed * Time.fixedDeltaTime);
        rb.MovePosition(next);
        if ((next - target).sqrMagnitude < 0.0004f)
        {
            walking = false;
            idleUntil = Time.time + Random.Range(idleMin, idleMax);
        }
    }
}
