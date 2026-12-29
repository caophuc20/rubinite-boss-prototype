using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Admin panel debug overlays, each shown while its AdminCheats flag is on (also when the panel is closed): the FPS /
/// frame-time line and the player position / state readout (top-left HUD texts), and Collider2D outlines drawn in the
/// world with pooled LineRenderers (green solid, yellow trigger, cyan player), refreshed every 0.25 s for the colliders
/// near the camera. Shapes come from Collider2D.GetShapes, so box, circle, capsule, polygon, edge, composite and tilemap
/// colliders share one path.
/// </summary>
public class AdminDebugOverlay : MonoBehaviour
{
    public Text fpsText;
    public Text readoutText;
    [Tooltip("Unlit sprite material for the collider lines (wired by the scene builder).")]
    public Material lineMaterial;
    public float lineWidth = 0.035f;
    public float colliderRefresh = 0.25f;
    public int maxLines = 1500;

    static readonly Color SolidColor = new Color(0.3f, 1f, 0.35f, 0.9f);
    static readonly Color TriggerColor = new Color(1f, 0.9f, 0.2f, 0.9f);
    static readonly Color PlayerColor = new Color(0.25f, 0.95f, 1f, 1f);
    const int CircleSegments = 24;

    /// <summary>Lines drawn at the last collider refresh (tests).</summary>
    public int ActiveLines { get; private set; }

    float smoothDt = 1f / 60f, nextFps, nextReadout, nextColliders;
    readonly List<LineRenderer> pool = new List<LineRenderer>();
    readonly PhysicsShapeGroup2D shapes = new PhysicsShapeGroup2D();
    readonly List<Vector2> verts = new List<Vector2>();
    readonly List<Vector3> points = new List<Vector3>();
    Transform lineRoot;
    PlayerController player;
    Rigidbody2D playerBody;
    PlayerHealth health;
    PlayerStamina stamina;
    PlayerMana mana;
    PlayerUltimate ultimate;
    int sortingLayerId;

    void Awake()
    {
        if (fpsText != null) fpsText.gameObject.SetActive(false);
        if (readoutText != null) readoutText.gameObject.SetActive(false);
        var layers = SortingLayer.layers;
        sortingLayerId = layers.Length > 0 ? layers[layers.Length - 1].id : 0;
    }

    void OnDestroy()
    {
        if (lineRoot != null) Destroy(lineRoot.gameObject);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt > 0f) smoothDt = Mathf.Lerp(smoothDt, dt, 0.1f);
        float now = Time.unscaledTime;

        bool fps = AdminCheats.ShowFps;
        if (fpsText != null)
        {
            if (fpsText.gameObject.activeSelf != fps) fpsText.gameObject.SetActive(fps);
            if (fps && now >= nextFps)
            {
                nextFps = now + 0.25f;
                fpsText.text = "FPS " + (1f / Mathf.Max(0.0001f, smoothDt)).ToString("0.0") + "   " + (smoothDt * 1000f).ToString("0.0") + " ms";
            }
        }

        bool readout = AdminCheats.ShowReadout;
        if (readoutText != null)
        {
            if (readoutText.gameObject.activeSelf != readout) readoutText.gameObject.SetActive(readout);
            if (readout && now >= nextReadout) { nextReadout = now + 0.1f; readoutText.text = Readout(); }
        }

        if (AdminCheats.ShowColliders)
        {
            if (now >= nextColliders) { nextColliders = now + colliderRefresh; DrawColliders(); }
        }
        else if (ActiveLines > 0) HideLines(0);
    }

    void FindPlayer()
    {
        if (player != null) return;
        player = FindFirstObjectByType<PlayerController>();
        if (player == null) return;
        playerBody = player.GetComponent<Rigidbody2D>();
        health = player.GetComponent<PlayerHealth>();
        stamina = player.GetComponent<PlayerStamina>();
        mana = player.GetComponent<PlayerMana>();
        ultimate = player.GetComponent<PlayerUltimate>();
    }

    string Readout()
    {
        FindPlayer();
        var sb = new System.Text.StringBuilder();
        if (player != null)
        {
            Vector2 p = playerBody != null ? playerBody.position : (Vector2)player.transform.position;
            Vector2 v = playerBody != null ? playerBody.linearVelocity : Vector2.zero;
            sb.Append("pos ").Append(p.x.ToString("0.00")).Append(", ").Append(p.y.ToString("0.00"))
              .Append("   vel ").Append(v.magnitude.ToString("0.00")).Append('\n');
            if (health != null) sb.Append("HP ").Append(health.Current).Append('/').Append(health.Max);
            if (stamina != null) sb.Append("   STA ").Append(stamina.Current.ToString("0"));
            if (mana != null) sb.Append("   MANA ").Append(mana.Current.ToString("0"));
            sb.Append('\n');
            var flags = new List<string>();
            if (player.IsDodging) flags.Add("dashing");
            if (player.IsJumping) flags.Add(player.IsAirborne ? "airborne" : "jumping");
            if (player.IsInvulnerable) flags.Add("i-frames");
            if (!player.CanAct) flags.Add("cannot act");
            if (health != null && health.IsDead) flags.Add("dead");
            sb.Append("state ").Append(flags.Count > 0 ? string.Join(", ", flags) : "free").Append('\n');
            if (ultimate != null) sb.Append("ultimate ").Append(ultimate.State).Append('\n');
            var col = player.bodyCollider;
            sb.Append("collider ").Append(col == null ? "-" : col.enabled ? "on" : "off (noclip)").Append('\n');
        }
        else sb.Append("no player\n");
        sb.Append("gate ").Append(InputGate.IsBlocked ? "blocked" : "free")
          .Append("   timeScale ").Append(Time.timeScale.ToString("0.##")).Append('\n');
        sb.Append("scene ").Append(SceneManager.GetActiveScene().name);
        if (GameManager.Instance != null) sb.Append("   ").Append(GameManager.Instance.State);
        return sb.ToString();
    }

    // ---------------- collider outlines ----------------

    void DrawColliders()
    {
        FindPlayer();
        var cam = Camera.main;
        Rect view = new Rect(-1e6f, -1e6f, 2e6f, 2e6f);
        if (cam != null && cam.orthographic)
        {
            float h = cam.orthographicSize + 2f, w = cam.orthographicSize * cam.aspect + 2f;
            Vector2 c = cam.transform.position;
            view = new Rect(c.x - w, c.y - h, w * 2f, h * 2f);
        }
        int used = 0;
        foreach (var col in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (used >= maxLines) break;
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            if (col.compositeOperation != Collider2D.CompositeOperation.None) continue; // drawn by its CompositeCollider2D
            var b = col.bounds;
            if (!view.Overlaps(new Rect(b.min.x, b.min.y, b.size.x, b.size.y))) continue;
            bool isPlayer = player != null && col.transform.IsChildOf(player.transform);
            var color = isPlayer ? PlayerColor : col.isTrigger ? TriggerColor : SolidColor;
            shapes.Clear();
            if (col.GetShapes(shapes) <= 0) continue;
            var m = shapes.localToWorldMatrix;
            for (int s = 0; s < shapes.shapeCount && used < maxLines; s++)
            {
                var shape = shapes.GetShape(s);
                verts.Clear();
                shapes.GetShapeVertices(s, verts);
                points.Clear();
                bool loop = true;
                switch (shape.shapeType)
                {
                    case PhysicsShapeType2D.Circle:
                        AddCircle(m, verts[0], shape.radius);
                        break;
                    case PhysicsShapeType2D.Capsule:
                        AddCapsule(m, verts[0], verts[1], shape.radius);
                        break;
                    case PhysicsShapeType2D.Polygon:
                        foreach (var v in verts) points.Add(m.MultiplyPoint3x4(v));
                        break;
                    case PhysicsShapeType2D.Edges:
                        foreach (var v in verts) points.Add(m.MultiplyPoint3x4(v));
                        loop = false;
                        break;
                }
                if (points.Count < 2) continue;
                SetLine(used++, color, loop);
            }
        }
        HideLines(used);
        ActiveLines = used;
    }

    void AddCircle(Matrix4x4 m, Vector2 center, float radius)
    {
        for (int i = 0; i < CircleSegments; i++)
        {
            float a = i * Mathf.PI * 2f / CircleSegments;
            points.Add(m.MultiplyPoint3x4(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius));
        }
    }

    void AddCapsule(Matrix4x4 m, Vector2 a, Vector2 b, float radius)
    {
        Vector2 axis = b - a;
        float baseAngle = axis.sqrMagnitude > 1e-8f ? Mathf.Atan2(axis.y, axis.x) : 0f;
        const int half = CircleSegments / 2;
        for (int i = 0; i <= half; i++) // around b, from -90 to +90 degrees off the axis
        {
            float t = baseAngle - Mathf.PI * 0.5f + i * Mathf.PI / half;
            points.Add(m.MultiplyPoint3x4(b + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius));
        }
        for (int i = 0; i <= half; i++) // around a, from +90 to +270 degrees
        {
            float t = baseAngle + Mathf.PI * 0.5f + i * Mathf.PI / half;
            points.Add(m.MultiplyPoint3x4(a + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius));
        }
    }

    void SetLine(int index, Color color, bool loop)
    {
        if (lineRoot == null)
        {
            lineRoot = new GameObject("AdminColliderLines").transform; // scene root, so the lines are not under the HUD
        }
        while (pool.Count <= index)
        {
            var go = new GameObject("Line" + pool.Count);
            go.transform.SetParent(lineRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = lineMaterial;
            lr.widthMultiplier = lineWidth;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sortingLayerID = sortingLayerId;
            lr.sortingOrder = 32000;
            pool.Add(lr);
        }
        var line = pool[index];
        if (!line.gameObject.activeSelf) line.gameObject.SetActive(true);
        line.startColor = line.endColor = color;
        line.loop = loop;
        line.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++) { var p = points[i]; p.z = 0f; points[i] = p; }
        line.SetPositions(points.ToArray());
    }

    void HideLines(int from)
    {
        for (int i = from; i < pool.Count; i++)
            if (pool[i] != null && pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        if (from == 0) ActiveLines = 0;
    }
}
