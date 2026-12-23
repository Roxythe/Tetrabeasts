using UnityEngine;
using UnityEngine.UI;

// One batched UI mesh per card. The panel owns the unscaled animation clock.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MarathonRewardEffect : MaskableGraphic
{
    const float Charge = .95f;
    public const float Duration = Charge + 1.15f;
    RectTransform card;
    RectMask2D burnMask;
    Vector2 origin, lift;
    Vector3 originalScale;
    int sibling, tier;
    Color upper, lower;
    float elapsed, seed;
    AudioSource pop;

    public static MarathonRewardEffect Create(RectTransform target, bool selected, Color buff, Color debuff, int tier)
    {
        var go = new GameObject("Reward sparks", typeof(RectTransform), typeof(MarathonRewardEffect));
        var fx = go.GetComponent<MarathonRewardEffect>();
        fx.raycastTarget = false;
        fx.card = target;
        fx.origin = target.anchoredPosition;
        fx.originalScale = target.localScale;
        fx.sibling = target.GetSiblingIndex();
        fx.seed = fx.sibling * 13.71f;
        fx.upper = buff;
        fx.lower = debuff;
        fx.tier = tier;
        var rect = fx.rectTransform;
        rect.SetParent(target.parent, false);
        rect.anchorMin = target.anchorMin;
        rect.anchorMax = target.anchorMax;
        rect.pivot = target.pivot;
        rect.sizeDelta = target.sizeDelta;
        rect.anchoredPosition = fx.origin;
        if (selected)
        {
            target.SetSiblingIndex(rect.GetSiblingIndex() - 1);
            fx.lift = new Vector2(-fx.origin.x * .58f, 110);
            var assets = GameModeAssets.Load();
            if (assets && assets.squadFireworkSfx)
            {
                fx.pop = go.AddComponent<AudioSource>();
                fx.pop.playOnAwake = false;
                fx.pop.ignoreListenerPause = true;
                fx.pop.clip = assets.squadFireworkSfx;
                if (AudioManager.I) fx.pop.outputAudioMixerGroup = AudioManager.I.sfxGroup;
            }
        }
        else
        {
            fx.burnMask = target.GetComponent<RectMask2D>() ?? target.gameObject.AddComponent<RectMask2D>();
            fx.burnMask.enabled = true;
        }
        return fx;
    }

    float Burn => Mathf.SmoothStep(0, 1, elapsed / .76f);

    public void Sample(float time)
    {
        elapsed = time;
        SetVerticesDirty();
        if (!card.gameObject.activeSelf) return;
        if (burnMask)
        {
            if (Burn >= 1) card.gameObject.SetActive(false);
            else burnMask.padding = new Vector4(0, burnMask.canvasRect.height * Burn, 0, 0);
        }
        else if (time < Charge)
        {
            float p = time / Charge;
            float amp = (1 + 8 * p * p) * Mathf.Clamp01((1 - p) * 10);
            Vector2 shake = new Vector2(Mathf.Sin(time * 94), Mathf.Cos(time * 67)) * amp;
            float rise = Mathf.SmoothStep(0, 1, p / .78f);
            float scale = 1 + .13f * rise - .33f * Mathf.SmoothStep(0, 1, (p - .8f) * 5);
            card.anchoredPosition = rectTransform.anchoredPosition = origin + lift * rise + shake;
            card.localScale = rectTransform.localScale = originalScale * scale;
        }
        else
        {
            card.gameObject.SetActive(false);
            rectTransform.anchoredPosition = origin + lift;
            rectTransform.localScale = originalScale;
            if (pop)
            {
                pop.volume = .55f * SettingsStore.LoadMaster() * SettingsStore.LoadSFX();
                pop.Play();
            }
        }
    }

    public void Release()
    {
        if (card)
        {
            card.anchoredPosition = origin;
            card.localScale = originalScale;
            if (!burnMask) card.SetSiblingIndex(sibling);
        }
        if (burnMask)
        {
            burnMask.padding = Vector4.zero;
            burnMask.enabled = false;
        }
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (burnMask) Flames(mesh, r);
        else if (elapsed < Charge) Fill(mesh, r, elapsed / Charge);
        else Burst(mesh, r, (elapsed - Charge) / (Duration - Charge));
    }

    // Stable particle variation without consuming the run's random stream.
    static float Noise(float i) => Mathf.Repeat(Mathf.Sin(i * 78.23f + 1.7f) * 15413f, 1);
    static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    static Color Alpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
    static readonly Color Coal = new Color(.16f, .026f, .042f);
    static readonly Color Ember = new Color(1, .23f, .028f);
    static readonly Color Gold = new Color(1, .76f, .075f);

    void Flames(VertexHelper mesh, Rect r)
    {
        if (elapsed > 1.16f) return;
        float fade = Mathf.Clamp01((.88f - elapsed) * 8);
        float y = r.yMin + Burn * r.height;
        float tick = Mathf.Floor(elapsed * 24);
        float width = r.width / 52;
        for (int i = 0; i < 52 && fade > 0; i++)
        {
            float x = r.xMin + width * i;
            float flicker = Mathf.PerlinNoise(i * .16f + seed, tick * .24f);
            float h = 18 + Mathf.Floor(flicker * flicker * 22) * 6;
            float tail = 8 + 30 * Noise(i + seed);
            Quad(mesh, x, y - tail, width + .3f, tail + h + 12, Alpha(Coal, fade * .88f));
            Quad(mesh, x, y - tail * .68f, width + .3f, h + tail * .68f, Alpha(Ember, fade));
            Quad(mesh, x, y - 7, width + .3f, h * .64f, Alpha(Gold, fade));
            Quad(mesh, x, y - 4, width + .3f, h * .27f, Alpha(Color.white, fade));
            if (i % 3 == 0)
            {
                float drift = Mathf.Sin(i + tick * .47f) * 9;
                for (int k = 1; k <= 5; k++)
                    Pixel(mesh, new Vector2(x + k * drift * .5f, y + h * .54f + k * 6), 18 - k * 2,
                        Alpha(k < 3 ? Gold : Ember, fade));
            }
        }
        // Ash flakes retain their own launch height as the fire advances.
        for (int i = 0; i < 96; i++)
        {
            float launch = .76f * Noise(i + seed);
            float t = (elapsed - launch) / .4f;
            if (t < 0 || t >= 1) continue;
            Vector2 at = new Vector2(r.xMin + r.width * Noise(i + 314), r.yMin + r.height * Mathf.SmoothStep(0, 1, launch / .76f));
            at += new Vector2(Mathf.Sin(i + 5 * t) * 44, (90 + Noise(i * 2) * 140) * t);
            Pixel(mesh, at, (5 + i % 10) * (1 - t), Alpha(i % 3 == 0 ? Coal : Color.Lerp(Gold, Ember, t), 1 - t));
        }
    }

    void Fill(VertexHelper mesh, Rect r, float p)
    {
        float fill = Mathf.SmoothStep(0, 1, p / .94f);
        float flash = Mathf.InverseLerp(.79f, 1, p);
        // A stepped, irregular iris closes over the artwork. Keep a shaded outer
        // rim and a narrow white-hot lip so even common cards have depth.
        for (int i = 0; i < 84; i++)
        {
            float v = (i + .5f) / 84;
            float y = r.yMin + i * r.height / 84;
            float h = r.height / 84 + .2f;
            Color tint = Color.Lerp(lower, upper, Mathf.InverseLerp(.33f, .51f, v));
            Color shade = Color.Lerp(new Color(.08f, .035f, .17f), tint, .4f);
            float wave = Mathf.Sin(i * .33f + p * 16) + .6f * Mathf.Sin(i * .8f - p * 23);
            float edge = Mathf.Abs(2 * v - 1);
            float depth = Mathf.Clamp01(fill + fill * (1 - fill) * (edge * edge * 3.4f + .33f * wave));
            float w = Mathf.Round(depth * 28) * r.width / 56;
            float halo = (6 + 22 * p + wave * 3);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = r.center.x + side * r.width / 2;
                Quad(mesh, side < 0 ? x - halo : x, y, halo, h, Alpha(tint, p * .34f));
                if (w <= 0) continue;
                float lead = x - side * w;
                float left = Mathf.Min(x, lead);
                Color baseTint = Color.Lerp(shade, tint, .53f + wave * .13f);
                Quad(mesh, left, y, w, h, Alpha(Color.Lerp(baseTint, Color.white, flash), .84f + .16f * fill));
                float shine = Mathf.Min(w, 15 + 12 * Mathf.Sin(p * 12 + i * .14f));
                Quad(mesh, side < 0 ? lead - shine : lead, y, shine, h, Color.Lerp(tint, Color.white, flash));
                float lip = Mathf.Min(w, 5);
                Quad(mesh, side < 0 ? lead - lip : lead, y, lip, h, Color.white);
            }
        }

        // Curving streams of motes converge on the burst point.
        for (int i = 0; i < 46; i++)
        {
            float t = Mathf.InverseLerp(.5f * Noise(i), .95f, p);
            float size = Mathf.Sin(t * Mathf.PI) * (5 + i % 8);
            if (size < 1) continue;
            Vector2 d = Direction(i * 2.4f + 2.1f * t);
            Vector2 at = r.center + Vector2.Scale(d, r.size * (.87f * (1 - t)));
            Spark(mesh, at, size, d.y > 0 ? upper : lower, 1);
        }
    }

    void Burst(VertexHelper mesh, Rect r, float t)
    {
        // Shards start on the compressed card face and scatter along its rays.
        if (t < .39f)
        {
            for (int i = 0; i < 160; i++)
            {
                float u = Mathf.Clamp01(t * (2.6f + Noise(i) * 2));
                if (u >= 1) continue;
                Vector2 offset = new Vector2((i % 10 - 4.5f) * r.width / 10, (i / 10 - 7.5f) * r.height / 16) * .8f;
                Vector2 point = r.center + offset * (1 + u) + Direction(i * 2.4f) * (u * 83);
                Color tint = offset.y > 0 ? upper : lower;
                Pixel(mesh, point, r.width * .081f * (1 - u), Alpha(Color.Lerp(Color.white, tint, u * 3), 1 - u));
            }
        }

        // Expanding double ring and a brief star flash.
        if (t < .32f)
        {
            float u = t / .32f;
            float radius = 320 * u * (2 - u);
            for (int i = 0; i < 144; i++)
            {
                Vector2 d = Direction(i * (Mathf.PI / 72));
                Color c = d.y > 0 ? upper : lower;
                Pixel(mesh, r.center + d * radius, 18 - 10 * u, Alpha(c, (1 - u) * .7f));
                if (i % 2 == 0)
                    Pixel(mesh, r.center + d * radius * .85f, 8, Alpha(Color.white, 1 - u));
            }
            Spark(mesh, r.center, 110 * (1 - u), Color.Lerp(upper, lower, .5f), 1 - u);
        }

        int rays = 48 + tier * 8;
        for (int i = 0; i < rays; i++)
        {
            Vector2 d = Direction(i * 2.39996f);
            float reach = 190 + (140 + 20 * tier) * Noise(i);
            Trail(mesh, r.center, d, reach, t, d.y > 0 ? upper : lower, i, 1);
        }
        // Secondary blooms branch from the rising trails, staggered by rarity.
        for (int k = 0; k < 2 + tier; k++)
        {
            float bloom = .19f + k * .047f;
            float u = (t - bloom) / .56f;
            if (u >= 1) continue;
            Vector2 d = Direction(.68f + k * 2.4f);
            Vector2 at = r.center + d * (192 + k * 18);
            Color tint = k % 2 == 0 ? upper : lower;
            if (u < 0)
            {
                for (int j = 0; j < 10; j++)
                {
                    float travel = (t - j * .009f) / bloom;
                    if (travel <= 0) break;
                    Vector2 point = Vector2.Lerp(r.center, at, travel)
                        + Vector2.up * (120 * travel * (1 - travel));
                    if (j == 0) Spark(mesh, point, 12, tint, 1);
                    else Pixel(mesh, point, 12 - j, Alpha(tint, 1 - j * .1f));
                }
                continue;
            }
            Spark(mesh, at, 32 * (1 - u), tint, 1 - u);
            for (int j = 0; j < 16; j++)
                Trail(mesh, at, Direction(j * Mathf.PI / 8 + k), 75 + 55 * Noise(j + k), u, tint, j, .53f);
        }
    }

    static void Trail(VertexHelper mesh, Vector2 center, Vector2 dir, float reach, float t, Color tint, int i, float scale)
    {
        float fade = 1 - Mathf.InverseLerp(.43f + .04f * (i % 6), 1, t);
        float size = (8 + i % 6) * scale * (1 - .49f * t);
        Vector2 head = center;
        for (int j = 0; j < 9; j++)
        {
            float u = t - j * .014f;
            if (u < 0) break;
            Vector2 point = center + dir * (reach * u * (2 - u)) + Vector2.down * (scale * 164 * u * u);
            if (j == 0) head = point;
            Pixel(mesh, point, size * (1 - .097f * j), Alpha(tint, fade * (1 - .11f * j)));
        }
        if (i % 3 == 0)
            Spark(mesh, head, size * (1.1f + .55f * Mathf.Sin(32 * t + i)), tint, fade);
        else Pixel(mesh, head, size * .53f, Alpha(Color.white, fade));
    }

    static void Spark(VertexHelper mesh, Vector2 at, float size, Color tint, float fade)
    {
        Pixel(mesh, at, size * 2, Alpha(tint, .18f * fade));
        Pixel(mesh, at, size, Alpha(tint, fade));
        Color hot = Alpha(Color.Lerp(tint, Color.white, .82f), fade);
        Quad(mesh, at.x - size * 1.35f, at.y - size * .13f, size * 2.7f, size * .26f, hot);
        Quad(mesh, at.x - size * .13f, at.y - size * 1.6f, size * .26f, size * 3.2f, hot);
        Pixel(mesh, at, size * .55f, Alpha(Color.white, fade));
    }

    static void Pixel(VertexHelper mesh, Vector2 at, float size, Color c)
    {
        Quad(mesh, Mathf.Round(at.x - size / 2), Mathf.Round(at.y - size / 2), size, size, c);
    }

    static void Quad(VertexHelper mesh, float x, float y, float w, float h, Color c)
    {
        int n = mesh.currentVertCount;
        mesh.AddVert(new Vector3(x, y), c, Vector2.zero);
        mesh.AddVert(new Vector3(x, y + h), c, Vector2.up);
        mesh.AddVert(new Vector3(x + w, y + h), c, Vector2.one);
        mesh.AddVert(new Vector3(x + w, y), c, Vector2.right);
        mesh.AddTriangle(n, n + 1, n + 2);
        mesh.AddTriangle(n, n + 2, n + 3);
    }
}
