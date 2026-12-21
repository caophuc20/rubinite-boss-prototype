using System.Collections.Generic;
using UnityEngine;

/// <summary>Something the player can use with E when standing within radius of its root (feet).</summary>
public abstract class Interactable : MonoBehaviour
{
    public string promptVerb = "Talk";
    public float radius = 1.6f;
    [Tooltip("Prompt position relative to the root.")]
    public Vector2 promptOffset = new Vector2(0f, 2f);

    static readonly List<Interactable> all = new List<Interactable>();
    public static IReadOnlyList<Interactable> All => all;

    public virtual bool CanInteract => true;

    public abstract void Interact(PlayerInteractor who);

    protected virtual void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    protected virtual void OnDisable() { all.Remove(this); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => all.Clear();
}
