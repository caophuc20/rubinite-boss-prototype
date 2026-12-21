using UnityEngine;

/// <summary>NPC that talks through DialogueUI and can end with a placeholder menu (shop, forge).</summary>
public class DialogueInteractable : Interactable
{
    public string speakerName = "Villager";
    [TextArea] public string[] lines = new string[0];
    [Header("Optional menu after the last line")]
    public bool hasMenu;
    public string menuTitle;
    public string[] menuItems = new string[0];
    public string menuFooter;
    [Tooltip("Flipped (localScale.x sign) to face the player when talked to.")]
    public Transform visual;

    public override void Interact(PlayerInteractor who)
    {
        if (visual != null && who != null)
        {
            float dx = who.transform.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.01f)
            {
                var s = visual.localScale;
                s.x = Mathf.Abs(s.x) * Mathf.Sign(dx);
                visual.localScale = s;
            }
        }
        if (DialogueUI.Instance != null) DialogueUI.Instance.Open(this);
    }
}
