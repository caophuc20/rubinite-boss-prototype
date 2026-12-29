using UnityEngine;

/// <summary>Frames of the six lightning effects (Assets/Art/VFX/VFX1..VFX6/Frames), written by LightningVfxSetup.
/// summon = VFX1, slash = VFX2, strike = VFX3, dissipate = VFX4, aura = VFX5, trail = VFX6.</summary>
public class LightningVfxSet : ScriptableObject
{
    public Sprite[] summon;
    public Sprite[] slash;
    public Sprite[] strike;
    public Sprite[] dissipate;
    public Sprite[] aura;
    public Sprite[] trail;
    [Header("pvfx sheets (Assets/Art/lightning/<effect>), frames in manifest order + per-frame ms")]
    public Sprite[] thunderclap;
    public float[] thunderclapMs;
    public Sprite[] empRing;
    public float[] empRingMs;
    public Sprite[] stormField;
    public float[] stormFieldMs;
    public Sprite[] voltStep;
    public float[] voltStepMs;
    public Sprite[] overcharge;
    public float[] overchargeMs;
    [Tooltip("Sprite-Unlit-Default: the effects glow regardless of the 2D lights.")]
    public Material material;
    [Tooltip("Demo/SpriteAdditive (Blend One One): glow copies that brighten an effect.")]
    public Material additiveMaterial;

    /// <summary>Average frame rate of a manifest clip (1000 x frames / total ms); 1000/60 when ms is missing.
    /// Every lightning sheet has equal frame durations, so this plays each frame for exactly its manifest ms.</summary>
    public static float Fps(float[] ms)
    {
        if (ms == null || ms.Length == 0) return 1000f / 60f;
        float sum = 0f;
        foreach (var m in ms) sum += m;
        return sum > 0f ? 1000f * ms.Length / sum : 1000f / 60f;
    }
}
