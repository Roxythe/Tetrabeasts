using UnityEngine;
using UnityEngine.UI;

// The border around a reward card, drawn in square pixel-art cells. With no speed it is a
// still bevelled frame in the rarity colors; animated, it becomes the rope and slime trim.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MarathonSelectionBorder : MaskableGraphic
{
    [Min(1f)] public float thickness = 4f;
    [Tooltip("Size of one square pixel-art cell. Thickness rounds to whole cells.")]
    [Min(2f)] public float cellSize = 4f;
    [Tooltip("0 is a still frame. 160 plays the rope and slime at normal speed.")]
    [Min(0f)] public float pixelsPerSecond = 160f;
    [Tooltip("Room under the card for slime to drip into.")]
    [Min(0f)] public float dripRoom = 44f;
    [Tooltip("Slime all the way around. Cards with separate buff and debuff sections ignore this.")]
    public bool isDebuff;

    const float NormalSpeed = 160f;
    // Build-up when the border appears. The same timing as the effects around the icons.
    const float RopeSeconds = .35f, SlimeSeconds = .45f;
    const int BlendSteps = 12;
    // How bright each part of the still bevel is, as a share of the rarity color.
    const float Shade = .48f, Body = .78f, Lit = 1f;

    float distance;
    int drawnStep;
    float drawnSeconds;
    bool splitRarity;
    Color lowerColor;
    // Set for cards with a header, a buff and a debuff section: dividers fill the gaps.
    RectTransform headerSection, buffSection, debuffSection;
    public void SetRarities(Color upper, Color lower, RectTransform header = null, RectTransform buff = null, RectTransform debuff = null)
    {
        color = upper; lowerColor = lower; splitRarity = upper != lower;
        headerSection = header; buffSection = buff; debuffSection = debuff;
        SetVerticesDirty();
    }

    float LocalY(RectTransform section, float y) =>
        rectTransform.InverseTransformPoint(section.TransformPoint(new Vector3(0, y))).y;

    float Seconds => distance / NormalSpeed;
    // Outside play mode the border always shows complete.
    float BuiltUp(float duration) => Application.isPlaying ? Mathf.SmoothStep(0f, 1f, Seconds / duration) : 1f;
    int Step => Mathf.FloorToInt(Seconds * RewardCardTrim.StepsPerSecond);
    protected override void OnEnable() { base.OnEnable(); distance = drawnSeconds = 0f; drawnStep = 0; }
    void Update()
    {
        if (pixelsPerSecond <= 0f) return;
        distance += Time.unscaledDeltaTime * pixelsPerSecond;
        // Every frame while building up, then only when the pixel art takes a step.
        bool building = drawnSeconds < SlimeSeconds;
        if (Step == drawnStep && !building) return;
        drawnSeconds = Seconds;
        drawnStep = Step;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 0f || r.height <= 0f) return;
        bool sections = headerSection && buffSection && debuffSection;
        float headerBottom = 0f, buffTop = 0f, buffBottom = 0f, debuffTop = 0f;
        if (sections)
        {
            headerBottom = LocalY(headerSection, headerSection.rect.yMin); buffTop = LocalY(buffSection, buffSection.rect.yMax);
            buffBottom = LocalY(buffSection, buffSection.rect.yMin); debuffTop = LocalY(debuffSection, debuffSection.rect.yMax);
        }
        float splitY = sections ? (buffBottom + debuffTop) * .5f : r.center.y;
        float blend = r.height * .12f;

        // Some reward layouts stretch their entire button non-uniformly. Size the grid
        // in equal visual units on both axes so the cells stay square on screen.
        float cell = Mathf.Max(2f, cellSize);
        float scaleX = rectTransform.TransformVector(Vector3.right).magnitude;
        float scaleY = rectTransform.TransformVector(Vector3.up).magnitude;
        float reference = Mathf.Max(.0001f, Mathf.Max(scaleX, scaleY));
        int columns = Mathf.Max(1, Mathf.RoundToInt(r.width * Mathf.Max(.0001f, scaleX / reference) / cell));
        int rows = Mathf.Max(1, Mathf.RoundToInt(r.height * Mathf.Max(.0001f, scaleY / reference) / cell));
        Vector2 step = new Vector2(r.width / columns, r.height / rows);
        int depth = Mathf.Clamp(Mathf.RoundToInt(thickness / cell), 1, Mathf.Max(1, Mathf.Min(columns, rows) / 2));

        if (pixelsPerSecond > 0f)
        {
            int split = isDebuff ? rows : 0, header = -1;
            if (sections)
            {
                // High in the gap: the slime frame's own top bar needs the space below the rope.
                split = Mathf.Clamp(Mathf.RoundToInt((splitY + 6.75f - r.yMin) / step.y - depth * .5f), 0, rows);
                header = Mathf.RoundToInt(((headerBottom + buffTop) * .5f - r.yMin) / step.y - .5f);
            }
            RewardCardTrim.Draw(mesh, r, columns, rows, depth, split, header, Mathf.RoundToInt(dripRoom / cell), color, lowerColor, Step,
                BuiltUp(RopeSeconds), BuiltUp(SlimeSeconds));
            return;
        }

        for (int inward = 0; inward < depth; inward++)
        {
            // Skipping the outermost corner cell rounds the frame off.
            int trim = depth > 1 && inward == 0 ? 1 : inward;
            // A raised bar lit from the top left.
            float lit = depth == 1 ? Body : inward == 0 ? Lit : inward == depth - 1 ? Shade : Body;
            float unlit = depth == 1 ? Body : inward == 0 ? Shade : inward == depth - 1 ? Lit : Body;
            AddBar(trim, rows - 1 - inward, columns - trim, rows - inward, lit);
            AddSide(columns - 1 - inward, inward, unlit);
            AddBar(trim, inward, columns - trim, inward + 1, unlit);
            AddSide(inward, inward, lit);
        }

        if (sections)
        {
            AddDivider(buffTop, headerBottom, BlendSteps);
            AddDivider(debuffTop, buffBottom, Mix(splitY));
        }

        // The same bevel as the frame, running between its inner edges.
        void AddDivider(float bottom, float top, int mix)
        {
            float left = r.xMin + depth * step.x, right = r.xMax - depth * step.x, middle = (bottom + top) * .5f;
            AddQuad(left, middle, right, top, mix, Body);
            AddQuad(left, bottom, right, middle, mix, Shade);
        }

        // Splits a side into one quad per blend step.
        void AddSide(int x, int inward, float brightness)
        {
            int start = inward + 1, end = rows - 1 - inward;
            for (int y = start + 1; y <= end; y++)
            {
                if (y < end && RowMix(y) == RowMix(start)) continue;
                AddBar(x, start, x + 1, y, brightness);
                start = y;
            }
        }

        void AddBar(int left, int bottom, int right, int top, float brightness) =>
            AddQuad(r.xMin + left * step.x, r.yMin + bottom * step.y, r.xMin + right * step.x, r.yMin + top * step.y, RowMix(bottom), brightness);

        void AddQuad(float left, float bottom, float right, float top, int mix, float brightness)
        {
            Color tint = splitRarity ? Color.Lerp(lowerColor, color, (float)mix / BlendSteps) : color;
            tint = new Color(tint.r * brightness, tint.g * brightness, tint.b * brightness, tint.a);
            FloorAmbientVfx.Quad(mesh, new Vector2((left + right) * .5f, (bottom + top) * .5f), new Vector2(right - left, top - bottom), tint);
        }

        int RowMix(int row) => Mix(r.yMin + (row + .5f) * step.y);

        // 0 is the lower rarity, BlendSteps the upper one.
        int Mix(float height) => !splitRarity ? BlendSteps : Mathf.RoundToInt(BlendSteps *
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(splitY - blend, splitY + blend, height)));
    }

    public static Color VibrantTint(Color rarity)
    {
        Color.RGBToHSV(rarity, out float hue, out float saturation, out _);
        Color result = Color.HSVToRGB(hue, saturation * .62f, 1f);
        result.a = rarity.a;
        return result;
    }
}
