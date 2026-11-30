using UnityEngine;

public enum SpecialType { None, Death, Bomb, Bolt, Earthquake, SlowGravity }

[CreateAssetMenu(menuName = "Blocks/TetrominoData")]
public class TetrominoData : ScriptableObject
{
    public string id;                 // "I", "T", "L", etc.
    public Color color = Color.white; 
    public Sprite backgroundImage;    // Tinted with color and drawn behind icons/portraits
    public Vector2Int[] cells;        // Relative cell offsets for the 4 tiles

    [Tooltip("The occupied cell in the authored formation that stays fixed during rotation.")]
    public Vector2Int rotationAnchorCell = Vector2Int.zero;

    public int RotationAnchorIndex
    {
        get
        {
            if (cells == null || cells.Length == 0) return 0;
            int index = System.Array.IndexOf(cells, rotationAnchorCell);
            return index >= 0 ? index : 0;
        }
    }

    public static Vector2Int RotateCell(Vector2Int cell, Vector2Int anchor, bool clockwise)
    {
        Vector2Int offset = cell - anchor;
        return anchor + (clockwise ? new Vector2Int(offset.y, -offset.x) : new Vector2Int(-offset.y, offset.x));
    }

    [Header("Special (optional)")]
    public SpecialType special = SpecialType.None;  // None = normal piece
    public Sprite specialSprite;                    // Shown on the special block tile/preview
    public float spawnWeight = 0.05f;
    public Sprite specialFlashSprite;  // Flashed on affected cells at activation
    public bool flashOnlyOccupied = true; // True = flash only occupied cells, false = flash all affected cells
    public AudioClip specialSFX;

    [Header("Slow Gravity")]
    [Range(0.05f, 1f)] public float slowGravityMultiplier = 0.50f;
    [Range(0f, 1f)] public float slowGravityRampRateMultiplier = 0.20f;
}
