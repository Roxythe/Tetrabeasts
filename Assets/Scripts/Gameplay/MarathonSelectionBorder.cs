using UnityEngine;
using UnityEngine.UI;

// A constant-width pixel frame with travelling highlights; no stretched sprite sheet.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MarathonSelectionBorder : MaskableGraphic
{
    [Min(1f)] public float thickness = 4f;
    [Min(2f)] public float pixelLength = 8f;
    [Min(0f)] public float pixelsPerSecond = 160f;
    [Min(8f)] public float darkTrailLength = 100f;
    public bool fillRectangle;
    public RectTransform gradientReference;
    float distance;
    bool splitRarity;
    Color lowerColor;
    RectTransform lowerSection;
    public void SetRarities(Color upper, Color lower, RectTransform debuffSection = null)
    {
        color = upper; lowerColor = lower; splitRarity = upper != lower;
        lowerSection = debuffSection;
        SetVerticesDirty();
    }

    protected override void OnEnable() { base.OnEnable(); distance = 0f; }
    void Update()
    {
        if (pixelsPerSecond <= 0f) return;
        distance += Time.unscaledDeltaTime * pixelsPerSecond;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float splitY = lowerSection ? rectTransform.InverseTransformPoint(
            lowerSection.TransformPoint(new Vector3(0, lowerSection.rect.yMax))).y : r.center.y;
        float blendHeight = gradientReference ? gradientReference.rect.height : r.height;
        Color RarityTint(float y) => splitRarity ? Color.Lerp(lowerColor, color,
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(splitY - blendHeight * .12f, splitY + blendHeight * .12f, y))) : color;
        if (fillRectangle)
        {
            mesh.AddVert(new Vector3(r.xMin, r.yMin), RarityTint(r.yMin), Vector2.zero);
            mesh.AddVert(new Vector3(r.xMin, r.yMax), RarityTint(r.yMax), Vector2.up);
            mesh.AddVert(new Vector3(r.xMax, r.yMax), RarityTint(r.yMax), Vector2.one);
            mesh.AddVert(new Vector3(r.xMax, r.yMin), RarityTint(r.yMin), Vector2.right);
            mesh.AddTriangle(0,1,2); mesh.AddTriangle(0,2,3); return;
        }
        // Some reward layouts stretch their entire button non-uniformly. Work in
        // equal visual units on both axes, then convert the mesh back to local space.
        float scaleX = rectTransform.TransformVector(Vector3.right).magnitude;
        float scaleY = rectTransform.TransformVector(Vector3.up).magnitude;
        float reference = Mathf.Max(.0001f, Mathf.Max(scaleX, scaleY));
        scaleX = Mathf.Max(.0001f, scaleX / reference);
        scaleY = Mathf.Max(.0001f, scaleY / reference);
        float width = r.width * scaleX, height = r.height * scaleY;
        float edge = Mathf.Min(thickness, Mathf.Min(width, height) * .5f);
        float edgeX = edge / scaleX, edgeY = edge / scaleY;
        float perimeter = 2f * (width + height);
        if (perimeter <= 0f) return;
        float along = 0f;
        for (int side = 0; side < 4; side++)
        {
            bool horizontal = (side & 1) == 0;
            float length = horizontal ? width : height;
            for (float start = 0f; start < length; start += Mathf.Max(2f, pixelLength))
            {
                float span = Mathf.Min(Mathf.Max(2f, pixelLength), length - start);
                // The tail follows (rather than precedes) the moving head.
                float phase = Mathf.Repeat(distance - along - start, perimeter * .5f);
                float trailLength = Mathf.Min(100f, perimeter * .23f);
                Rect segment;
                if (side == 0) segment = new Rect(r.xMin + start / scaleX, r.yMax - edgeY, span / scaleX, edgeY);
                else if (side == 2) segment = new Rect(r.xMax - (start + span) / scaleX, r.yMin, span / scaleX, edgeY);
                else
                {
                    float bottom = side == 3 ? r.yMin + start / scaleY : r.yMax - (start + span) / scaleY;
                    float top = Mathf.Min(bottom + span / scaleY, r.yMax - edgeY);
                    bottom = Mathf.Max(bottom, r.yMin + edgeY);
                    segment = new Rect(side == 1 ? r.xMax - edgeX : r.xMin, bottom, edgeX, Mathf.Max(0, top - bottom));
                }
                Color Tint(float y)
                {
                    Color rarity = RarityTint(y);
                    if (pixelsPerSecond <= 0f) return rarity;
                    if (phase < trailLength)
                        return Color.Lerp(VibrantTint(rarity), rarity, Mathf.SmoothStep(0, 1, phase / trailLength));
                    // A longer shaded wake separates the moving streak from the
                    // base frame. Both head and wake use the full frame width.
                    float wake = (phase - trailLength) / Mathf.Min(Mathf.Max(8f, darkTrailLength), perimeter * .22f);
                    return wake < 1f ? Color.Lerp(new Color(rarity.r * .06f, rarity.g * .06f, rarity.b * .06f, rarity.a),
                        rarity, Mathf.SmoothStep(0, 1, wake)) : rarity;
                }
                int index = mesh.currentVertCount;
                mesh.AddVert(new Vector3(segment.xMin, segment.yMin), Tint(segment.yMin), Vector2.zero);
                mesh.AddVert(new Vector3(segment.xMin, segment.yMax), Tint(segment.yMax), Vector2.up);
                mesh.AddVert(new Vector3(segment.xMax, segment.yMax), Tint(segment.yMax), Vector2.one);
                mesh.AddVert(new Vector3(segment.xMax, segment.yMin), Tint(segment.yMin), Vector2.right);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index, index + 2, index + 3);
            }
            along += length;
        }

    }

    public static Color VibrantTint(Color rarity)
    {
        Color.RGBToHSV(rarity, out float hue, out float saturation, out _);
        Color result = Color.HSVToRGB(hue, saturation * .62f, 1f);
        result.a = rarity.a;
        return result;
    }
}
