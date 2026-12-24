using UnityEngine;
using UnityEngine.UI;

// Timing, card motion and drawing for the per-rarity reward reveals.
// Everything here is a pure function of time, so a reveal looks the same at any frame rate.
// Times are measured from the hit: negative while the card winds up, positive after it lands.
public static class RewardRevealArt
{
    public struct Style
    {
        public float windup;      // seconds of build before the hit
        public float freeze;      // hit-stop held on the impact frame
        public float after;       // seconds the winning card stays up
        public float shake;       // screen shake, in panel units
        public float zoom;        // resting size of the card after the hit
        public float flip;        // seconds of the flip that lands on the hit
        public int spins;         // half turns in that flip
        public float dim;         // how dark the background gets
        public int sparks;
        public bool centered;     // travels to the middle of the panel
        public float Total => windup + freeze + after;
    }

    // Common, Uncommon, Rare, Epic, Legendary. Tune the feel of each tier here.
    static readonly Style[] styles =
    {
        new Style { windup = .16f, after = .80f, zoom = 1.08f },
        new Style { windup = .26f, after = 1.05f, zoom = 1.10f, sparks = 14 },
        new Style { windup = .75f, freeze = .03f, after = 1.35f, shake = 5, zoom = 1.14f, flip = .26f, spins = 1, dim = .28f, sparks = 34, centered = true },
        new Style { windup = 1.20f, freeze = .07f, after = 1.80f, shake = 12, zoom = 1.20f, flip = .32f, spins = 1, dim = .62f, sparks = 84, centered = true },
        new Style { windup = 1.95f, freeze = .16f, after = 2.90f, shake = 26, zoom = 1.27f, flip = .30f, spins = 2, dim = .84f, sparks = 130, centered = true },
    };
    const float LegendaryPause = .42f;
    const float Exit = .32f;

    public static Style For(int tier) => styles[Mathf.Clamp(tier, 0, styles.Length - 1)];

    // Converts elapsed real time to hit-relative time, holding still during the hit-stop.
    public static float HitTime(in Style s, float elapsed)
    {
        if (elapsed < s.windup) return elapsed - s.windup;
        return Mathf.Max(0, elapsed - s.windup - s.freeze);
    }

    public struct Pose { public Vector2 position; public Vector2 scale; public float alpha; }

    public static Pose CardPose(int tier, float t, Vector2 origin, Vector2 center)
    {
        var s = For(tier);
        var pose = new Pose { position = origin, scale = Vector2.one, alpha = 1 };
        Vector2 rest = s.centered ? center : origin;
        if (t < 0)
        {
            float p = 1 + t / s.windup;
            pose.position = Vector2.Lerp(origin, rest, Mathf.SmoothStep(0, 1, p / .5f));
            // Swell while charging, then tuck in just before the hit.
            float size = 1 + .06f * Mathf.SmoothStep(0, 1, p / .6f) - .16f * Mathf.SmoothStep(0, 1, (p - .72f) / .28f);
            if (tier >= 2)
            {
                float quiet = tier == 4 ? Mathf.Clamp01((-t - LegendaryPause) * 10) : Mathf.Clamp01(-t * 14);
                float amp = (1.5f + (4 + 2 * tier) * p * p) * quiet;
                pose.position += new Vector2(Mathf.Sin(t * 94), Mathf.Cos(t * 67)) * amp;
            }
            pose.scale *= size;
            if (s.flip > 0 && t > -s.flip)
            {
                float turn = 1 + t / s.flip;
                pose.scale.x *= Mathf.Max(.04f, Mathf.Abs(Mathf.Cos(turn * turn * Mathf.PI * s.spins)));
            }
            return pose;
        }
        pose.position = rest;
        // Overshoot and settle; rarer cards land harder.
        float punch = (.10f + .055f * tier) * Mathf.Exp(-7 * t) * Mathf.Cos(21 * t);
        pose.scale = Vector2.one * (s.zoom + punch);
        if (tier >= 3) pose.position.y += Mathf.Sin(t * 2.6f) * 7 * Mathf.Clamp01(t);
        float leave = Mathf.SmoothStep(0, 1, (t - s.after + Exit) / Exit);
        pose.scale *= 1 - .22f * leave;
        pose.alpha = 1 - leave;
        return pose;
    }

    // Offset for the panel behind the card.
    public static Vector2 Shake(int tier, float t)
    {
        var s = For(tier);
        if (s.shake <= 0 || t < 0) return Vector2.zero;
        float length = .25f + .1f * tier;
        float amp = s.shake * Mathf.Pow(Mathf.Clamp01(1 - t / length), 2);
        return new Vector2(Mathf.Cos(t * 83 + 1), Mathf.Cos(t * 109)) * amp;
    }

    static float Dim(in Style s, float t) =>
        s.dim * Mathf.SmoothStep(0, 1, (t + s.windup) / (s.windup * .7f)) * (1 - Mathf.SmoothStep(0, 1, (t - s.after + .5f) / .5f));

    // Drawn under the winning card. `screen` is the panel, `card` the card's current rect.
    // `fullScreen` off leaves out the dim and flash, for playing beside other cards.
    public static void Back(VertexHelper mesh, int tier, float t, Rect screen, Rect card, Color main, Color upper, Color lower, bool fullScreen = true)
    {
        var s = For(tier);
        float fade = 1 - Mathf.SmoothStep(0, 1, (t - s.after + .5f) / .5f);
        if (s.dim > 0 && fullScreen)
        {
            // Overscan so the shake never uncovers an edge.
            Quad(mesh, screen.xMin - 80, screen.yMin - 80, screen.width + 160, screen.height + 160, Alpha(new Color(.012f, .006f, .03f), Dim(s, t)));
        }

        if (tier == 4) Beam(mesh, t, screen, card, main, fade);
        if (tier >= 3 && t >= 0)
        {
            float grow = 1 - Mathf.Exp(-6 * t);
            Rays(mesh, card.center, (tier == 4 ? 940 : 620) * grow, t * (tier == 4 ? .22f : .3f), tier == 4 ? 14 : 9, main, (tier == 4 ? .42f : .27f) * fade);
        }

        // Soft halo hugging the card: a breath while charging, a bloom on the hit.
        float charge = t < 0 ? Mathf.Pow(1 + t / s.windup, 2) * (.25f + .1f * tier) : 0;
        float bloom = t < 0 ? charge : Mathf.Max((.72f + .07f * tier) * Mathf.Exp(-(4.4f - .6f * tier) * t), tier >= 2 ? .34f + .08f * Mathf.Sin(t * 5) : 0);
        Color halo = Color.Lerp(main, Color.white, tier == 0 ? .8f : .15f);
        Halo(mesh, card, 46 + 26 * tier + (t < 0 ? 0 : 40 * Mathf.Exp(-5 * t)), Alpha(halo, bloom * fade));

        if (t < 0) return;
        if (tier >= 2) Ring(mesh, card.center, t, .55f, 560 + 130 * (tier - 2), 46 + 14 * tier, main, .85f);
        if (tier >= 3) Ring(mesh, card.center, t - .13f, .65f, 780 + 130 * (tier - 3), 34, Color.Lerp(main, Color.white, .5f), .6f);
        if (tier >= 4) Ring(mesh, card.center, t - .32f, .9f, 1150, 60, main, .5f);
    }

    // Drawn over the winning card.
    public static void Front(VertexHelper mesh, int tier, float t, Rect screen, Rect card, Color main, Color upper, Color lower, bool fullScreen = true)
    {
        var s = For(tier);
        if (t < 0)
        {
            if (tier >= 2) Converge(mesh, tier, 1 + t / s.windup, card, upper, lower);
            float whiten = Mathf.InverseLerp(-.1f, 0, t);
            if (tier >= 2) Fill(mesh, card, Alpha(Color.white, whiten * whiten * .8f));
            return;
        }

        float fade = 1 - Mathf.SmoothStep(0, 1, (t - s.after + .4f) / .4f);
        // White-hot face that cools to show the reward again.
        Fill(mesh, card, Alpha(Color.Lerp(Color.white, main, t * 3), (.34f + .15f * tier) * Mathf.Exp(-(11 - 1.4f * tier) * t)));

        if (tier >= 1)
        {
            int pulses = tier == 1 ? 2 : 1;
            for (int i = 0; i < pulses; i++)
            {
                float u = (t - i * .2f) / .5f;
                if (u < 0 || u >= 1) continue;
                float grow = 58 * u * (2 - u);
                Frame(mesh, Expand(card, 4 + grow), 9 * (1 - u) + 2, Alpha(Color.Lerp(Color.white, main, u * 3 + .2f), 1 - u));
            }
        }
        if (tier >= 3)
        {
            Sweep(mesh, card, (t - .3f) / .55f, tier == 4 ? .8f : .65f);
            if (tier == 4) Sweep(mesh, card, (t - 1.45f) / .6f, .6f);
        }

        Sparks(mesh, tier, t, s, card, upper, lower);
        if (tier >= 3) Linger(mesh, tier, t, card, main, fade);
        if (tier == 4 && fullScreen)
        {
            float flash = .62f * Mathf.Exp(-13 * t);
            if (flash > .01f)
                Quad(mesh, screen.xMin - 80, screen.yMin - 80, screen.width + 160, screen.height + 160, Alpha(Color.Lerp(Color.white, main, .25f), flash));
        }
    }

    // A hairline of light finds the card during the pause, then slams open on the hit.
    static void Beam(VertexHelper mesh, float t, Rect screen, Rect card, Color main, float fade)
    {
        if (t < -LegendaryPause) return;
        float top = screen.yMax + 80, floor = card.center.y - card.height * .5f;
        float width, alpha;
        if (t < 0)
        {
            float p = 1 + t / LegendaryPause;
            width = 5 + 9 * p;
            alpha = Mathf.Clamp01(p * 3);
            floor = Mathf.Lerp(top, card.center.y, Mathf.Clamp01(p * 2.5f));
        }
        else
        {
            width = 430 + 300 * Mathf.Exp(-5 * t) + 8 * Mathf.Sin(t * 9);
            alpha = (.5f + .5f * Mathf.Exp(-3 * t)) * fade;
        }
        float x = card.center.x;
        Color edge = Alpha(main, 0), body = Alpha(main, alpha * .55f), core = Alpha(Color.Lerp(main, Color.white, .82f), alpha * .8f);
        // Slight taper: the light opens out toward the floor.
        Strip(mesh, x, top, floor, -width * .75f, -width, -width * .3f, -width * .42f, edge, body);
        Strip(mesh, x, top, floor, -width * .3f, -width * .42f, 0, 0, body, core);
        Strip(mesh, x, top, floor, 0, 0, width * .3f, width * .42f, core, body);
        Strip(mesh, x, top, floor, width * .3f, width * .42f, width * .75f, width, body, edge);
        if (t < 0) return;
        // Pool of light where the beam lands.
        Disc(mesh, new Vector2(x, floor), new Vector2(width * 1.2f, 58), Alpha(Color.Lerp(main, Color.white, .4f), alpha * .75f));
    }

    static void Strip(VertexHelper mesh, float x, float top, float bottom, float topA, float bottomA, float topB, float bottomB, Color a, Color b)
    {
        int n = mesh.currentVertCount;
        mesh.AddVert(new Vector3(x + topA, top), a, Vector2.zero);
        mesh.AddVert(new Vector3(x + topB, top), b, Vector2.zero);
        mesh.AddVert(new Vector3(x + bottomB, bottom), b, Vector2.zero);
        mesh.AddVert(new Vector3(x + bottomA, bottom), a, Vector2.zero);
        Close(mesh, n);
    }

    static void Rays(VertexHelper mesh, Vector2 at, float reach, float turn, int count, Color tint, float alpha)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = turn + i * Mathf.PI * 2 / count;
            float spread = (.10f + .10f * Noise(i + 7)) * (10f / count + .2f);
            float length = reach * (.72f + .28f * Noise(i + 31));
            int n = mesh.currentVertCount;
            Color clear = Alpha(tint, 0);
            mesh.AddVert(at, Alpha(tint, alpha), Vector2.zero);
            mesh.AddVert(at + Direction(angle - spread) * length, clear, Vector2.zero);
            mesh.AddVert(at + Direction(angle) * length, Alpha(tint, 0), Vector2.zero);
            mesh.AddVert(at + Direction(angle + spread) * length, clear, Vector2.zero);
            Close(mesh, n);
        }
    }

    static void Ring(VertexHelper mesh, Vector2 at, float t, float life, float reach, float thickness, Color tint, float alpha)
    {
        float u = t / life;
        if (u < 0 || u >= 1) return;
        const int steps = 72;
        float radius = 90 + reach * u * (2 - u), half = thickness * (1 - .75f * u) * .5f;
        Color edge = Alpha(tint, 0), core = Alpha(Color.Lerp(Color.white, tint, .3f + u), alpha * (1 - u));
        int n = mesh.currentVertCount;
        for (int i = 0; i <= steps; i++)
        {
            Vector2 d = Direction(i * Mathf.PI * 2 / steps);
            mesh.AddVert(at + d * (radius - half * 2.4f), edge, Vector2.zero);
            mesh.AddVert(at + d * radius, core, Vector2.zero);
            mesh.AddVert(at + d * (radius + half), edge, Vector2.zero);
            if (i == 0) continue;
            int k = n + i * 3;
            mesh.AddTriangle(k - 3, k - 2, k + 1); mesh.AddTriangle(k - 3, k + 1, k);
            mesh.AddTriangle(k - 2, k - 1, k + 2); mesh.AddTriangle(k - 2, k + 2, k + 1);
        }
    }

    static void Halo(VertexHelper mesh, Rect card, float width, Color tint)
    {
        if (tint.a < .01f) return;
        // Square falloff: strong at the card edge, long faint tail.
        Glow(mesh, card, width * .4f, tint, Alpha(tint, tint.a * .3f));
        Glow(mesh, Expand(card, width * .4f), width, Alpha(tint, tint.a * .3f), Alpha(tint, 0));
    }

    static void Glow(VertexHelper mesh, Rect inner, float width, Color from, Color to)
    {
        Rect outer = Expand(inner, width);
        for (int i = 0; i < 4; i++)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(Corner(inner, i), from, Vector2.zero);
            mesh.AddVert(Corner(outer, i), to, Vector2.zero);
            mesh.AddVert(Corner(outer, i + 1), to, Vector2.zero);
            mesh.AddVert(Corner(inner, i + 1), from, Vector2.zero);
            Close(mesh, n);
        }
    }

    static void Frame(VertexHelper mesh, Rect r, float width, Color tint)
    {
        Quad(mesh, r.xMin, r.yMin, r.width, width, tint);
        Quad(mesh, r.xMin, r.yMax - width, r.width, width, tint);
        Quad(mesh, r.xMin, r.yMin + width, width, r.height - 2 * width, tint);
        Quad(mesh, r.xMax - width, r.yMin + width, width, r.height - 2 * width, tint);
    }

    // Slanted glint, built from rows so it never leaves the card face.
    static void Sweep(VertexHelper mesh, Rect card, float p, float alpha)
    {
        if (p <= 0 || p >= 1) return;
        const int rows = 48;
        float row = card.height / rows, band = card.width * .2f, slant = card.width * .55f;
        float lead = Mathf.Lerp(card.xMin - band * 2 - slant, card.xMax + band * 2, Mathf.SmoothStep(0, 1, p));
        for (int i = 0; i < rows; i++)
        {
            float x = lead + slant * i / rows;
            Slice(mesh, card, x, card.yMin + i * row, band * 1.6f, row, Alpha(Color.white, alpha * .3f));
            Slice(mesh, card, x + band * .4f, card.yMin + i * row, band * .7f, row, Alpha(Color.white, alpha * .7f));
        }
    }

    static void Slice(VertexHelper mesh, Rect clip, float x, float y, float w, float h, Color tint)
    {
        float left = Mathf.Max(x, clip.xMin), right = Mathf.Min(x + w, clip.xMax);
        if (right > left) Quad(mesh, left, y, right - left, h, tint);
    }

    // Motes spiral into the card, quicker and denser as the hit approaches.
    static void Converge(VertexHelper mesh, int tier, float p, Rect card, Color upper, Color lower)
    {
        int count = 14 + 16 * (tier - 1);
        for (int i = 0; i < count; i++)
        {
            float start = .62f * Noise(i + 3), end = Mathf.Min(.96f, start + .42f);
            float u = Mathf.InverseLerp(start, end, p);
            if (u <= 0 || u >= 1) continue;
            float reach = (300 + 110 * tier) * (.6f + .4f * Noise(i + 50)) * (1 - u * u);
            float angle = i * 2.4f + 1.5f * u;
            Color tint = i % 2 == 0 ? upper : lower;
            float size = Mathf.Sin(u * Mathf.PI) * (6 + i % 6);
            for (int j = 3; j >= 1; j--)
                Pixel(mesh, card.center + Direction(angle - .06f * j) * (reach + 16 * j), size * (1 - .2f * j), Alpha(tint, .55f - .13f * j));
            Star(mesh, card.center + Direction(angle) * reach, size, tint, 1);
        }
    }

    static void Sparks(VertexHelper mesh, int tier, float t, in Style s, Rect card, Color upper, Color lower)
    {
        float life = .7f + .14f * tier;
        if (t >= life) return;
        for (int i = 0; i < s.sparks; i++)
        {
            // A second wave for the big two, so the burst keeps unfolding.
            float u = (t - (tier >= 3 && i % 3 == 0 ? .16f : 0)) / (life * (.65f + .35f * Noise(i + 9)));
            if (u <= 0 || u >= 1) continue;
            Vector2 d = Direction(i * 2.39996f + .3f * Noise(i));
            // Launch from the card's edge, not its middle, so the reward stays readable.
            Vector2 from = card.center + EdgeOffset(card, d) * .92f;
            float reach = (90 + 75 * tier) * (.45f + Noise(i + 21));
            float fall = (40 + 38 * tier) * u * u;
            Color tint = d.y > 0 ? upper : lower;
            float size = (6 + i % 5 + tier) * (1 - .6f * u);
            for (int j = 4; j >= 1; j--)
            {
                float v = Mathf.Max(0, u - j * .022f);
                Vector2 tail = from + d * (reach * v * (2 - v)) + Vector2.down * ((40 + 38 * tier) * v * v);
                Pixel(mesh, tail, size * (1 - .17f * j), Alpha(tint, (1 - u) * (.7f - .14f * j)));
            }
            Vector2 at = from + d * (reach * u * (2 - u)) + Vector2.down * fall;
            if (i % 3 == 0 || tier == 1) Star(mesh, at, size * (1.05f + .35f * Mathf.Sin(30 * t + i)), tint, 1 - u);
            else Pixel(mesh, at, size, Alpha(Color.Lerp(tint, Color.white, .5f), 1 - u));
        }
    }

    // Slow motes rising around the card while it is on show.
    static void Linger(VertexHelper mesh, int tier, float t, Rect card, Color main, float fade)
    {
        int count = tier == 4 ? 44 : 16;
        fade *= Mathf.Clamp01((t - .25f) * 2);
        if (fade <= 0) return;
        for (int i = 0; i < count; i++)
        {
            float u = Mathf.Repeat(t * (.28f + .22f * Noise(i + 70)) + Noise(i + 5), 1);
            float side = i % 2 == 0 ? -1 : 1;
            float x = card.center.x + side * (card.width * .5f + 14 + 150 * Noise(i + 40)) + 14 * Mathf.Sin(t * 2 + i);
            float y = Mathf.Lerp(card.yMin - 30, card.yMax + 70, u);
            float glow = Mathf.Sin(u * Mathf.PI) * fade;
            Star(mesh, new Vector2(x, y), (4 + i % 5) * (.7f + .3f * Mathf.Sin(t * 7 + i * 2)), Color.Lerp(main, Color.white, .25f * (i % 3)), glow);
        }
    }

    static Vector2 EdgeOffset(Rect r, Vector2 d)
    {
        float x = Mathf.Abs(d.x) < .001f ? float.MaxValue : r.width * .5f / Mathf.Abs(d.x);
        float y = Mathf.Abs(d.y) < .001f ? float.MaxValue : r.height * .5f / Mathf.Abs(d.y);
        return d * Mathf.Min(x, y);
    }

    static void Star(VertexHelper mesh, Vector2 at, float size, Color tint, float fade)
    {
        Pixel(mesh, at, size * 2.2f, Alpha(tint, .2f * fade));
        Color hot = Alpha(Color.Lerp(tint, Color.white, .7f), fade);
        Quad(mesh, at.x - size * 1.4f, at.y - size * .15f, size * 2.8f, size * .3f, hot);
        Quad(mesh, at.x - size * .15f, at.y - size * 1.6f, size * .3f, size * 3.2f, hot);
        Pixel(mesh, at, size * .8f, Alpha(Color.Lerp(tint, Color.white, .5f), fade));
    }

    static void Disc(VertexHelper mesh, Vector2 at, Vector2 radius, Color tint)
    {
        const int steps = 32;
        int n = mesh.currentVertCount;
        mesh.AddVert(at, tint, Vector2.zero);
        for (int i = 0; i <= steps; i++)
        {
            mesh.AddVert(at + Vector2.Scale(Direction(i * Mathf.PI * 2 / steps), radius), Alpha(tint, 0), Vector2.zero);
            if (i > 0) mesh.AddTriangle(n, n + i, n + i + 1);
        }
    }

    static float Noise(float i) => Mathf.Repeat(Mathf.Sin(i * 78.23f + 1.7f) * 15413f, 1);
    static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    static Color Alpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
    static Rect Expand(Rect r, float by) => new Rect(r.xMin - by, r.yMin - by, r.width + by * 2, r.height + by * 2);
    static Vector2 Corner(Rect r, int i)
    {
        i &= 3;
        return new Vector2(i < 2 ? r.xMin : r.xMax, i == 0 || i == 3 ? r.yMin : r.yMax);
    }
    static void Fill(VertexHelper mesh, Rect r, Color c) { if (c.a > .01f) Quad(mesh, r.xMin, r.yMin, r.width, r.height, c); }
    static void Pixel(VertexHelper mesh, Vector2 at, float size, Color c) =>
        Quad(mesh, Mathf.Round(at.x - size / 2), Mathf.Round(at.y - size / 2), size, size, c);
    static void Quad(VertexHelper mesh, float x, float y, float w, float h, Color c)
    {
        int n = mesh.currentVertCount;
        mesh.AddVert(new Vector3(x, y), c, Vector2.zero);
        mesh.AddVert(new Vector3(x, y + h), c, Vector2.zero);
        mesh.AddVert(new Vector3(x + w, y + h), c, Vector2.zero);
        mesh.AddVert(new Vector3(x + w, y), c, Vector2.zero);
        Close(mesh, n);
    }
    static void Close(VertexHelper mesh, int n) { mesh.AddTriangle(n, n + 1, n + 2); mesh.AddTriangle(n, n + 2, n + 3); }
}
