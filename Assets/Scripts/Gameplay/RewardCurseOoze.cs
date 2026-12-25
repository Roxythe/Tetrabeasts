using UnityEngine;
using UnityEngine.UI;
using static RewardPixelCanvas;

// Debuff counterpart to the buff sparkles: pixel-art cursed slime seeps over the
// icon frame, swells and drips off the bottom. Rare and above also drop skulls.
public static class RewardCurseOoze
{
    const int Columns = Size;
    static readonly string[] SmallDrop = { ".#.", ".#.", "###", "###" };
    static readonly string[] LargeDrop = { "..#..", "..#..", ".###.", "#####", "#####", ".###." };
    static readonly string[] Skull =
    {
        ".ooooo.",
        "ooooooo",
        "oxxoxxo",
        "oxxoxxo",
        "oooxooo",
        ".sosos.",
    };

    // seep is 0..1: how far the slime has spread since the icon was highlighted.
    public static void Draw(VertexHelper mesh, Rect rect, Color color, float time, float seep,
        RunModRarity rarity, int particleCount, float cyclesPerSecond, float travel)
    {
        if (seep <= 0f || rect.width <= 0f || rect.height <= 0f) return;
        Clear();
        PaintFrameSlime(time, seep, rarity);

        float cellHeight = rect.height / Columns;
        int drips = Mathf.Clamp(Mathf.RoundToInt(particleCount * .35f), 2, 8);
        int skulls = Mathf.Clamp((int)rarity - 1, 0, 3);
        float slot = Columns / (float)drips;
        for (int i = 0; i < drips; i++)
        {
            float phase = time * cyclesPerSecond * .4f + i * .618f;
            int cycle = Mathf.FloorToInt(phase);
            // Spread the skulls over the row, and give a different drip the skull each cycle.
            bool skull = (i * skulls + cycle) % drips < skulls;
            bool large = rarity >= RunModRarity.Rare && Hash(i, cycle + 31) > .45f;
            int column = Mathf.RoundToInt(Mathf.Clamp((i + .2f + .6f * Hash(i, cycle)) * slot, 4, Columns - 5));
            PaintDrip(column, phase - cycle, seep, skull ? Skull : large ? LargeDrop : SmallDrop, travel / cellHeight, i);
        }
        Emit(mesh, rect, color);
    }

    static void PaintFrameSlime(float time, float seep, RunModRarity rarity)
    {
        float amount = .75f + (int)rarity * .12f;
        for (int x = 0; x < Columns; x++)
        {
            float wave = Mathf.Sin(x * .55f + time * .7f) * .8f + Mathf.Sin(x * .23f - time * .45f + 2f) * .9f;
            int bottom = Mathf.RoundToInt((1.6f + wave) * amount * seep);
            for (int y = 0; y < bottom; y++) Set(x, 1 - y, ToneAuto);

            wave = Mathf.Sin(x * .47f - time * .5f + 1f) * .9f + Mathf.Sin(x * .19f + time * .35f) * .8f;
            int top = Mathf.RoundToInt((1.9f + wave) * amount * seep);
            for (int y = 0; y < top; y++) Set(x, Columns - 1 - y, ToneAuto);
        }
        // Slow runs down both sides, kept near the frame so the icon art stays readable.
        for (int i = 0; i < 4; i++)
        {
            int inset = i < 2 ? 1 : 5;
            int x = i % 2 == 0 ? inset : Columns - 1 - inset;
            float reach = (i < 2 ? 11f : 5f) + Mathf.Sin(time * (.5f + i * .13f) + i * 1.9f) * (i < 2 ? 4f : 2f);
            int length = Mathf.RoundToInt(reach * amount * seep);
            for (int y = 0; y < length; y++)
            {
                Set(x, Columns - 1 - y, ToneAuto);
                if (y < length * .4f || y >= length - 3) Set(x + (i % 2 == 0 ? 1 : -1), Columns - 1 - y, ToneAuto);
            }
        }
    }

    static void PaintDrip(int column, float t, float seep, string[] drop, float travelCells, int seed)
    {
        const float detach = .58f, land = .93f;
        float hang = 3.5f + Hash(seed, 7) * 2.5f;
        // The drop's lowest pixel must stay inside the grid (and so inside the card).
        float fall = Mathf.Clamp(travelCells, 4f, DropRows - 2 - hang);

        float stretch = t < detach ? Mathf.SmoothStep(0, 1, t / detach) : 1f - Mathf.Clamp01((t - detach) / .2f);
        int length = Mathf.RoundToInt(hang * stretch * seep);
        for (int d = 0; d < length; d++)
        {
            // Wide at the frame, thin neck, rounded bulb at the tip.
            bool wide = d < length * .35f || d >= length - 2;
            for (int x = wide ? -1 : 0; x <= (wide ? 1 : 0); x++) Set(column + x, -1 - d, ToneAuto);
        }
        if (t < detach || seep < 1f) return;

        float drop01 = (t - detach) / (land - detach);
        int lowest = -Mathf.RoundToInt(hang + fall * Mathf.Min(1f, drop01 * drop01));
        if (drop01 < 1f)
        {
            Stamp(drop, column - drop[0].Length / 2, lowest);
            return;
        }
        // Splat: a few pixels hop outward before the next drip starts.
        float burst = Mathf.Clamp01((t - land) / (1f - land));
        int spread = 1 + Mathf.RoundToInt(burst * 3f);
        int hop = Mathf.RoundToInt(Mathf.Sin(burst * Mathf.PI) * 2f);
        Set(column - spread, lowest + hop, ToneAuto);
        Set(column + spread, lowest + hop, ToneAuto);
        if (burst < .25f) Set(column, lowest, ToneAuto);
    }
}
