using UnityEngine;
using UnityEngine.UI;
using static RewardPixelCanvas;

// Buff counterpart to the cursed slime: a pixel-art royal trim that covers the whole
// icon border. A twisted cord runs around it between corner plates while a shine
// sweeps across. Rare and above are crowned, and Epic and above get side studs.
public static class RewardRoyalTrim
{
    const int Side = Size - 1;
    const int Around = Side * 4;
    const int CordWidth = 3;
    const int CordStripe = 5;
    // Drawn for the top-left corner and mirrored into the others.
    static readonly string[] CornerPlate =
    {
        ".ooooo...",
        "ooooooooo",
        "oosssssds",
        "oosxxxsd.",
        "oosxoxsd.",
        "oosxxxsd.",
        "oosssssd.",
        ".osddddd.",
        ".os......",
    };
    static readonly string[] Stud =
    {
        ".ooo.",
        "oossd",
        "osxsd",
        "ossdd",
        ".ddd.",
    };
    static readonly string[] SmallCrown =
    {
        "o..o..o",
        "oo.o.oo",
        "ooooooo",
        "sxsxsxs",
        "ddddddd",
    };
    static readonly string[] Crown =
    {
        "o...o...o",
        "oo.ooo.oo",
        "ooooooooo",
        "osssssssd",
        "sxssxssxd",
        "ddddddddd",
    };
    static readonly string[] GrandCrown =
    {
        "......o......",
        "o....ooo....o",
        "oo..ooooo..oo",
        "ooo.ooooo.ooo",
        "ooooooooooooo",
        "ossssxxxssssd",
        "osxssxoxssxsd",
        "ossssxxxssssd",
        "ddddddddddddd",
    };

    // forge is 0..1: how far the trim has built up since the icon was highlighted.
    public static void Draw(VertexHelper mesh, Rect rect, Color color, float time, float forge,
        RunModRarity rarity, int particleCount, float cyclesPerSecond, float travel)
    {
        if (forge <= 0f || rect.width <= 0f || rect.height <= 0f) return;
        Clear();
        float rise = Mathf.Clamp(travel / (rect.height / Size), 6f, RiseRows - 2);
        int motes = Mathf.Clamp(Mathf.RoundToInt(particleCount * .35f), 2, 10);
        for (int i = 0; i < motes; i++) PaintMote(i, motes, time * cyclesPerSecond * .45f + i * .618f, rise, forge);

        PaintCrown(time, forge, rarity);
        PaintCord(Mathf.FloorToInt(time * (5f + cyclesPerSecond * 4f)), forge);
        if (rarity >= RunModRarity.Epic && forge > .9f)
        {
            Stamp(Stud, -1, Side / 2 - 2);
            Stamp(Stud, Side - 3, Side / 2 - 2);
            Stamp(Stud, Side / 2 - 2, -1);
        }
        for (int corner = 0; corner < 4; corner++) PaintCorner(corner);

        // A diagonal shine crosses the whole trim every couple of seconds.
        const float pass = Size * 2f + 24f;
        Shine(Mathf.Repeat(time * 85f, pass + 85f) - 12f, 4f);
        Emit(mesh, rect, color);
    }

    // The cord grows out of the corners and meets in the middle of each side.
    static void PaintCord(int shift, float forge)
    {
        for (int along = 0; along < Around; along++)
        {
            int step = along % Side;
            if (Mathf.Min(step, Side - step) > forge * Side * .5f) continue;
            for (int inward = 0; inward < CordWidth; inward++)
            {
                int x, y;
                switch (along / Side)
                {
                    case 0: x = step; y = Side - inward; break;
                    case 1: x = Side - inward; y = Side - step; break;
                    case 2: x = Side - step; y = inward; break;
                    default: x = inward; y = step; break;
                }
                int stripe = ((along + inward - shift) % CordStripe + CordStripe) % CordStripe;
                Set(x, y, stripe == 0 ? ToneOutline : stripe == 1 ? ToneShade : stripe == 3 ? ToneLight : ToneBody);
            }
        }
    }

    static void PaintCorner(int corner)
    {
        bool right = corner % 2 == 1, low = corner >= 2;
        for (int row = 0; row < CornerPlate.Length; row++)
            for (int column = 0; column < CornerPlate[row].Length; column++)
            {
                char c = CornerPlate[row][column];
                if (c == '.') continue;
                int x = column - 1, y = Size - row;
                Set(right ? Side - x : x, low ? Side - y : y, Tone(c));
            }
    }

    static void PaintCrown(float time, float forge, RunModRarity rarity)
    {
        if (rarity < RunModRarity.Rare || forge < .6f) return;
        string[] crown = rarity == RunModRarity.Rare ? SmallCrown : rarity == RunModRarity.Epic ? Crown : GrandCrown;
        // Rises from behind the cord (clipped so it never crosses the icon art), then floats with a slow bob.
        float up = Mathf.SmoothStep(0f, 1f, (forge - .6f) / .4f);
        int bottom = Size - Mathf.RoundToInt((1f - up) * crown.Length) + (forge < 1f ? 0 : Mathf.RoundToInt(.5f + .5f * Mathf.Sin(time * 2.6f)));
        Stamp(crown, Side / 2 - crown[0].Length / 2, bottom, Side);
    }

    static void PaintMote(int index, int count, float phase, float rise, float forge)
    {
        int cycle = Mathf.FloorToInt(phase);
        float t = phase - cycle;
        if (t > .9f || forge < 1f) return;
        int x = Mathf.RoundToInt((index + Hash(index, cycle)) * Size / count + Mathf.Sin(t * 6f + index * 2f) * 2f);
        int y = Size + Mathf.RoundToInt(t * rise);
        Set(x, y, t < .5f ? ToneLight : t < .75f ? ToneBody : ToneShade);
        if (t < .55f) Set(x, y + 1, ToneLight);
    }
}
