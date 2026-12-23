using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class ComboFireFX : MaskableGraphic
{
    [SerializeField, Min(1)] int showAtCombo = 2;
    [SerializeField, Min(2)] int fullFireAtCombo = 10;

    readonly byte[] pixels = new byte[ComboFlames.Width * ComboFlames.Height];
    int combo;
    float phase;
    float flare;
    float frameTime;
    float Heat => Mathf.InverseLerp(showAtCombo, Mathf.Max(showAtCombo + 1, fullFireAtCombo), combo);

    public void SetCombo(int value)
    {
        if (value == combo) return;
        flare = value > combo ? 1f : 0f;
        combo = value;
        if (combo < showAtCombo) phase = 0;
        frameTime = 0;
        SetVerticesDirty();
    }

    internal bool RoundEnded { get; set; }

    void Update()
    {
        if (combo < showAtCombo) return;
        float dt = RoundEnded ? Time.unscaledDeltaTime : Time.deltaTime;
        phase += dt * (4.2f + Heat * 2);
        frameTime += dt;
        if (frameTime < 1f / 16f) return;
        frameTime %= 1f / 16f;
        flare = Mathf.Max(0f, flare - .25f);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (combo < showAtCombo) return;
        ComboFlames.Draw(pixels, Heat, phase, flare);
        Rect rect = rectTransform.rect;
        float step = Mathf.Min(rect.width / ComboFlames.Width, rect.height / ComboFlames.Height);
        // Batch adjacent pixels of the same shade into a single quad.
        for (int y = 0; y < ComboFlames.Height; y++)
        {
            int row = y * ComboFlames.Width;
            for (int x = 0; x < ComboFlames.Width;)
            {
                int start = x;
                byte shade = pixels[row + x++];
                if (shade == 0) continue;
                while (x < ComboFlames.Width && pixels[row + x] == shade) x++;
                int rgb = ComboFlames.Palette[shade];
                var tint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                float left = rect.xMin + start * step, right = rect.xMin + x * step;
                float bottom = rect.yMin + y * step;
                int i = mesh.currentVertCount;
                mesh.AddVert(new Vector3(left, bottom), tint, Vector2.zero);
                mesh.AddVert(new Vector3(left, bottom + step), tint, Vector2.zero);
                mesh.AddVert(new Vector3(right, bottom + step), tint, Vector2.zero);
                mesh.AddVert(new Vector3(right, bottom), tint, Vector2.zero);
                mesh.AddTriangle(i, i + 1, i + 2);
                mesh.AddTriangle(i, i + 2, i + 3);
            }
        }
    }
}

internal static class ComboFlames
{
    public const int Width = 42, Height = 28;
    public static readonly int[] Palette = { 0, 0x45152a, 0x971d2b, 0xe3371d, 0xff7317, 0xffbe24, 0xffed80 };

    // Local coordinates are in four-unit pixels, measured up from the base of the fire.
    public static void Draw(byte[] pixels, float heat, float t, float flare)
    {
        Array.Clear(pixels, 0, pixels.Length);
        double radius = 10 + 5 * heat;
        double lift = 1 + .16 * flare;
        for (int x = 0; x < Width; x++)
        {
            double u = (x + .5 - Width / 2) / radius;
            if (Math.Abs(u) > 1) continue;
            double bottom = 1.6 + 3 * u * u + .65 * Math.Sin(t + x * .72);
            double top = 6 + heat * 2 + Math.Sin(t + x * .84) + 2 * u * u;
            for (int y = (int)bottom; y <= top; y++)
                pixels[y * Width + x] = (byte)(y < bottom + 1 ? 2 : y < bottom + 2 ? 4 : 5);
        }

        // Keep a crown of staggered flames behind the digits even between side flares.
        for (int i = -6; i <= 6; i++)
        {
            double u = i / 6.0;
            double side = Math.Pow(Math.Abs(u), 1.6);
            double phase = t + i * 2.37;
            double baseY = 3 + 2 * u * u;
            double length = lift * (12 + heat * 8 - side * 2)
                          * (.88 + .24 * Math.Sin(phase) + .10 * Math.Sin(phase * 1.71));
            length = Math.Min(length, Height - 1 - baseY);
            for (int y = (int)baseY; y < Height && y < baseY + length; y++)
            {
                double h = (y - baseY) / length;
                double curl = Math.Sin(phase - h * 6) * (.5 + h * 1.65);
                double center = Width / 2 + u * radius + curl + u * h * .7;
                double half = .22 + (2.2 + heat * .95) * (1 - h);
                int first = Math.Max(1, (int)Math.Floor(center - half));
                int last = Math.Min(Width - 2, (int)Math.Floor(center + half));
                for (int x = first; x <= last; x++)
                {
                    double edge = Math.Abs(x + .5 - center) / half;
                    double fuel = 1 - h * .85 - edge * .47 + heat * .08 + flare * .09;
                    if (Math.Abs(u) < .65) fuel -= .16 * h;
                    byte shade = (byte)(fuel < .1 ? 2 : fuel < .32 ? 3 : fuel < .53 ? 4 : fuel < .8 ? 5 : 6);
                    int index = y * Width + x;
                    if (shade > pixels[index]) pixels[index] = shade;
                }
            }
        }

        // A dark rim keeps the silhouette readable over light and dark scenery.
        for (int i = Width; i < pixels.Length - Width; i++)
            if (pixels[i] == 0 && (pixels[i-1] > 1 || pixels[i+1] > 1 ||
                pixels[i-Width] > 1 || pixels[i+Width] > 1)) pixels[i] = 1;

        for (int i = 0; i < 3 + (int)(heat * 7); i++)
        {
            double age = (t * (.16 + .011 * i) + i * .618) % 1;
            int dir = i % 2 == 0 ? 1 : -1;
            int x = (int)(Width / 2 + dir * (radius - i % 4 * 2) + 2 * Math.Sin(i + age * 6));
            int y = (int)(9 + age * (9 + heat * 9));
            if (pixels[y * Width + x] <= 1)
                pixels[y * Width + x] = (byte)(age < .45 ? 6 : age < .78 ? 4 : 3);
        }
    }
}
