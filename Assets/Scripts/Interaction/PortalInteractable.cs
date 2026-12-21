using UnityEngine;

/// <summary>Waystone: E opens the travel menu with this portal's destination preselected.</summary>
public class PortalInteractable : Interactable
{
    public string destinationScene;
    public string arrivalSpawnId;
    public SpriteRenderer glow;
    public SpriteRenderer ring;
    public float pulseSpeed = 2.2f;

    Color glowColor, ringColor;
    Vector3 ringScale;

    void Reset() { promptVerb = "Travel"; }

    void Awake()
    {
        if (glow != null) glowColor = glow.color;
        if (ring != null) { ringColor = ring.color; ringScale = ring.transform.localScale; }
    }

    public override bool CanInteract => !TravelService.IsTraveling;

    public override void Interact(PlayerInteractor who)
    {
        if (TravelMenuUI.Instance != null) TravelMenuUI.Instance.OpenList(destinationScene, arrivalSpawnId);
    }

    void Update()
    {
        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
        if (glow != null) { var c = glowColor; c.a = glowColor.a * Mathf.Lerp(0.55f, 1f, k); glow.color = c; }
        if (ring != null)
        {
            var c = ringColor; c.a = ringColor.a * Mathf.Lerp(0.4f, 1f, 1f - k); ring.color = c;
            ring.transform.localScale = ringScale * Mathf.Lerp(0.92f, 1.08f, k);
        }
    }
}
