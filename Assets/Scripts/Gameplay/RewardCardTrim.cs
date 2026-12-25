using UnityEngine;
using UnityEngine.UI;

// The animated border around a whole reward card, matching the reward icon effects:
// a twisted royal rope framing the buff part and cursed slime dripping around the debuff
// part below it. Both are complete frames of the same width, stacked without overlapping.
// Static because UI meshes build on the main thread.
public static class RewardCardTrim
{
    // Steps per second at normal speed. Everything moves in whole cells on these steps.
    public const float StepsPerSecond = 24f;
    // How far corner plates and outlines may reach past the card, and into it.
    const int Margin = 3, Band = 18;
    const int RopeRepeat = 9;

    const byte Empty = 0, Outline = 1, Shade = 2, Body = 3, Light = 4, Shine = 5, Vivid = 6;
    const int Tones = 7;
    static byte[] cells = new byte[0];
    static readonly Color[] palette = new Color[Tones * 2];
    static int width, height, below, gridWidth, gridHeight, depth;

    // The rope frame ends at splitRow and everything below it is slime in the lower color.
    // 0 makes the whole card a buff, rows makes it all a debuff. headerRow is the center
    // of the rope strip under the card's header, or negative for none. rope and slime are
    // 0..1: how far each has built up since the card was highlighted.
    public static void Draw(VertexHelper mesh, Rect rect, int columns, int rows, int barDepth,
        int splitRow, int headerRow, int dripRows, Color upper, Color lower, int step, float rope = 1f, float slime = 1f)
    {
        width = columns; height = rows; below = dripRows + 1; depth = barDepth;
        gridWidth = columns + Margin * 2; gridHeight = rows + below + Margin;
        if (cells.Length < gridWidth * gridHeight) cells = new byte[gridWidth * gridHeight];
        System.Array.Clear(cells, 0, gridWidth * gridHeight);
        float time = step / StepsPerSecond;

        PaintBacking(splitRow);
        if (splitRow > 0) PaintSlime(splitRow, dripRows, time);
        if (splitRow < rows)
        {
            if (headerRow >= 0) PaintHeaderStrip(headerRow, step / 2);
            PaintRope(splitRow, step / 2);
            PaintPlates(splitRow);
            PaintShine(splitRow, time);
        }
        if (rope < 1f || slime < 1f) HideUnbuilt(splitRow, dripRows, rope, slime);
        FillPalette(0, upper); FillPalette(Tones, lower);
        Emit(mesh, rect, splitRow, headerRow);
    }

    // (0, 0) is the card's bottom-left cell; negative y hangs below it.
    static void Set(int x, int y, byte tone)
    {
        x += Margin; y += below;
        if (x >= 0 && x < gridWidth && y >= 0 && y < gridHeight) cells[y * gridWidth + x] = tone;
    }

    // Clears what hasn't built up yet, so the still frame shows there. Like the icon effects,
    // rope grows from the corners to the middle of each side, and slime swells out of the
    // edges while it runs down the sides.
    static void HideUnbuilt(int splitRow, int dripRows, float rope, float slime)
    {
        int plate = Mathf.Max(8, depth);
        int swell = Mathf.RoundToInt(slime * depth), run = Mathf.RoundToInt(slime * splitRow);
        for (int y = -below; y < height + Margin; y++)
            for (int x = -Margin; x < width + Margin; x++)
            {
                int fromSide = Mathf.Min(x, width - 1 - x);
                bool built;
                if (y < splitRow)
                {
                    int fromTop = splitRow - 1 - y;
                    built = y < 0 ? -y <= slime * dripRows :
                        y < swell || fromTop < swell || (fromSide < depth && fromTop < run);
                }
                else
                {
                    int fromEnd = Mathf.Min(y - splitRow, height - 1 - y);
                    bool corner = fromSide < plate && fromEnd < plate;
                    built = corner || (fromSide < depth ? fromEnd <= rope * (height - splitRow) * .5f : fromSide <= rope * width * .5f);
                }
                if (!built) Set(x, y, Empty);
            }
    }

    // Solid dark bar behind everything, so the still frame never shows through.
    static void PaintBacking(int splitRow)
    {
        for (int y = 0; y < height; y++)
        {
            bool wholeRow = y < depth || y >= height - depth || (y > splitRow - depth && y < splitRow + depth);
            for (int x = 0; x < width; x++)
            {
                if (!wholeRow && x == depth) x = Mathf.Max(x, width - depth);
                Set(x, y, Outline);
            }
        }
    }

    // A closed loop whose bottom bar is the divider when there is slime underneath.
    static void PaintRope(int bottom, int shift)
    {
        int loop = height - bottom;
        for (int inward = 1; inward < depth - 1; inward++)
        {
            for (int x = inward; x < width - inward; x++)
                Set(x, height - 1 - inward, RopeTone(x, inward, shift));
            for (int x = inward; x < width - inward; x++)
                Set(x, bottom + inward, RopeTone(width * 2 + loop - 1 - x, inward, shift));
            for (int y = bottom + inward + 1; y < height - 1 - inward; y++)
            {
                Set(width - 1 - inward, y, RopeTone(width + height - 1 - y, inward, shift));
                Set(inward, y, RopeTone(width * 2 + loop + y - bottom, inward, shift));
            }
        }
    }

    // A slimmer rope between the header and the buff, tucked in behind the side ropes.
    static void PaintHeaderStrip(int center, int shift)
    {
        int thick = Mathf.Max(3, depth - 2), top = center + thick / 2;
        for (int row = 0; row < thick; row++)
            for (int x = depth; x < width - depth; x++)
                Set(x, top - row, row == 0 || row == thick - 1 ? Outline : RopeTone(x, row, shift));
    }

    static byte RopeTone(int along, int inward, int shift)
    {
        int strand = ((along + inward - shift) % RopeRepeat + RopeRepeat) % RopeRepeat;
        return strand == 0 ? Outline : strand < 3 ? Shade : strand < 5 || strand == 8 ? Body : Light;
    }

    static void PaintPlates(int bottom)
    {
        // Exactly as wide as the bar, so the slime sides below carry on at the same width.
        int size = Mathf.Max(8, depth);
        PaintPlate(0, bottom, size);
        PaintPlate(width - size, bottom, size);
        PaintPlate(0, height - size, size);
        PaintPlate(width - size, height - size, size);
    }

    // A bevelled square with a gem in the middle and its own dark outline.
    static void PaintPlate(int left, int bottom, int size)
    {
        for (int y = -1; y <= size; y++)
            for (int x = -1; x <= size; x++)
            {
                int ring = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                bool corner = (x <= 0 || x >= size - 1) && (y <= 0 || y >= size - 1);
                if (corner && ring < 0) continue;
                bool lit = x + size - 1 - y < size - 1 || (x == 0 || y == size - 1);
                byte tone = corner || ring < 0 || ring == 2 ? Outline
                    : ring == 0 ? (lit ? Light : Shade)
                    : ring == 1 ? Body
                    : x == 3 && y == size - 4 ? Shine : Vivid;
                Set(left + x, bottom + y, tone);
            }
    }

    // A diagonal glint crosses the rope from the top left every few seconds.
    static void PaintShine(int fromRow, float time)
    {
        float distance = Mathf.Repeat(time * 260f, 680f) - 20f;
        for (int y = fromRow; y < height; y++)
            for (int offset = -4; offset <= 4; offset++)
            {
                int x = Mathf.RoundToInt(distance) - (height - 1 - y) + offset;
                if (x < 0 || x >= width) continue;
                int i = (y + below) * gridWidth + x + Margin;
                if (cells[i] > Outline) cells[i] = cells[i] == Shade ? Light : Shine;
            }
    }

    // A full frame of its own. Under a rope its top bar starts right below the rope.
    static void PaintSlime(int topRow, int dripRows, float time)
    {
        // Same bar as the rope: one outline cell on each side of it.
        int full = depth - 2;
        int top = Mathf.Min(topRow, height - 1) - 1;
        for (int y = 1; y <= top; y++)
        {
            SlimeRow(y, 0f, false);
            SlimeRow(y, 2f, true);
        }
        for (int x = 1; x < width - 1; x++)
        {
            int thick = Wave(x * .15f + time * 2f, x * .33f - time * 1.3f);
            for (int i = 0; i < thick; i++) Set(x, i + 1, Ooze(i, thick));
            thick = Wave(x * .17f - time * 1.6f, x * .31f + time * 1.2f);
            for (int i = 0; i < thick; i++) Set(x, top - i, i == 0 ? Light : i == thick - 1 ? Shade : Body);
        }
        if (topRow < height) PaintSeep(top - full, time);

        // Bubbles sink down the sides.
        int run = top + 1 - depth * 2;
        for (int i = 0; i < 7 && run > 0; i++)
        {
            int y = depth + run - 1 - Mathf.FloorToInt(Mathf.Repeat(time * 13f + i * run / 7f, run));
            int x = i % 2 == 0 ? width - 5 : 3;
            Set(x, y, Shine); Set(x + 1, y, Vivid); Set(x, y - 1, Vivid);
        }

        int drips = Mathf.Max(3, width / 15);
        for (int i = 0; i < drips; i++) PaintDrip(i, drips, dripRows, time);

        int Wave(float a, float b) => Mathf.Clamp(Mathf.RoundToInt(full - .7f + .8f * Mathf.Sin(a) + .7f * Mathf.Sin(b)), 2, full);

        void SlimeRow(int y, float offset, bool right)
        {
            int thick = Wave(y * .16f + time * 2.4f + offset, y * .37f + time * 1.5f);
            for (int i = 0; i < thick; i++)
            {
                // Lit from the left on both sides of the card.
                byte tone = i == 0 ? (right ? Shade : Light) : i == thick - 1 ? (right ? Light : Shade) : Body;
                Set(right ? width - 2 - i : i + 1, y, tone);
            }
        }
    }

    // Short drips off the top bar's inner edge. They swell and pull back without letting go,
    // so they stay clear of the debuff's title.
    static void PaintSeep(int below, float time)
    {
        int first = depth + 4, count = Mathf.Max(3, width / 16);
        for (int index = 0; index < count; index++)
        {
            float swell = .5f + .5f * Mathf.Sin(time * 1.4f + RewardPixelCanvas.Hash(index, 6) * 6.283f);
            int length = Mathf.RoundToInt(Mathf.Lerp(0f, Mathf.Lerp(1f, 3f, RewardPixelCanvas.Hash(index, 7)), swell));
            int left = first + Mathf.RoundToInt((index + .2f + .6f * RewardPixelCanvas.Hash(index, 8)) * (width - first * 2) / count);
            // Starts inside the bar so it never detaches from the wavy edge.
            for (int i = -2; i < length; i++)
            {
                bool tip = i == length - 1;
                Set(left, below - i, tip || i < 0 ? Body : Light);
                Set(left + 1, below - i, tip ? Shade : Body);
            }
        }
    }

    static byte Ooze(int fromBottom, int thick) => fromBottom == thick - 1 ? Light : fromBottom == 0 ? Shade : Body;

    // Swells out of the bottom edge, lets go of a drop, then pulls back.
    static void PaintDrip(int index, int count, int dripRows, float time)
    {
        const float letGo = .75f;
        float phase = Mathf.Repeat(time * .35f + RewardPixelCanvas.Hash(index, 1), 1f);
        float reach = Mathf.Lerp(.3f, .6f, RewardPixelCanvas.Hash(index, 2)) * dripRows;
        int center = Mathf.RoundToInt((index + .2f + .6f * RewardPixelCanvas.Hash(index, 3)) * width / count);
        int half = RewardPixelCanvas.Hash(index, 4) < .5f ? 1 : 2;
        float grown = phase < letGo ? Mathf.Min(1f, phase / .7f) : 1f - (phase - letGo) / (1f - letGo);
        int length = Mathf.RoundToInt(reach * grown);
        for (int down = 0; down <= length; down++)
        {
            // A round tip below a thinner neck.
            int wide = length > 4 && down < length - 2 ? half - 1 : down == length ? half - 1 : half;
            for (int x = -wide; x <= wide; x++)
                Set(center + x, -down, wide > 0 && x == -wide ? Light : wide > 0 && x == wide ? Shade : Body);
        }
        if (phase < letGo) return;
        float fall = (phase - letGo) / (1f - letGo);
        int drop = Mathf.RoundToInt(Mathf.Lerp(reach, dripRows - 1, fall * fall));
        Set(center, -drop, Light); Set(center + 1, -drop, Body);
        Set(center, -drop + 1, Light); Set(center + 1, -drop + 1, Body);
    }

    static void FillPalette(int start, Color rarity)
    {
        Color.RGBToHSV(rarity, out float hue, out float saturation, out _);
        Color light = Color.Lerp(Color.HSVToRGB(hue, saturation * .7f, 1f), Color.white, .1f);
        Color vivid = Color.HSVToRGB(hue, saturation < .05f ? saturation : Mathf.Lerp(saturation, 1f, .45f), 1f);
        Put(Outline, Color.Lerp(rarity, Color.black, .88f));
        Put(Shade, Color.Lerp(rarity, Color.black, .55f));
        Put(Body, Color.Lerp(rarity, Color.black, .26f));
        Put(Light, light);
        Put(Shine, Color.Lerp(light, Color.white, .7f));
        Put(Vivid, vivid);
        void Put(int tone, Color tint) { tint.a = rarity.a; palette[start + tone] = tint; }
    }

    static bool Raised(int x, int y) =>
        x >= 0 && x < gridWidth && y >= 0 && y < gridHeight && cells[y * gridWidth + x] > Outline;

    static byte Resolve(int x, int y)
    {
        byte cell = cells[y * gridWidth + x];
        return cell == Empty && (Raised(x - 1, y) || Raised(x + 1, y) || Raised(x, y - 1) || Raised(x, y + 1)) ? Outline : cell;
    }

    static void Emit(VertexHelper mesh, Rect rect, int splitRow, int headerRow)
    {
        Vector2 step = new Vector2(rect.width / width, rect.height / height);
        for (int y = 0; y < gridHeight; y++)
        {
            int section = y - below < splitRow ? Tones : 0;
            // Away from the corners and dividers only the two sides hold anything.
            int row = y - below;
            bool sidesOnly = row >= Band && row < height - Band && gridWidth > Band * 2 &&
                Mathf.Abs(row - splitRow) > Band && (headerRow < 0 || Mathf.Abs(row - headerRow) > depth);
            if (sidesOnly) { EmitRow(y, 0, Band, section); EmitRow(y, gridWidth - Band, gridWidth, section); }
            else EmitRow(y, 0, gridWidth, section);
        }

        // Merges neighbouring cells of one color into a single quad.
        void EmitRow(int y, int from, int to, int section)
        {
            int start = from;
            byte current = Empty;
            for (int x = from; x <= to; x++)
            {
                byte next = x == to ? Empty : Resolve(x, y);
                if (next == current && x < to) continue;
                if (current != Empty)
                    FloorAmbientVfx.Quad(mesh, new Vector2(rect.xMin + ((start + x) * .5f - Margin) * step.x, rect.yMin + (y - below + .5f) * step.y),
                        new Vector2((x - start) * step.x, step.y), palette[section + current]);
                current = next; start = x;
            }
        }
    }
}
