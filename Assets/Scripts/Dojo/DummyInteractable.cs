using UnityEngine;

/// <summary>On the dojo readout board: E resets the damage-test stats.</summary>
public class DummyInteractable : Interactable
{
    public DamageTestReadout readout;

    void Reset()
    {
        promptVerb = "Reset stats";
        radius = 1.8f;
    }

    public override void Interact(PlayerInteractor who)
    {
        if (readout != null) readout.ResetStats();
        if (SpriteLibrary.Instance != null)
            ShapeFX.Spawn(SpriteLibrary.Instance.Ring, (Vector2)transform.position + Vector2.up * 1.2f, new Color(1f, 0.92f, 0.55f, 0.9f), 0.4f, 1.8f, 0.35f, 30);
    }
}
