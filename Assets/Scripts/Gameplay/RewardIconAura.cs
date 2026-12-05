using UnityEngine;
using UnityEngine.UI;

// Hollow, feathered square glow. No light is painted across the icon interior.
public sealed class RewardIconAura : MaskableGraphic
{
    public RewardIconBackdrop owner;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (!owner || !owner.IsAnimating) return;
        var profile = owner.Profile;
        if (!profile || profile.intensity <= 0f) return;
        float pulse = 1f + Mathf.Sin(owner.AnimationTime * profile.auraPulseSpeed) * profile.auraPulse;
        Color tint = owner.color;
        tint.a *= Mathf.Clamp(profile.auraOpacity * Mathf.Sqrt(profile.intensity) * pulse, 0f, .45f);
        Rect inner = rectTransform.rect;
        Rect outer = inner;
        float width = profile.edgeGlowWidth;
        outer.xMin -= width; outer.xMax += width;
        outer.yMin -= width; outer.yMax += width;
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            int n = mesh.currentVertCount;
            Color clear = tint; clear.a = 0f;
            mesh.AddVert(Corner(inner, i), tint, Vector2.zero);
            mesh.AddVert(Corner(outer, i), clear, Vector2.zero);
            mesh.AddVert(Corner(outer, next), clear, Vector2.zero);
            mesh.AddVert(Corner(inner, next), tint, Vector2.zero);
            mesh.AddTriangle(n, n + 1, n + 2);
            mesh.AddTriangle(n, n + 2, n + 3);
        }
    }
    static Vector2 Corner(Rect r, int i) => i == 0 ? new Vector2(r.xMin, r.yMin) :
        i == 1 ? new Vector2(r.xMin, r.yMax) : i == 2 ? new Vector2(r.xMax, r.yMax) : new Vector2(r.xMax, r.yMin);
}
