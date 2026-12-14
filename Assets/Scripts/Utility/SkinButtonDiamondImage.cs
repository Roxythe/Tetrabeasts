using UnityEngine;
using UnityEngine.UI;

// Draw the background as UI geometry so the thumbnail and lock remain upright.
[AddComponentMenu("UI/Skin Button Diamond")]
public sealed class SkinButtonDiamondImage : Image
{
    Color accent;
    SkinButtonDiamondImage trace;
    bool traceOnly;

    public void SetAccent(Color tint)
    {
        accent = tint;
        SetVerticesDirty();
    }

    public void SetTracing(bool selected)
    {
        if (selected && !trace)
        {
            trace = new GameObject("Selected skin light", typeof(RectTransform), typeof(SkinButtonDiamondImage))
                .GetComponent<SkinButtonDiamondImage>();
            trace.traceOnly = true;
            trace.raycastTarget = false;
            var rt = trace.rectTransform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
        if (!trace) return;
        trace.gameObject.SetActive(selected);
        if (selected) trace.transform.SetAsLastSibling();
    }

    void Update()
    {
        if (traceOnly && !canvasRenderer.cull) SetVerticesDirty();
    }

    static Vector2 BorderPoint(Rect rect, float phase)
    {
        float t = Mathf.Repeat(phase, 4f);
        return rect.center + new Vector2(
            (1f - Mathf.Abs(Mathf.Repeat(t + 1f, 4f) - 2f)) * rect.width * .5f,
            (Mathf.Abs(t - 2f) - 1f) * rect.height * .5f);
    }

    static void Glow(VertexHelper mesh, Vector2 p, float radius, Color tint)
    {
        int n = mesh.currentVertCount;
        mesh.AddVert(p, tint, Vector2.zero);
        tint.a = 0;
        mesh.AddVert(p + Vector2.up * radius, tint, Vector2.zero);
        mesh.AddVert(p + Vector2.right * radius, tint, Vector2.zero);
        mesh.AddVert(p + Vector2.down * radius, tint, Vector2.zero);
        mesh.AddVert(p + Vector2.left * radius, tint, Vector2.zero);
        for (int i = 0; i < 4; i++)
            mesh.AddTriangle(n, n + 1 + i, n + 1 + (i + 1) % 4);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        if (!traceOnly)
        {
            // A ring keeps the unselected button's translucent center untinted.
            for (int i = 0; i < 4; i++) mesh.AddVert(BorderPoint(rect, i), color, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
            if (accent.a <= 0) return;
            Rect outer = new Rect(rect.position - Vector2.one * 3, rect.size + Vector2.one * 6);
            for (int i = 0; i < 4; i++)
            {
                mesh.AddVert(BorderPoint(rect, i), accent, Vector2.zero);
                mesh.AddVert(BorderPoint(outer, i), accent, Vector2.zero);
            }
            for (int i = 0; i < 4; i++)
            {
                int a = 4 + i * 2, b = 4 + ((i + 1) % 4) * 2;
                mesh.AddTriangle(a, a + 1, b + 1);
                mesh.AddTriangle(a, b + 1, b);
            }
            return;
        }
        rect = new Rect(rect.position - Vector2.one * 1.5f, rect.size + Vector2.one * 3);
        float phase = Time.unscaledTime * 1.6f;
        for (int i = 7; i >= 0; i--)
            Glow(mesh, BorderPoint(rect, phase - i * .04f), 2.4f, new Color(1f, .74f, .18f, (8 - i) * .1f));
        Vector2 head = BorderPoint(rect, phase);
        Glow(mesh, head, 6f, new Color(1f, .78f, .24f, .85f));
        Glow(mesh, head, 3f, Color.white);
    }
}
