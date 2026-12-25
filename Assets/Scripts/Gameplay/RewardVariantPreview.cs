using UnityEngine;
using UnityEngine.UI;

// Rune Gate and Fireworks play on the live reward panels through RewardConfirmation.
// Twin Slash is only shown in the AnimationTestScene gallery.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RewardVariantPreview : MaskableGraphic
{
    public enum Style { RuneGate, Fireworks, TwinSlash }
    public enum Layer { Back, Main, Front }
    Layer layer;
    int tier;
    float Power => tier * .25f;
    Style style;
    Color upper, lower;
    RectTransform card;
    Vector2 origin;
    Vector3 scale;
    Quaternion rotation;
    float clock;

    public static RewardVariantPreview Create(RectTransform card, Style style, Layer layer, Color upper, Color lower, int tier)
    {
        var fx = new GameObject($"{style} {layer}", typeof(RectTransform), typeof(RewardVariantPreview))
            .GetComponent<RewardVariantPreview>();
        fx.layer = layer;
        fx.tier = tier;
        fx.raycastTarget = false;
        fx.style = style;
        fx.upper = upper;
        fx.lower = lower;
        fx.card = card;
        fx.scale = card.localScale;
        fx.rotation = card.localRotation;
        fx.origin = card.anchoredPosition;
        fx.rectTransform.SetParent(card.parent, false);
        if (layer == Layer.Back) fx.transform.SetAsFirstSibling();
        fx.rectTransform.anchoredPosition = fx.origin;
        fx.rectTransform.sizeDelta = card.rect.size;
        return fx;
    }

    public void Sample(float time)
    {
        clock = time;
        SetVerticesDirty();
        if (layer != Layer.Main || !card.gameObject.activeSelf) return;
        if (style == Style.RuneGate)
        {
            float pull = Mathf.SmoothStep(0, 1, (time - .38f) / .57f);
            card.localRotation = rotation * Quaternion.Euler(0, 0, -(225 + 150 * Power) * pull);
            card.localScale = scale * (1 - pull);
            card.anchoredPosition = origin + Vector2.up * (48 * pull);
            if (time >= .95f) card.gameObject.SetActive(false);
        }
        else
        {
            float recoil = (Hit(time - .27f) - Hit(time - .59f)) * (.75f + .65f * Power);
            card.localRotation = rotation * Quaternion.Euler(0, 0, -6 * recoil);
            card.anchoredPosition = origin + new Vector2(19, -13) * recoil;
            if (time >= .69f) card.gameObject.SetActive(false);
        }
    }

    static float Hit(float t) => t < 0 ? 0 : Mathf.Sin(t * 26) * Mathf.Exp(-12 * t);

    public void Release()
    {
        if (layer == Layer.Main && card)
        {
            card.localRotation = rotation;
            card.localScale = scale;
            card.anchoredPosition = origin;
        }
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (layer == Layer.Main)
        {
            if (style == Style.RuneGate) Portal(mesh);
            else Slash(mesh);
        }
        else if (style == Style.RuneGate) GateOrbit(mesh);
        else if (style == Style.Fireworks) Skyburst(mesh);
        else BladeWake(mesh);
    }

    static Vector2 Dir(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    static Color Fade(Color c, float alpha) { c.a = Mathf.Clamp01(alpha); return c; }

    void Portal(VertexHelper mesh)
    {
        Vector2 center = Vector2.up * 48;
        float open = Mathf.SmoothStep(0, 1, clock / .4f);
        float close = Mathf.SmoothStep(0, 1, (clock - 1.13f) / .53f);
        float radius = (172 + 38 * Power) * open * (1 - close);
        float angle = clock * (1 + clock);
        if (radius > 1)
        {
            for (int i = 0; i < 96; i++)
            {
                Vector2 d = Dir(i * Mathf.PI / 48);
                Color tint = d.y > 0 ? upper : lower;
                Vector2 edge = center + d * radius;
                Dot(mesh, edge, 25, Fade(tint, .17f));
                Dot(mesh, edge, 12, tint);
                Dot(mesh, edge, 5, Color.white);
                Dot(mesh, center + Dir(i * Mathf.PI / 48 - angle) * (radius * .72f), 6, tint);
            }
            // Counter-rotating diamonds and a six-point seal.
            for (int i = 0; i < 12; i++)
            {
                Vector2 d = Dir(angle + i * Mathf.PI / 6);
                Color tint = i % 2 == 0 ? upper : lower;
                Vector2 point = center + d * (radius * .86f);
                for (int j = -3; j <= 3; j++)
                    Box(mesh, point + Vector2.up * (j * 4), (4 - Mathf.Abs(j)) * 5, 4, tint);
                Dot(mesh, point, 6, Color.white);
                if (i % 2 != 0) continue;
                Vector2 from = center + Dir(i * Mathf.PI / 6 - angle) * radius * .69f;
                Vector2 to = center + Dir((i + 4) * Mathf.PI / 6 - angle) * radius * .69f;
                for (int k = 0; k < 40; k++)
                    Dot(mesh, Vector2.Lerp(from, to, k / 40f), 6, Fade(tint, .82f));
            }
        }
        float impact = Mathf.Clamp01((clock - .88f) / .48f);
        float beam = Mathf.Sin(impact * Mathf.PI);
        if (beam > 0)
        {
            for (int i = -28; i <= 28; i++)
            {
                Vector2 p = center + Vector2.up * (i * 14);
                float w = beam * (1 - Mathf.Abs(i) / 29f) * (.67f + .68f * Power);
                Box(mesh, p, 155 * w, 14, Fade(i > 0 ? upper : lower, .45f));
                Box(mesh, p, 81 * w, 14, i > 0 ? upper : lower);
                Box(mesh, p, 36 * w, 14, Color.white);
            }
        }
        for (int i = 0; i < 32 + 11 * tier; i++)
        {
            float t = (clock - .94f - (i % 8) * .04f) / .86f;
            if (t <= 0 || t >= 1) continue;
            Vector2 at = center + Dir(i * 2.4f + t) * (48 + 168 * t) + Vector2.up * (148 * t);
            Star(mesh, at, 12 * Mathf.Sin(t * Mathf.PI), i % 2 == 0 ? upper : lower);
        }
    }

    void Slash(VertexHelper mesh)
    {
        // Two opposing luminous cuts, followed by a fan of tumbling fragments.
        for (int side = 0; side < 2; side++)
        {
            float t = (clock - .13f - side * .32f) / .28f;
            if (t < 0 || t > 2.8f) continue;
            Vector2 start = new Vector2(side == 0 ? -212 : 212, 300);
            Color tint = side == 0 ? upper : lower;
            for (int j = 0; j <= 100; j++)
            {
                float u = j * .01f;
                if (u > t) break;
                float strength = Mathf.Clamp01(1 - (t - u) * .54f);
                Vector2 point = Vector2.Lerp(start, -start, u);
                float width = (12 + 31 * Mathf.Sin(u * Mathf.PI)) * strength * (.74f + .52f * Power);
                Dot(mesh, point, width * 1.5f, Fade(tint, .12f));
                Dot(mesh, point, width, tint);
                Dot(mesh, point, width * .46f, Color.white);
            }
            if (t < 1) Star(mesh, Vector2.Lerp(start, -start, t), 32, tint);
        }
        float age = clock - .69f;
        if (age < 0) return;
        Vector2 size = rectTransform.rect.size;
        for (int i = 0; i < 204; i++)
        {
            float t = age / (.69f + i % 9 * .075f);
            if (t >= 1) continue;
            Vector2 offset = new Vector2((i % 12 - 5.5f) * size.x / 12, (i / 12 - 8) * size.y / 17);
            Color tint = offset.y > 0 ? upper : lower;
            Vector2 dir = new Vector2(Mathf.Sign(offset.x) * (58 + i * 37 % 100), 93 + i * 73 % 220);
            Vector2 at = offset + dir * t + Vector2.down * (531 * t * t);
            float spin = Mathf.Abs(Mathf.Cos(t * (9 + i % 9)));
            float extent = (1 - t) * 31;
            Box(mesh, at, extent * (.15f + spin * .85f), extent, Color.Lerp(Color.white, tint, t * 6));
            if (i % 5 == 0) Star(mesh, at, 9 * spin * (1 - t), tint);
        }
        for (int i = 0; i < 28 + tier * 10; i++)
        {
            float t = age / (.48f + i % 8 * .09f);
            if (t >= 1) continue;
            Vector2 dir = Dir(i * 2.4f);
            dir.y *= 1.55f;
            for (int j = 0; j < 9; j++)
            {
                float u = Mathf.Max(0, t - j * .011f);
                Dot(mesh, dir * (210 * u * (2 - u)), (12 - j) * (1 - t),
                    j == 0 ? Color.white : dir.y > 0 ? upper : lower);
            }
        }
    }

    // Divide each inclined orbit at its horizon. The same motes pass behind
    // the card on the far arc, then sweep in front of the seal on the return.
    void GateOrbit(VertexHelper mesh)
    {
        Vector2 center = Vector2.up * 48;
        float open = Mathf.SmoothStep(0, 1, clock / .42f);
        float collapse = Mathf.SmoothStep(0, 1, (clock - 1.26f) / .64f);
        float radius = (194 + 26 * Power) * open * (1 - collapse);
        if (radius < 3) return;
        if (layer == Layer.Back)
        {
            // A recessed well of starlight behind the transparent rune mesh.
            for (int y = -28; y <= 28; y++)
            {
                float v = y / 29f;
                float width = Mathf.Sqrt(1 - v * v) * radius * 1.9f;
                Color ink = Color.Lerp(new Color(.045f, .018f, .13f), y > 0 ? upper : lower,
                    .05f + .26f * v * v);
                Box(mesh, center + Vector2.up * (v * radius * .95f), width, radius / 29 + 1, Fade(ink, .91f));
            }
            for (int i = 0; i < 48 + 16 * tier; i++)
            {
                float r = Mathf.Repeat(i * .618f - clock * .78f, 1);
                Vector2 at = center + Dir(i * 2.4f - r * 5 - clock * 2) * (radius * r);
                Dot(mesh, at, 2 + 6 * r, Fade(i % 2 == 0 ? upper : lower, 1 - r));
            }
        }

        for (int ring = 0; ring < 1 + tier / 2; ring++)
        {
            float tilt = ring == 0 ? .4f : ring == 1 ? -.6f : 1.34f;
            Vector2 axis = Dir(tilt);
            Vector2 normal = new Vector2(-axis.y, axis.x);
            for (int k = 0; k < 112; k++)
            {
                float angle = k * Mathf.PI / 56 + clock * (ring == 1 ? -3 : 3);
                Vector2 d = Dir(angle);
                if ((d.y > 0) != (layer == Layer.Front)) continue;
                Vector2 at = center + (axis * d.x + normal * (.42f * d.y)) * radius;
                Color tint = at.y > center.y ? upper : lower;
                Dot(mesh, at, 5, Fade(tint, .55f * (1 - collapse)));
                if (k % 28 != 0) continue;
                float size = (12 + 6 * Power) * (1 + .28f * d.y) * (1 - collapse);
                Star(mesh, at, size, tint);
            }
        }
    }

    void Skyburst(VertexHelper mesh)
    {
        float age = clock - .95f;
        if (layer == Layer.Back)
        {
            // A sunburst slowly winds up, then expands past the card.
            Vector2 center = Vector2.up * (110 * Mathf.SmoothStep(0, 1, clock / .74f));
            float pulse = Mathf.SmoothStep(0, 1, clock / .85f) * (1 - Mathf.SmoothStep(0, 1, age / .69f));
            if (pulse <= 0) return;
            int rays = 12 + tier * 4;
            for (int i = 0; i < rays; i++)
            {
                Vector2 d = Dir(i * 2 * Mathf.PI / rays + clock * .75f);
                float length = (i % 2 == 0 ? 264 : 194) + 60 * Power;
                for (int j = 0; j < 26; j++)
                {
                    float u = j / 26f;
                    float radius = length * u * (.65f + .35f * pulse) + Mathf.Max(0, age) * 155;
                    Vector2 at = center + Vector2.Scale(d, new Vector2(.82f, 1.1f)) * radius;
                    Dot(mesh, at, 16 + u * 14, Fade(d.y > 0 ? upper : lower, pulse * (1 - u) * .28f));
                }
            }
            return;
        }

        // The fine glitter falls after the main fireworks have opened.
        if (age < .18f) return;
        for (int i = 0; i < 24 + 12 * tier; i++)
        {
            float t = (age - .18f - (i % 9) * .037f) / .67f;
            if (t <= 0 || t >= 1) continue;
            float x = (Mathf.Repeat(i * .618f, 1) - .5f) * 410;
            float y = 170 + i * 53 % 136;
            Color tint = i % 2 == 0 ? upper : lower;
            float brightness = Mathf.Sin(t * Mathf.PI) * (.72f + .28f * Mathf.Cos(22 * t + i));
            for (int j = 0; j < 5; j++)
            {
                float u = Mathf.Max(0, t - .027f * j);
                Vector2 at = new Vector2(x + Mathf.Sin(u * 5 + i) * 17, y - (298 + i * 71 % 160) * u * u);
                if (j == 0) Star(mesh, at, (8 + 5 * Power) * brightness, tint);
                else Dot(mesh, at, 7 - j, Fade(tint, brightness * (1 - j * .18f)));
            }
        }
    }

    void BladeWake(VertexHelper mesh)
    {
        if (layer == Layer.Back)
        {
            // Two waves of speed lines run against the direction of each cut.
            for (int side = 0; side < 2; side++)
            {
                float age = clock - side * .32f;
                if (age < 0 || age > .68f) continue;
                float sign = side == 0 ? 1 : -1;
                for (int i = 0; i < 22 + 8 * tier; i++)
                {
                    float t = (age - (i * 41 % 24) * .01f) / .44f;
                    if (t < 0 || t > 1) continue;
                    float x = sign * (230 - 460 * t);
                    float y = i * 97 % 606 - 303 + sign * x * .23f;
                    float streak = Mathf.Sin(t * Mathf.PI);
                    Color tint = side == 0 ? upper : lower;
                    for (int j = 0; j < 10; j++)
                    {
                        Vector2 p = new Vector2(x + sign * j * 8, y + j * 2);
                        Box(mesh, p, 9, (11 - j) * streak, Fade(tint, .78f * streak));
                    }
                }
            }
            return;
        }

        // Bright metal sparks ricochet off the moving blade and fall under gravity.
        for (int side = 0; side < 2; side++)
        {
            Vector2 start = new Vector2(side == 0 ? -212 : 212, 300);
            Color tint = side == 0 ? upper : lower;
            int count = 20 + 10 * tier;
            for (int i = 0; i < count; i++)
            {
                float u = (i + .5f) / count;
                float age = clock - (.13f + side * .32f + u * .28f);
                float t = age / (.42f + (i % 6) * .074f + .23f * Power);
                if (t <= 0 || t >= 1) continue;
                Vector2 source = Vector2.Lerp(start, -start, u);
                Vector2 velocity = new Vector2((i % 2 == 0 ? -1 : 1) * (45 + i * 79 % 144), 110 + i * 71 % 170);
                for (int j = 0; j < 6; j++)
                {
                    float s = Mathf.Max(0, t - j * .021f);
                    Vector2 at = source + velocity * s + Vector2.down * (379 * s * s);
                    float size = (10 + 4 * Power - j) * (1 - t);
                    Dot(mesh, at, size, j == 0 ? Color.white : Fade(tint, 1 - j * .14f));
                }
            }
        }
    }

    static void Star(VertexHelper mesh, Vector2 p, float s, Color c)
    {
        Dot(mesh, p, s * 2, Fade(c, .35f));
        Box(mesh, p, s * 3, s * .45f, c);
        Box(mesh, p, s * .45f, s * 4, c);
        Dot(mesh, p, s, Color.white);
    }

    static void Dot(VertexHelper mesh, Vector2 p, float s, Color c) => Box(mesh, p, s, s, c);

    static void Box(VertexHelper mesh, Vector2 p, float w, float h, Color c)
    {
        if (w < .5f || h < .5f) return;
        int n = mesh.currentVertCount;
        float x = Mathf.Round(p.x - w * .5f), y = Mathf.Round(p.y - h * .5f);
        mesh.AddVert(new Vector3(x, y), c, Vector2.zero);
        mesh.AddVert(new Vector3(x, y + h), c, Vector2.up);
        mesh.AddVert(new Vector3(x + w, y + h), c, Vector2.one);
        mesh.AddVert(new Vector3(x + w, y), c, Vector2.right);
        mesh.AddTriangle(n, n + 1, n + 2);
        mesh.AddTriangle(n, n + 2, n + 3);
    }
}
