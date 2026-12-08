using UnityEngine;

// The same profile drives the test-scene prefab and the live Marathon reward.
[CreateAssetMenu(menuName = "Tetrabeasts/Reward Icon Animation Profile")]
public sealed class RewardIconAnimationProfile : ScriptableObject
{
    [Tooltip("Overall strength: scales particle count, size, travel and aura brightness. Zero disables the animated effects.")]
    [Range(0f, 4f)] public float intensity = 1f;
    [Header("Uncommon-style motes / embers")]
    [Range(1, 32)] public int particleCount = 9;
    [Range(.1f, 3f)] public float cyclesPerSecond = .65f;
    [Range(.25f, 3f)] public float particleSize = 1f;
    [Range(0f, 50f)] public float travelDistance = 16f;
    [Header("Frame circuit")]
    [Range(.02f, 1f)] public float circuitCyclesPerSecond = .16f;
    [InspectorName("Circuit Head Size"), Range(2f, 8f)] public float circuitPixelSize = 3f;
    [Tooltip("Length of each glowing frame comet, in icon-local pixels.")]
    [Range(12f, 180f)] public float circuitTrailLength = 38f;
    [Header("Square background edge glow")]
    [Range(0f, 1f)] public float auraOpacity = .3f;
    [Range(1f, 20f)] public float edgeGlowWidth = 8f;
    [Range(0f, .6f)] public float auraPulse = .15f;
    [Range(.1f, 4f)] public float auraPulseSpeed = 1.5f;

    static readonly RewardIconAnimationProfile[] defaults = new RewardIconAnimationProfile[10];
    public static RewardIconAnimationProfile For(RunModRarity rarity, bool debuff)
    {
        int tier = Mathf.Clamp((int)rarity, 0, 4);
        int index = tier * 2 + (debuff ? 1 : 0);
        if (!defaults[index])
            defaults[index] = Resources.Load<RewardIconAnimationProfile>(
                "RewardIconAnimationProfiles/" + (RunModRarity)tier + (debuff ? "_Debuff" : "_Buff"));
        return defaults[index];
    }
}
