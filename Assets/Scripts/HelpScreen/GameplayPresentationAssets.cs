using UnityEngine;

// Shared artwork for isolated help demonstrations and the additional special-block strike.
[CreateAssetMenu(menuName = "Tetrabeasts/Gameplay Presentation Assets")]
public sealed class GameplayPresentationAssets : ScriptableObject
{
    public GameObject[] lightningStrikes;
    public AudioClip[] lightningSounds;
    public CastleData castle;
    public MonsterData[] monsters;
    public TetrominoData[] pieces;
    public TetrominoData bomb, bolt, death, earthquake;
    public Sprite poison, fire, lightning, spikeLow, spikeHigh, stone, pylon, explosive, dead;
    public PlayerCharacterData commander;
    public GameObject castleGauge, reserveGauge, specialGauge;
    public Sprite teleport, zipPad, lightningWarning;
    public Sprite magicShieldDome, rowBlastWarning;
    public GameObject siphonParticles;
    public AudioClip uiHover, uiClick;
    public Sprite stoneDamaged, stoneCritical, obstacleBackground;
    public Sprite fullBoardWarning, invulnerabilityShield, gravityBoost, forcedDuplication;
    public static GameplayPresentationAssets Load() => Resources.Load<GameplayPresentationAssets>("GameplayPresentationAssets");
}
