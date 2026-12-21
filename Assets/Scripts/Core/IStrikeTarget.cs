using UnityEngine;

/// <summary>Anything a player Strike can damage (boss, training dummy). Resolved via GetComponentInParent.</summary>
public interface IStrikeTarget
{
    bool CanBeStruck { get; }
    void ReceiveStrike(float amount, bool weakPoint, Vector2 point);
}
