using UnityEngine;
using UnityEngine.UI;

public sealed class ModifierIconFrame : MaskableGraphic
{
    public static void Attach(Image icon)
    {
        var frame = icon.GetComponentInChildren<ModifierIconFrame>(true);
        if (!frame && icon.sprite)
        {
            frame = new GameObject("Bronze icon frame", typeof(RectTransform), typeof(ModifierIconFrame))
                .GetComponent<ModifierIconFrame>();
            frame.raycastTarget = false;
            var rt = frame.rectTransform;
            rt.SetParent(icon.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
        if (!frame) return;
        frame.enabled = icon.sprite;
        frame.SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var image = transform.parent.GetComponent<Image>();
        if (!image || !image.sprite) return;
        Rect r = rectTransform.rect;
        if (image.preserveAspect)
        {
            Vector2 size = image.sprite.rect.size;
            size *= Mathf.Min(r.width / size.x, r.height / size.y);
            r = new Rect(r.min + Vector2.Scale(r.size - size, image.rectTransform.pivot), size);
        }

        float p = Mathf.Max(1, Mathf.Round(Mathf.Min(r.width, r.height) / 100f));
        Color dark = new Color32(45, 24, 14, 255);
        Color light = new Color32(255, 218, 126, 255);
        Color bronze = new Color32(174, 101, 42, 255);
        void Edge(float inset, float thickness, Color top, Color bottom)
        {
            float x = r.xMin + inset, y = r.yMin + inset, w = r.width - inset * 2, h = r.height - inset * 2;
            PixelRect.Draw(mesh, x, y, w, thickness, bottom);
            PixelRect.Draw(mesh, x, y + h - thickness, w, thickness, top);
            PixelRect.Draw(mesh, x, y, thickness, h, top);
            PixelRect.Draw(mesh, x + w - thickness, y, thickness, h, bottom);
        }
        Edge(-p, 5*p, dark, dark);
        Edge(0, 3*p, bronze, bronze);
        Edge(0, p, light, new Color32(104, 54, 25, 255));
        Edge(2*p, p, new Color32(104, 54, 25, 255), light);
        for (int i = 0; i < 4; i++)
        {
            float x = (i & 1) == 0 ? r.xMin : r.xMax - 5*p;
            float y = i < 2 ? r.yMin : r.yMax - 5*p;
            PixelRect.Draw(mesh, x, y, 5*p, 5*p, dark);
            PixelRect.Draw(mesh, x+p, y+p, 3*p, 3*p, bronze);
            PixelRect.Draw(mesh, x+p, y+2*p, 2*p, 2*p, light);
        }
    }
}

internal static class PixelRect
{
    public static void Draw(VertexHelper mesh, float x, float y, float width, float height, Color tint)
    {
        int n = mesh.currentVertCount;
        x = Mathf.Round(x);
        y = Mathf.Round(y);
        float right = x + Mathf.Round(width), top = y + Mathf.Round(height);
        mesh.AddVert(new Vector2(x, y), tint, Vector2.zero);
        mesh.AddVert(new Vector2(x, top), tint, Vector2.zero);
        mesh.AddVert(new Vector2(right, top), tint, Vector2.zero);
        mesh.AddVert(new Vector2(right, y), tint, Vector2.zero);
        mesh.AddTriangle(n, n+1, n+2);
        mesh.AddTriangle(n, n+2, n+3);
    }
}
