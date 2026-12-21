using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// On the Player: picks the nearest usable Interactable in range of the feet, shows the world-space
/// "[E] verb" prompt above it and calls Interact on E.
/// </summary>
public class PlayerInteractor : MonoBehaviour
{
    public PlayerInputHandler input;
    public PlayerController controller;
    public PlayerHealth health;
    [Tooltip("World-space label root (lives at the scene root, not under the player).")]
    public GameObject promptRoot;
    public Text promptText;

    public Interactable Current { get; private set; }

    void Awake()
    {
        if (input == null) input = GetComponent<PlayerInputHandler>();
        if (controller == null) controller = GetComponent<PlayerController>();
        if (health == null) health = GetComponent<PlayerHealth>();
        if (promptRoot != null) promptRoot.SetActive(false);
    }

    void OnEnable() { if (input != null) input.OnInteract += HandleInteract; }
    void OnDisable()
    {
        if (input != null) input.OnInteract -= HandleInteract;
        if (promptRoot != null) promptRoot.SetActive(false);
    }

    bool Blocked => InputGate.IsBlocked || (health != null && health.IsDead);

    void Update()
    {
        Current = Blocked ? null : FindNearest();
        if (promptRoot == null) return;
        if (Current == null) { if (promptRoot.activeSelf) promptRoot.SetActive(false); return; }
        promptRoot.transform.position = (Vector2)Current.transform.position + Current.promptOffset;
        if (promptText != null) promptText.text = "[E] " + Current.promptVerb;
        if (!promptRoot.activeSelf) promptRoot.SetActive(true);
    }

    Interactable FindNearest()
    {
        Vector2 feet = transform.position;
        Interactable best = null;
        float bestDist = float.MaxValue;
        var all = Interactable.All;
        for (int i = 0; i < all.Count; i++)
        {
            var it = all[i];
            if (it == null || !it.isActiveAndEnabled || !it.CanInteract) continue;
            float d = Vector2.Distance(feet, it.transform.position);
            if (d <= it.radius && d < bestDist) { best = it; bestDist = d; }
        }
        return best;
    }

    void HandleInteract() => TryInteract();

    /// <summary>Uses the nearest interactable. Ignored while blocked or on the frame a panel opened/closed.</summary>
    public bool TryInteract()
    {
        if (Blocked || InputGate.LastChangeFrame == Time.frameCount) return false;
        Current = FindNearest();
        if (Current == null) return false;
        Current.Interact(this);
        return true;
    }
}
