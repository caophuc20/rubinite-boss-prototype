using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reusable rain layer: a grid of AmbientSpriteLoop tiles of the rain sheet (staggered start frames) covering the view
/// of targetCamera plus a margin. Built by the scene builders as a child of the Main Camera (local z 10, so it sits at
/// world z 0 and follows the camera and its shake). Drawn on the Default layer above the world (sortingOrder 650,
/// over the falling petals at 500) and below the HUD, which is a screen-space overlay canvas. Unlit, moderate alpha so
/// telegraphs and weak points stay readable. Animates on unscaled time, so it keeps falling in the travel-menu pause.
/// Turn it on / off with SceneLighting.SetRain (also dims the global light) or by activating this GameObject.
/// The grid is rebuilt when the camera's orthographic size or aspect changes.
/// </summary>
public class RainWeather : MonoBehaviour
{
    public Sprite[] frames;
    public float[] frameMs;
    public Material material;
    public Camera targetCamera;
    public string sortingLayerName = "Default";
    public int sortingOrder = 650;
    public Color tint = new Color(1f, 1f, 1f, 0.45f);
    [Tooltip("Extra world units covered around the view on every side.")]
    public float margin = 1f;
    public bool unscaledTime = true;
    [Tooltip("Playback rate of every tile (AmbientSpriteLoop.playbackSpeed). Below 1 = slower rain.")]
    public float playbackSpeed = 0.55f;
    [Tooltip("Tile scale: bigger tiles = fewer drops per area (1/tileScale^2).")]
    public float tileScale = 1.4f;

    readonly List<AmbientSpriteLoop> tiles = new List<AmbientSpriteLoop>();
    float builtSize = -1f, builtAspect = -1f;
    int cols, rows;
    Vector2 tileSize;

    /// <summary>Number of active rain tiles.</summary>
    public int TileCount => cols * rows;

    /// <summary>World rect the active tiles cover now.</summary>
    public Rect Coverage
    {
        get
        {
            var c = (Vector2)transform.position;
            return new Rect(c.x - cols * tileSize.x * 0.5f, c.y - rows * tileSize.y * 0.5f, cols * tileSize.x, rows * tileSize.y);
        }
    }

    void OnEnable() { Rebuild(); }

    void LateUpdate()
    {
        var cam = Cam();
        if (cam != null && (!Mathf.Approximately(cam.orthographicSize, builtSize) || !Mathf.Approximately(cam.aspect, builtAspect))) Rebuild();
    }

    Camera Cam() => targetCamera != null ? targetCamera : (targetCamera = GetComponentInParent<Camera>());

    public void Rebuild()
    {
        var cam = Cam();
        if (frames == null || frames.Length == 0 || frames[0] == null) return;
        float h = cam != null && cam.orthographic ? cam.orthographicSize * 2f : 14f;
        float w = h * (cam != null ? cam.aspect : 16f / 9f);
        builtSize = cam != null ? cam.orthographicSize : -1f;
        builtAspect = cam != null ? cam.aspect : -1f;
        float s = tileScale > 0f ? tileScale : 1f;
        Vector2 tile = frames[0].bounds.size * s; // frames are centred (pivot 64,64)
        tileSize = tile;
        cols = Mathf.CeilToInt((w + margin * 2f) / tile.x);
        rows = Mathf.CeilToInt((h + margin * 2f) / tile.y);
        int n = cols * rows;
        while (tiles.Count < n)
        {
            var go = new GameObject("RainTile_" + tiles.Count);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            if (material != null) sr.sharedMaterial = material;
            go.AddComponent<AmbientSpriteLoop>();
            tiles.Add(go.GetComponent<AmbientSpriteLoop>());
        }
        for (int i = 0; i < tiles.Count; i++) tiles[i].gameObject.SetActive(false);
        for (int i = 0; i < n; i++)
        {
            int cx = i % cols, cy = i / cols;
            var loop = tiles[i];
            loop.frames = frames;
            loop.frameMs = frameMs;
            loop.unscaledTime = unscaledTime;
            loop.playbackSpeed = playbackSpeed;
            loop.startFrame = (cx * 7 + cy * 13) % frames.Length; // staggered so neighbouring tiles don't change in step
            loop.transform.localPosition = new Vector3((cx - (cols - 1) * 0.5f) * tile.x, (cy - (rows - 1) * 0.5f) * tile.y, 0f);
            loop.transform.localScale = new Vector3(s, s, 1f);
            var sr = loop.GetComponent<SpriteRenderer>();
            sr.sortingLayerName = sortingLayerName;
            sr.sortingOrder = sortingOrder;
            sr.color = tint;
            loop.gameObject.SetActive(true);
        }
    }
}
