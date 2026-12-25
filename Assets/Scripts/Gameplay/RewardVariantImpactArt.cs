using UnityEngine;
using UnityEngine.UI;

// Weight for the reward variants, layered around the original drawings:
// timing, camera kick, background dim and extra light. Each style hits differently:
//   Rune Gate   implodes: time drags as the light drains into the gate, then a pillar slams through it.
//   Fireworks   goes supernova: the card swirls down to a point, blows, and throws out a chain of shells.
//   Twin Slash  snaps: the second cut drags through a blackout, then the card shatters at full speed.
// `live` (real seconds) keeps the shake and sparks at full speed through every slowdown or hold,
// so it reads as weight and not as a dropped frame. The whole screen must never stop at once.
// Positions are relative to the card's slot. Tier runs 0 to 4.
public static class RewardVariantImpactArt
{
    public struct Kick
    {
        public Vector2 offset;
        public float zoom, turn; // added scale, degrees
    }

    const float GateHit = .95f, Condense = .74f, Launch = .95f, Peel = .12f, CutOne = .27f, CutTwo = .59f, Shatter = .685f;
    static readonly Vector2 GateCenter = new Vector2(0, 48);
    static readonly Vector2 BurstCenter = new Vector2(0, 110);
    public static readonly Vector2 MarathonCard = new Vector2(330, 522);
    const float RiseScale = 1.13f; // the card at the top of its rise
    const float TileSize = 37;
    static readonly Color Ink = new Color(.012f, .006f, .03f);

    static float Power(int tier) => tier * .25f;

    // ---- Timing: maps real seconds onto the variant's own clock ----

    // The build stretches up to `lead`. `drag` seconds of slow motion are then spent just before `snap`.
    static void Timing(RewardVariantPreview.Style style, int tier, out float lead, out float stretch, out float snap, out float drag)
    {
        float p = Power(tier);
        if (style == RewardVariantPreview.Style.RuneGate)
        {
            lead = .6f; stretch = 1 + .5f * p;      // rarer gates pull for longer
            snap = GateHit; drag = .05f + .23f * p;
        }
        else if (style == RewardVariantPreview.Style.TwinSlash)
        {
            lead = .1f; stretch = 1 + 3 * p;        // a breath before the first cut
            snap = Shatter; drag = .03f + .15f * p;
        }
        else
        {
            lead = Condense; stretch = 1 + .15f * p;
            snap = Launch; drag = .25f + .35f * p;  // rarer cards take longer to fall in
        }
    }

    public static float Clock(RewardVariantPreview.Style style, int tier, float time)
    {
        Timing(style, tier, out float lead, out float stretch, out float snap, out float drag);
        if (time < lead * stretch) return time / stretch;
        time -= lead * (stretch - 1);
        // The collapse gets its extra time spread evenly, and runs straight into the blast.
        if (style == RewardVariantPreview.Style.Fireworks)
            return time < snap + drag ? lead + (time - lead) * (snap - lead) / (snap - lead + drag) : time - drag;
        float start = snap - drag;
        if (time <= start) return time;
        if (time >= snap + drag) return time - drag;
        // Eases down to a quarter speed and back up, meeting the hit at full speed.
        float u = (time - start) / (2 * drag);
        return start + drag * u * (2 + u * (2 * u - 3));
    }

    // Real seconds from the start to the moment everything lands.
    public static float HitSeconds(RewardVariantPreview.Style style, int tier)
    {
        Timing(style, tier, out float lead, out float stretch, out float snap, out float drag);
        return lead * (stretch - 1) + snap + drag;
    }

    public static float ExtraSeconds(RewardVariantPreview.Style style, int tier)
    {
        Timing(style, tier, out float lead, out float stretch, out _, out float drag);
        return lead * (stretch - 1) + drag;
    }

    // How far the fireworks card has fallen in on itself, 0 to 1. The blast is at 1.
    static float Collapse(float t) => Mathf.Clamp01((t - Condense) / (Launch - Condense));

    // Size of the original fireworks drawing, card included. It hides while its pieces swirl in,
    // then bursts out of a point.
    public static float BurstScale(float t)
    {
        if (t < Launch) return Collapse(t) < Peel ? 1 : 0;
        return .12f + .88f * Ease(Mathf.Clamp01((t - Launch) / .1f));
    }

    // ---- Camera ----

    public static Kick Camera(RewardVariantPreview.Style style, int tier, float t, float live)
    {
        float p = Power(tier);
        var kick = new Kick();
        if (style == RewardVariantPreview.Style.RuneGate)
        {
            // Drawn in toward the gate, then dropped: slow, heavy and vertical.
            float pull = Mathf.SmoothStep(0, 1, (t - .3f) / .6f);
            float age = t - GateHit;
            if (age < 0)
            {
                kick.zoom = .06f * p * pull;
                kick.offset = new Vector2(Mathf.Sin(live * 88), Mathf.Cos(live * 71)) * ((1 + 8 * p) * pull * pull);
                return kick;
            }
            float slam = Mathf.Exp(-5.5f * age);
            kick.zoom = (.015f + .10f * p) * slam;
            kick.offset = new Vector2(Mathf.Sin(age * 61) * .25f, -Mathf.Cos(age * 40)) * ((5 + 27 * p) * slam);
        }
        else if (style == RewardVariantPreview.Style.Fireworks)
        {
            // Drawn in with the collapse, then every shell gives the panel its own thump.
            float fall = Collapse(t);
            if (fall < 1)
            {
                kick.zoom = .09f * p * fall * fall;
                kick.offset = new Vector2(Mathf.Sin(live * 93), Mathf.Cos(live * 77)) * ((1 + 9 * p) * fall * fall * fall);
                return kick;
            }
            for (int i = 0; i <= Shells(tier); i++)
            {
                float age = t - (i == 0 ? Launch : ShellTime(i - 1));
                if (age < 0) continue;
                float thump = (i == 0 ? 1 : .55f) * Mathf.Exp(-9 * age);
                float angle = i * 2.4f + 1.2f;
                kick.offset += Direction(angle) * (Mathf.Cos(age * 58) * (4 + 15 * p) * thump);
                kick.zoom -= (.01f + .035f * p) * thump;
                kick.turn += Mathf.Sin(age * 44 + i) * p * .8f * thump;
            }
        }
        else
        {
            // Sharp shoves along each blade, then one hard punch in.
            for (int side = 0; side < 2; side++)
            {
                float age = t - (side == 0 ? CutOne : CutTwo);
                if (age < 0) continue;
                float shove = Mathf.Exp(-15 * age);
                kick.offset += CutDirection(side) * (Mathf.Cos(age * 30) * (6 + 24 * p) * shove);
                kick.turn += (side == 0 ? -1 : 1) * 1.3f * p * shove;
            }
            float after = t - Shatter;
            if (after < 0)
            {
                // Strain against the blade, building until it gives.
                float strain = Tension(t);
                kick.offset += new Vector2(Mathf.Sin(live * 97), Mathf.Cos(live * 79)) * ((1 + 8 * p) * strain);
                kick.zoom = .035f * p * strain;
                return kick;
            }
            float punch = Mathf.Exp(-7 * after);
            kick.zoom = (.02f + .09f * p) * punch;
            kick.offset += new Vector2(Mathf.Cos(after * 97), Mathf.Sin(after * 83)) * ((3 + 16 * p) * punch);
        }
        return kick;
    }

    // Rises through the second cut and lets go at the shatter.
    static float Tension(float t) => Mathf.SmoothStep(0, 1, (t - .52f) / (Shatter - .52f));

    // How dark the panel behind the cards gets.
    public static float Dim(RewardVariantPreview.Style style, int tier, float t)
    {
        float p = Power(tier);
        if (style == RewardVariantPreview.Style.RuneGate)
        {
            float gather = Mathf.SmoothStep(0, 1, t / .9f);
            return (.12f + .72f * p) * gather * (1 - Mathf.SmoothStep(0, 1, (t - 1.3f) / .7f));
        }
        if (style == RewardVariantPreview.Style.Fireworks)
            return (.10f + .55f * p + .25f * p * (t < Launch ? Collapse(t) : Mathf.Exp(-9 * (t - Launch)))) * Mathf.SmoothStep(0, 1, t / .7f) * (1 - Mathf.SmoothStep(0, 1, (t - 1.5f) / .6f));
        float hush = (.10f + .45f * p) * Mathf.SmoothStep(0, 1, t / .15f) * (1 - Mathf.SmoothStep(0, 1, (t - 1.1f) / .7f));
        float blackout = (.25f + .68f * p) * Tension(t) * Mathf.Exp(-9 * Mathf.Max(0, t - Shatter));
        return Mathf.Max(hush, blackout);
    }

    public static void Backdrop(VertexHelper mesh, float alpha)
    {
        if (alpha > .004f) Quad(mesh, -2600, -1600, 5200, 3200, Alpha(Ink, alpha));
    }

    // ---- Light behind the card ----

    public static void Back(VertexHelper mesh, RewardVariantPreview.Style style, int tier, float t, float live, Color upper, Color lower)
    {
        if (style == RewardVariantPreview.Style.RuneGate) GateBack(mesh, tier, t, live, upper, lower);
        else if (style == RewardVariantPreview.Style.Fireworks) ShellsBack(mesh, tier, t, live, upper, lower);
        else CutsBack(mesh, tier, t, upper, lower);
    }

    public static void Front(VertexHelper mesh, RewardVariantPreview.Style style, int tier, float t, float live, Color upper, Color lower, Vector2 card)
    {
        if (style == RewardVariantPreview.Style.RuneGate) GateFront(mesh, tier, t, live, upper, lower);
        else if (style == RewardVariantPreview.Style.Fireworks) ShellsFront(mesh, tier, t, live, upper, lower, card);
        else CutsFront(mesh, tier, t, live, upper, lower);
    }

    static void GateBack(VertexHelper mesh, int tier, float t, float live, Color upper, Color lower)
    {
        float p = Power(tier);
        // Long streaks fall into the gate, faster and faster.
        int streaks = 16 + 18 * tier;
        for (int i = 0; i < streaks; i++)
        {
            float start = .12f + .52f * Noise(i + 2);
            float u = (t - start) / (GateHit - .02f - start);
            if (u <= 0 || u >= 1) continue;
            Vector2 d = Direction(i * 2.39996f);
            float far = 330 + (300 + 260 * p) * Noise(i + 60);
            float head = far * (1 - u * u * u), tail = Mathf.Min(far, head + 40 + 260 * u * u);
            Color tint = d.y > 0 ? upper : lower;
            Needle(mesh, GateCenter + d * head, GateCenter + d * tail, 5 + 5 * p, Alpha(tint, .85f * Mathf.Clamp01(u * 5)), Alpha(tint, 0));
        }

        float age = t - GateHit;
        if (age < 0)
        {
            // A second set runs on real time, so light keeps pouring in while the gate drags.
            float pour = Mathf.SmoothStep(0, 1, (t - .55f) / .25f);
            for (int i = 0; i < 10 + 9 * tier && pour > 0; i++)
            {
                float u = Mathf.Repeat(live * (1.5f + Noise(i + 11)) + Noise(i + 80), 1);
                Vector2 d = Direction(i * 2.39996f + 1.1f);
                float head = (240 + 330 * p + 120 * Noise(i)) * (1 - u * u);
                Color tint = d.y > 0 ? upper : lower;
                Needle(mesh, GateCenter + d * head, GateCenter + d * (head + 50 + 130 * u), 4 + 5 * p, Alpha(Color.Lerp(tint, Color.white, .4f), pour * Mathf.Sin(u * Mathf.PI)), Alpha(tint, 0));
            }
            return;
        }
        // The pillar runs the full height of the screen.
        float slam = Mathf.Exp(-3.6f * age);
        float width = (50 + 210 * p) * (.35f + .65f * Mathf.Exp(-6 * age));
        Pillar(mesh, GateCenter.x, width, Alpha(upper, (.5f + .4f * p) * slam), Alpha(lower, (.5f + .4f * p) * slam));
        // Shockwaves lie flat, as if rolling out across the ground.
        for (int i = 0; i < 1 + (tier + 1) / 2; i++)
            Ring(mesh, new Vector2(0, -190), (age - i * .11f) / (.6f + .1f * p), 380 + 520 * p, .27f, 44 - 8 * i, i % 2 == 0 ? lower : upper, .9f);
    }

    static void GateFront(VertexHelper mesh, int tier, float t, float live, Color upper, Color lower)
    {
        float p = Power(tier);
        // The gate swallows its own light just before the hit.
        float swallow = Mathf.SmoothStep(0, 1, (t - .74f) / .19f);
        float age = t - GateHit;
        if (age < 0)
        {
            if (swallow <= 0) return;
            // It gulps wide, then cinches down to a point right before the slam.
            float cinch = Mathf.SmoothStep(0, 1, (t - .86f) / (GateHit - .86f));
            float radius = (150 + 80 * p) * swallow * (1 - .82f * cinch) + Mathf.Sin(live * 46) * (2 + 5 * p) * swallow;
            if (radius < 2) return;
            Color dark = Alpha(Ink, .5f + .35f * p);
            Disc(mesh, GateCenter, Vector2.one * radius, dark, dark);
            Ring(mesh, GateCenter, 0, radius, 1, 20 + 20 * cinch, Color.Lerp(upper, Color.white, .5f), .9f * swallow, true);
            // Sparks whip around the rim and spiral in.
            int motes = 14 + 8 * tier;
            for (int i = 0; i < motes; i++)
            {
                float u = Mathf.Repeat(live * (1.3f + .8f * Noise(i + 5)) + Noise(i + 25), 1);
                float angle = i * 2.39996f - live * 9 - u * 2.5f;
                Vector2 at = GateCenter + Direction(angle) * (radius * (1.45f - 1.35f * u));
                Vector2 tail = GateCenter + Direction(angle + .5f) * (radius * (1.6f - 1.35f * u));
                Color tint = i % 2 == 0 ? upper : lower;
                float glow = Mathf.Sin(u * Mathf.PI) * swallow;
                Needle(mesh, at, tail, 9, Alpha(Color.Lerp(tint, Color.white, .5f), glow), Alpha(tint, 0));
            }
            Star(mesh, GateCenter, (10 + 26 * p) * (swallow + cinch) * (1 + .25f * Mathf.Sin(live * 60)), Color.Lerp(upper, lower, .5f), swallow);
            return;
        }
        float flash = Mathf.Exp(-9 * age);
        Color hot = Color.Lerp(upper, Color.white, .75f);
        Disc(mesh, GateCenter, Vector2.one * (190 + 330 * p + 420 * age), Alpha(hot, (.55f + .4f * p) * flash), Alpha(upper, 0));
        if (tier >= 3) Quad(mesh, -2600, -1600, 5200, 3200, Alpha(hot, (tier == 4 ? .42f : .2f) * Mathf.Exp(-15 * age)));
        // Debris thrown straight up the pillar.
        int count = 10 + 12 * tier;
        for (int i = 0; i < count; i++)
        {
            float u = (age - .14f * Noise(i)) / (.5f + .4f * Noise(i + 17));
            if (u <= 0 || u >= 1) continue;
            float x = (Noise(i + 33) - .5f) * (170 + 260 * p) * (.6f + .4f * u);
            float y = -230 + (420 + 380 * p) * (u * (2 - u)) * (.5f + .5f * Noise(i + 44));
            Color tint = i % 2 == 0 ? upper : lower;
            float size = (9 + i % 7) * (1 - u);
            Needle(mesh, new Vector2(x, y), new Vector2(x, y - 90 * (1 - u)), size * .8f, Alpha(tint, 1 - u), Alpha(tint, 0));
            Pixel(mesh, new Vector2(x, y), size, Alpha(Color.Lerp(tint, Color.white, .6f), 1 - u));
        }
    }

    public static int Shells(int tier) => 1 + tier;
    public static float ShellTime(int i) => Launch + .13f + .105f * i;
    static Vector2 ShellPoint(int i, int tier)
    {
        float side = i % 2 == 0 ? 1 : -1;
        return new Vector2(side * (185 + 62 * (i / 2 + tier * .5f)), 70 + 190 * Noise(i * 3 + 1) - 90 * (i % 3 == 2 ? 1 : 0));
    }

    // Everything in here only ever falls inward and speeds up, so there is no moment of rest before the blast.
    static void NovaBack(VertexHelper mesh, int tier, float u, float live, Color upper, Color lower)
    {
        if (u <= 0 || u >= 1) return;
        float p = Power(tier);
        float gather = Mathf.SmoothStep(0, 1, u / .2f), shrink = 1 - u * u * u;
        Color mix = Color.Lerp(upper, lower, .5f);
        Disc(mesh, BurstCenter, Vector2.one * ((300 + 260 * p) * (.25f + .75f * shrink)), Alpha(mix, (.35f + .3f * p) * gather), Alpha(mix, 0));

        // Spiral arms in the card's two colors wind tighter as they fall in.
        int arms = 2 + 2 * ((tier + 1) / 2);
        const int steps = 30;
        float reach = (270 + 210 * p) * shrink, spin = -(3 + 9 * u * u + live * 1.5f);
        for (int a = 0; a < arms; a++)
        {
            Color tint = a % 2 == 0 ? upper : lower;
            int n = mesh.currentVertCount;
            for (int i = 0; i <= steps; i++)
            {
                float v = i / (float)steps;
                float angle = a * Mathf.PI * 2 / arms + spin + (2.6f + 2 * u) * v;
                Vector2 d = Direction(angle);
                float half = (24 + 28 * p) * Mathf.Sin(Mathf.PI * Mathf.Sqrt(v)) * (.4f + .6f * shrink);
                float radius = 14 + reach * v;
                Color hot = Alpha(Color.Lerp(Color.Lerp(tint, Color.white, .65f), tint, v * 2), .85f * gather * (1 - v));
                mesh.AddVert(BurstCenter + d * Mathf.Max(0, radius - half), Alpha(tint, 0), Vector2.zero);
                mesh.AddVert(BurstCenter + d * radius, hot, Vector2.zero);
                mesh.AddVert(BurstCenter + d * (radius + half), Alpha(tint, 0), Vector2.zero);
                if (i == 0) continue;
                int k = n + i * 3;
                mesh.AddTriangle(k - 3, k - 2, k + 1); mesh.AddTriangle(k - 3, k + 1, k);
                mesh.AddTriangle(k - 2, k - 1, k + 2); mesh.AddTriangle(k - 2, k + 2, k + 1);
            }
        }

        // Loose light is dragged in from across the panel.
        for (int i = 0; i < 12 + 10 * tier; i++)
        {
            float start = .6f * Noise(i + 7), w = (u - start) / (.96f - start);
            if (w <= 0 || w >= 1) continue;
            float far = 340 + (240 + 320 * p) * Noise(i + 41), turn = i * 2.39996f - 1.5f * w * w;
            Vector2 head = BurstCenter + Direction(turn) * (far * (1 - w * w));
            Vector2 tail = BurstCenter + Direction(turn + .16f) * (far * (1 - w * w) + 40 + 120 * w);
            Color tint = i % 2 == 0 ? upper : lower;
            Needle(mesh, head, tail, 6 + 5 * p, Alpha(Color.Lerp(tint, Color.white, .5f), Mathf.Clamp01(w * 5)), Alpha(tint, 0));
        }
    }

    static void NovaFront(VertexHelper mesh, int tier, float u, float live, Color upper, Color lower, Vector2 card)
    {
        if (u <= 0 || u >= 1) return;
        float p = Power(tier);
        // The card face breaks into tiles. The rim lets go first and the rest follow it round the drain.
        Vector2 face = card * RiseScale;
        int columns = Mathf.Max(1, Mathf.RoundToInt(face.x / TileSize)), rows = Mathf.Max(1, Mathf.RoundToInt(face.y / TileSize));
        float cover = Mathf.Clamp01(u / (Peel * .85f));
        float width = face.x / columns, height = face.y / rows;
        for (int i = 0; i < columns * rows; i++)
        {
            var home = new Vector2((i % columns - (columns - 1) * .5f) * width, (i / columns - (rows - 1) * .5f) * height);
            float far = Mathf.Sqrt(home.x * home.x + home.y * home.y);
            float start = .7f * Peel + .2f * (1 - far / 340) + .05f * Noise(i + 3);
            float w = Mathf.Clamp01((u - start) / (.95f - start));
            if (w >= 1) continue;
            float drop = Mathf.Pow(w, 1.6f);
            float angle = Mathf.Atan2(home.y, home.x), turn = (3.2f + 2.4f * p) * drop;
            float radius = far * (1 - drop) + (3 + 3 * p) * cover * Mathf.Sin(live * 60 + i * 2.4f);
            Vector2 at = BurstCenter + Direction(angle - turn) * radius;
            Color tint = home.y > 0 ? upper : lower;
            Color shade = Color.Lerp(Color.Lerp(tint, Ink, .3f * Noise(i + 9)), Color.white, .12f + .2f * cover * Mathf.Sin(live * 26 - far * .03f) + .7f * drop);
            float size = 1 - .72f * w;
            if (w > .02f)
            {
                Vector2 tail = BurstCenter + Direction(angle - turn + .5f * w) * (radius + 50 * w);
                Needle(mesh, at, tail, width * .7f * size, Alpha(shade, .7f), Alpha(tint, 0));
            }
            // Slight overlap keeps the resting face solid.
            float x = (width + 1) * size, y = Mathf.Lerp(height + 1, width, w) * size;
            Quad(mesh, at.x - x * .5f, at.y - y * .5f, x, y, Alpha(shade, cover));
        }

        // The core swells as it feeds, then pinches to a point on its way into the blast.
        float feed = Mathf.SmoothStep(0, 1, (u - .12f) / .55f);
        if (feed <= 0) return;
        float pinch = Mathf.SmoothStep(0, 1, (u - .82f) / .18f);
        float core = (46 + 54 * p) * feed * (1 - .8f * pinch) * (1 + .1f * Mathf.Sin(live * 64));
        Color glow = Color.Lerp(upper, lower, .5f + .5f * Mathf.Sin(live * 21));
        Disc(mesh, BurstCenter, Vector2.one * (core * 2.6f), Alpha(glow, .75f * feed), Alpha(glow, 0));
        Color white = Color.Lerp(glow, Color.white, .9f);
        Disc(mesh, BurstCenter, Vector2.one * core, Alpha(white, 1), Alpha(white, .15f));
        float arm = (120 + 420 * p) * pinch;
        for (int side = -1; side <= 1; side += 2)
            Needle(mesh, BurstCenter, BurstCenter + Vector2.right * (side * arm), 16 + 12 * p, Alpha(white, pinch), Alpha(glow, 0));
    }

    static void ShellsBack(VertexHelper mesh, int tier, float t, float live, Color upper, Color lower)
    {
        float p = Power(tier);
        NovaBack(mesh, tier, Collapse(t), live, upper, lower);
        // The blast throws out light trails that give away where the next shells will open.
        for (int i = 0; i < Shells(tier); i++)
        {
            float opens = ShellTime(i);
            Color tint = i % 2 == 0 ? upper : lower;
            Vector2 at = ShellPoint(i, tier);
            float leaves = Mathf.Max(Launch, opens - .3f);
            float climb = (t - leaves) / (opens - leaves);
            if (climb > 0 && climb < 1)
            {
                float rise = climb * (2 - climb);
                Vector2 head = Vector2.Lerp(BurstCenter, at, rise), tail = Vector2.Lerp(BurstCenter, at, Mathf.Max(0, rise - .3f));
                Needle(mesh, head, tail, 11, Alpha(Color.Lerp(tint, Color.white, .5f), 1), Alpha(tint, 0));
            }
            Shell(mesh, at, (t - opens) / (.58f + .16f * p), 150 + 130 * p, 16 + 3 * tier, tint, i);
        }
        float age = t - Launch;
        if (age < 0) return;
        Ring(mesh, BurstCenter, age / .55f, 300 + 420 * p, 1, 40 + 26 * p, upper, .85f);
        if (tier >= 2) Ring(mesh, BurstCenter, (age - .1f) / .65f, 460 + 480 * p, 1, 30, lower, .6f);
        Disc(mesh, BurstCenter, Vector2.one * (330 + 460 * p), Alpha(upper, (.35f + .4f * p) * Mathf.Exp(-4 * age)), Alpha(upper, 0));
    }

    static void Shell(VertexHelper mesh, Vector2 at, float u, float reach, int spokes, Color tint, int seed)
    {
        if (u < 0 || u >= 1) return;
        float fade = 1 - u * u;
        if (u < .3f) Disc(mesh, at, Vector2.one * reach * .8f, Alpha(Color.Lerp(tint, Color.white, .6f), .85f * (1 - u / .3f)), Alpha(tint, 0));
        for (int i = 0; i < spokes; i++)
        {
            Vector2 d = Direction(i * Mathf.PI * 2 / spokes + seed);
            float length = reach * (.72f + .28f * Noise(i + seed * 7));
            Vector2 head = at + d * (length * Ease(u)) + Vector2.down * (90 * u * u);
            Vector2 tail = at + d * (length * Ease(Mathf.Max(0, u - .22f))) + Vector2.down * (60 * u * u);
            Needle(mesh, head, tail, 9 * fade, Alpha(tint, fade), Alpha(tint, 0));
            Star(mesh, head, 7 * fade * (.8f + .3f * Mathf.Sin(u * 40 + i)), tint, fade);
        }
    }

    static void ShellsFront(VertexHelper mesh, int tier, float t, float live, Color upper, Color lower, Vector2 card)
    {
        float p = Power(tier);
        float age = t - Launch;
        if (age < 0)
        {
            NovaFront(mesh, tier, Collapse(t), live, upper, lower, card);
            return;
        }
        // White-hot at the center for an instant.
        Disc(mesh, BurstCenter, Vector2.one * (160 + 260 * p + 1500 * age), Alpha(Color.white, (.6f + .4f * p) * Mathf.Exp(-15 * age)), Alpha(upper, 0));
        // A cross flare and a wash of color on the first burst.
        float flare = Mathf.Exp(-8 * age);
        Color hot = Color.Lerp(upper, Color.white, .8f);
        float arm = (260 + 720 * p) * (.5f + .5f * flare);
        for (int i = 0; i < 4; i++)
            Needle(mesh, BurstCenter, BurstCenter + Direction(i * Mathf.PI / 2) * (i % 2 == 0 ? arm : arm * .6f), (26 + 34 * p) * flare, Alpha(hot, flare), Alpha(upper, 0));
        if (tier >= 1) Quad(mesh, -2600, -1600, 5200, 3200, Alpha(upper, (.05f + .25f * p) * flare));
        // Embers drift down over the whole panel afterwards.
        int count = 14 * tier;
        for (int i = 0; i < count; i++)
        {
            float u = (age - .2f - .3f * Noise(i + 8)) / (.55f + .1f * Noise(i));
            if (u <= 0 || u >= 1) continue;
            Vector2 at = new Vector2((Noise(i + 90) - .5f) * (700 + 700 * p) + 16 * Mathf.Sin(u * 6 + i), 330 - 260 * Noise(i + 71) - 210 * u * u);
            float twinkle = Mathf.Sin(u * Mathf.PI) * (.65f + .35f * Mathf.Sin(u * 34 + i));
            Star(mesh, at, (5 + i % 5) * twinkle, i % 2 == 0 ? upper : lower, twinkle);
        }
    }

    // The blades in the original drawing run corner to corner through the slot.
    static Vector2 CutDirection(int side) => new Vector2(side == 0 ? .577f : -.577f, -.817f);

    static void CutsBack(VertexHelper mesh, int tier, float t, Color upper, Color lower)
    {
        float p = Power(tier);
        for (int side = 0; side < 2; side++)
        {
            // Each cut carries on past the card and leaves a scar across the panel.
            float age = t - (side == 0 ? CutOne - .05f : CutTwo - .05f);
            if (age < 0) continue;
            Color tint = side == 0 ? upper : lower;
            float open = Mathf.Clamp01(age / .06f), fade = Mathf.Exp(-(4.5f - 2 * p) * age);
            float reach = (330 + 900 * p) * open;
            Vector2 d = CutDirection(side);
            Lens(mesh, d, reach, (24 + 44 * p) * fade, Alpha(tint, .7f * fade));
            Lens(mesh, d, reach, (7 + 12 * p) * fade, Alpha(Color.white, fade));
        }
        float after = t - Shatter;
        if (after < 0) return;
        Color mix = Color.Lerp(upper, lower, .5f);
        Disc(mesh, Vector2.zero, Vector2.one * (260 + 420 * p), Alpha(Color.Lerp(mix, Color.white, .5f), (.5f + .4f * p) * Mathf.Exp(-6 * after)), Alpha(mix, 0));
        // Pressure waves peel off along all four blade tips.
        for (int i = 0; i < 1 + tier / 2; i++)
            for (int k = 0; k < 4; k++)
            {
                float u = (after - i * .09f) / .5f;
                Vector2 d = CutDirection(k & 1) * (k < 2 ? 1 : -1);
                Crescent(mesh, d, u, 260 + 520 * p, d.y > 0 ? upper : lower);
            }
    }

    static void CutsFront(VertexHelper mesh, int tier, float t, float live, Color upper, Color lower)
    {
        float p = Power(tier);
        for (int side = 0; side < 2; side++)
        {
            // Contact glint at the crossing point on each cut.
            float age = t - (side == 0 ? CutOne : CutTwo);
            if (age < 0 || age > .3f) continue;
            float glint = Mathf.Exp(-13 * age);
            Star(mesh, Vector2.zero, (34 + 52 * p) * glint, side == 0 ? upper : lower, glint);
        }
        // Blackout: the crossed cuts burn brighter and race outward while the blade drags through.
        float tension = Tension(t);
        float after = t - Shatter;
        if (tension <= 0 || after > .35f) return;
        float snap = Mathf.Exp(-14 * Mathf.Max(0, after));
        float widen = after > 0 ? 1 + 7 * Mathf.Clamp01(after / .12f) : tension * (1 + .22f * Mathf.Sin(live * 70));
        for (int side = 0; side < 2; side++)
        {
            Vector2 d = CutDirection(side);
            Color tint = side == 0 ? upper : lower;
            float reach = (360 + 1000 * p) * (.25f + .75f * tension);
            Lens(mesh, d, reach, (22 + 16 * p) * widen, Alpha(tint, .75f * snap));
            Lens(mesh, d, reach, (10 + 8 * p) * widen, Alpha(Color.white, snap));
            if (after > 0) continue;
            // Sparks spray off both cuts on real time.
            for (int i = 0; i < 8 + 6 * tier; i++)
            {
                float u = Mathf.Repeat(live * (2.2f + 1.5f * Noise(i + 13 * side)) + Noise(i + 31), 1);
                Vector2 from = d * ((Noise(i + 47 + 20 * side) * 2 - 1) * (240 + 260 * p));
                Vector2 fly = Direction(i * 2.39996f + side) * (60 + 170 * p);
                Vector2 at = from + fly * Ease(u) + Vector2.down * (70 * u * u);
                Needle(mesh, at, at - fly * (.28f * (1 - u)), 8 * (1 - u), Alpha(Color.Lerp(tint, Color.white, .6f), tension * (1 - u)), Alpha(tint, 0));
            }
        }
        if (tier >= 3 && after > 0) Quad(mesh, -2600, -1600, 5200, 3200, Alpha(Color.white, (tier == 4 ? .5f : .28f) * Mathf.Exp(-20 * after)));
    }

    // ---- Shapes ----

    static float Ease(float u) => u * (2 - u);

    static void Pillar(VertexHelper mesh, float x, float half, Color top, Color bottom)
    {
        for (int layer = 0; layer < 2; layer++)
        {
            float w = layer == 0 ? half : half * .42f;
            Color a = layer == 0 ? top : Alpha(Color.Lerp(top, Color.white, .8f), top.a);
            Color b = layer == 0 ? bottom : Alpha(Color.Lerp(bottom, Color.white, .8f), bottom.a);
            for (int side = -1; side <= 1; side += 2)
            {
                int n = mesh.currentVertCount;
                mesh.AddVert(new Vector3(x, -1500), b, Vector2.zero);
                mesh.AddVert(new Vector3(x, 1500), a, Vector2.zero);
                mesh.AddVert(new Vector3(x + side * w, 1500), Alpha(a, 0), Vector2.zero);
                mesh.AddVert(new Vector3(x + side * w, -1500), Alpha(b, 0), Vector2.zero);
                Close(mesh, n);
            }
        }
    }

    // Pointed at both ends, thickest in the middle.
    static void Lens(VertexHelper mesh, Vector2 d, float reach, float half, Color tint)
    {
        if (half < .4f || reach < 1) return;
        Vector2 side = new Vector2(-d.y, d.x) * half;
        int n = mesh.currentVertCount;
        mesh.AddVert(d * -reach, tint, Vector2.zero);
        mesh.AddVert(side, tint, Vector2.zero);
        mesh.AddVert(d * reach, tint, Vector2.zero);
        mesh.AddVert(side * -1, tint, Vector2.zero);
        Close(mesh, n);
    }

    static void Needle(VertexHelper mesh, Vector2 head, Vector2 tail, float width, Color hot, Color cold)
    {
        Vector2 along = head - tail;
        float length = Mathf.Sqrt(along.x * along.x + along.y * along.y);
        if (length < .5f || width < .4f) return;
        Vector2 side = new Vector2(-along.y, along.x) * (width * .5f / length);
        int n = mesh.currentVertCount;
        mesh.AddVert(head - side, hot, Vector2.zero);
        mesh.AddVert(head + side, hot, Vector2.zero);
        mesh.AddVert(tail, cold, Vector2.zero);
        mesh.AddTriangle(n, n + 1, n + 2);
    }

    static void Ring(VertexHelper mesh, Vector2 at, float u, float reach, float squash, float thickness, Color tint, float alpha, bool still = false)
    {
        if (!still && (u < 0 || u >= 1)) return;
        const int steps = 64;
        float radius = still ? reach : 60 + reach * Ease(u);
        float half = thickness * (still ? .5f : .5f * (1 - .7f * u));
        Color core = Alpha(Color.Lerp(Color.white, tint, still ? .3f : .25f + u), still ? alpha : alpha * (1 - u)), edge = Alpha(tint, 0);
        int n = mesh.currentVertCount;
        for (int i = 0; i <= steps; i++)
        {
            Vector2 d = Direction(i * Mathf.PI * 2 / steps);
            d.y *= squash;
            mesh.AddVert(at + d * Mathf.Max(0, radius - half * 2.2f), edge, Vector2.zero);
            mesh.AddVert(at + d * radius, core, Vector2.zero);
            mesh.AddVert(at + d * (radius + half), edge, Vector2.zero);
            if (i == 0) continue;
            int k = n + i * 3;
            mesh.AddTriangle(k - 3, k - 2, k + 1); mesh.AddTriangle(k - 3, k + 1, k);
            mesh.AddTriangle(k - 2, k - 1, k + 2); mesh.AddTriangle(k - 2, k + 2, k + 1);
        }
    }

    static void Crescent(VertexHelper mesh, Vector2 d, float u, float reach, Color tint)
    {
        if (u < 0 || u >= 1) return;
        const int steps = 14;
        float angle = Mathf.Atan2(d.y, d.x), radius = 120 + reach * Ease(u), thick = 46 * (1 - u);
        Color hot = Alpha(Color.Lerp(Color.white, tint, u * 2), .9f * (1 - u)), edge = Alpha(tint, 0);
        int n = mesh.currentVertCount;
        for (int i = 0; i <= steps; i++)
        {
            float s = i / (float)steps * 2 - 1;
            Vector2 ray = Direction(angle + s * .42f);
            mesh.AddVert(ray * radius, Alpha(hot, hot.a * (1 - s * s)), Vector2.zero);
            mesh.AddVert(ray * (radius - thick * (1 - s * s) - 1), edge, Vector2.zero);
            if (i == 0) continue;
            int k = n + i * 2;
            mesh.AddTriangle(k - 2, k, k + 1); mesh.AddTriangle(k - 2, k + 1, k - 1);
        }
    }

    static void Disc(VertexHelper mesh, Vector2 at, Vector2 radius, Color middle, Color edge)
    {
        const int steps = 40;
        int n = mesh.currentVertCount;
        mesh.AddVert(at, middle, Vector2.zero);
        for (int i = 0; i <= steps; i++)
        {
            mesh.AddVert(at + Vector2.Scale(Direction(i * Mathf.PI * 2 / steps), radius), edge, Vector2.zero);
            if (i > 0) mesh.AddTriangle(n, n + i, n + i + 1);
        }
    }

    static void Star(VertexHelper mesh, Vector2 at, float size, Color tint, float fade)
    {
        if (size < .5f) return;
        Pixel(mesh, at, size * 2, Alpha(tint, .25f * fade));
        Color hot = Alpha(Color.Lerp(tint, Color.white, .7f), fade);
        Quad(mesh, at.x - size * 1.5f, at.y - size * .16f, size * 3, size * .32f, hot);
        Quad(mesh, at.x - size * .16f, at.y - size * 1.8f, size * .32f, size * 3.6f, hot);
        Pixel(mesh, at, size * .8f, Alpha(Color.Lerp(tint, Color.white, .5f), fade));
    }

    // Stable variation without consuming the run's random stream.
    static float Noise(float i) => Mathf.Repeat(Mathf.Sin(i * 78.23f + 1.7f) * 15413f, 1);
    static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    static Color Alpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
    static void Pixel(VertexHelper mesh, Vector2 at, float size, Color c) =>
        Quad(mesh, Mathf.Round(at.x - size / 2), Mathf.Round(at.y - size / 2), size, size, c);
    static void Quad(VertexHelper mesh, float x, float y, float w, float h, Color c)
    {
        if (c.a < .004f) return;
        int n = mesh.currentVertCount;
        mesh.AddVert(new Vector3(x, y), c, Vector2.zero);
        mesh.AddVert(new Vector3(x, y + h), c, Vector2.zero);
        mesh.AddVert(new Vector3(x + w, y + h), c, Vector2.zero);
        mesh.AddVert(new Vector3(x + w, y), c, Vector2.zero);
        Close(mesh, n);
    }
    static void Close(VertexHelper mesh, int n) { mesh.AddTriangle(n, n + 1, n + 2); mesh.AddTriangle(n, n + 2, n + 3); }
}
