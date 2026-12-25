using UnityEngine;
using UnityEngine.UI;

// Small cell grid the reward icon effects paint into, so they stay chunky and get
// a clean dark outline like the game's sprites. Shared by RewardCurseOoze (debuffs)
// and RewardRoyalTrim (buffs). Static because UI meshes build on the main thread.
public static class RewardPixelCanvas
{
    // The frame is Size x Size cells; the zones are the space around it.
    public const int Size = 51;
    public const int DropRows = 17;
    public const int RiseRows = 17;
    const int SideMargin = 2;
    const int GridWidth = Size + SideMargin * 2;
    const int GridHeight = Size + DropRows + RiseRows;
    // ToneAuto cells are lit from the left when emitted; the others keep their own tone.
    public const byte Empty = 0, ToneAuto = 1, ToneBody = 2, ToneLight = 3, ToneShade = 4, ToneOutline = 5, ToneShine = 6;

    static readonly byte[] cells = new byte[GridWidth * GridHeight];
    static readonly byte[] shaded = new byte[GridWidth * GridHeight];

    public static void Clear() => System.Array.Clear(cells, 0, cells.Length);

    // (0, 0) is the frame's bottom-left cell; negative y is below it.
    public static void Set(int x, int y, byte value)
    {
        x += SideMargin; y += DropRows;
        if (x < 0 || x >= GridWidth || y < 0 || y >= GridHeight) return;
        cells[y * GridWidth + x] = value;
    }

    // '#' auto-lit, 'o' light, 's' body, 'd' shaded, 'x' dark, '.' see-through.
    public static void Stamp(string[] sprite, int left, int bottom, int clipBelow = -DropRows)
    {
        for (int row = 0; row < sprite.Length; row++)
            for (int x = 0; x < sprite[row].Length; x++)
            {
                char c = sprite[row][x];
                if (c == '.' || bottom + sprite.Length - 1 - row < clipBelow) continue;
                Set(left + x, bottom + sprite.Length - 1 - row, Tone(c));
            }
    }

    public static byte Tone(char c) =>
        c == '#' ? ToneAuto : c == 'o' ? ToneLight : c == 's' ? ToneBody : c == 'd' ? ToneShade : ToneOutline;

    // Brightens a diagonal band; distance is measured from the frame's top-left corner.
    public static void Shine(float distance, float halfWidth)
    {
        for (int y = 0; y < GridHeight; y++)
            for (int x = 0; x < GridWidth; x++)
            {
                int i = y * GridWidth + x;
                if (cells[i] == Empty || cells[i] == ToneOutline) continue;
                float off = Mathf.Abs(x - SideMargin + (Size - 1 + DropRows - y) - distance);
                if (off <= halfWidth) cells[i] = cells[i] == ToneShade ? ToneLight : ToneShine;
            }
    }

    static bool Filled(int x, int y) =>
        x >= 0 && x < GridWidth && y >= 0 && y < GridHeight && cells[y * GridWidth + x] != Empty;

    public static void Emit(VertexHelper mesh, Rect rect, Color color)
    {
        Color body = Color.Lerp(color, Color.black, .22f), shade = Color.Lerp(color, Color.black, .52f);
        Color outline = Color.Lerp(color, Color.black, .88f);
        Color light = Color.Lerp(MarathonSelectionBorder.VibrantTint(color), Color.white, .25f);
        Color shine = Color.Lerp(light, Color.white, .75f);
        shine.a = body.a = shade.a = outline.a = light.a = color.a;

        for (int y = 0; y < GridHeight; y++)
            for (int x = 0; x < GridWidth; x++)
            {
                byte cell = cells[y * GridWidth + x];
                bool left = Filled(x - 1, y), right = Filled(x + 1, y), up = Filled(x, y + 1), down = Filled(x, y - 1);
                if (cell == ToneAuto) cell = !down || !right ? ToneShade : !left ? ToneLight : ToneBody;
                else if (cell == Empty && (left || right || up || down)) cell = ToneOutline;
                shaded[y * GridWidth + x] = cell;
            }

        // Merge each row into runs so an effect costs a few hundred quads, not thousands.
        Vector2 step = new Vector2(rect.width / Size, rect.height / Size);
        for (int y = 0; y < GridHeight; y++)
            for (int x = 0; x < GridWidth;)
            {
                byte cell = shaded[y * GridWidth + x];
                int start = x++;
                while (x < GridWidth && shaded[y * GridWidth + x] == cell) x++;
                if (cell == Empty) continue;
                Vector2 center = new Vector2(rect.xMin + ((start + x) * .5f - SideMargin) * step.x,
                    rect.yMin + (y - DropRows + .5f) * step.y);
                FloorAmbientVfx.Quad(mesh, center, new Vector2((x - start) * step.x, step.y),
                    cell == ToneLight ? light : cell == ToneShade ? shade : cell == ToneOutline ? outline : cell == ToneShine ? shine : body);
            }
    }

    public static float Hash(int a, int b)
    {
        float v = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.547f;
        return v - Mathf.Floor(v);
    }
}
