using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class MarathonSummaryEmbers : MaskableGraphic
{
    float seconds;

    public void Sample(float time)
    {
        seconds = time;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        // Leave the sunset visible on the right and shade the receipt on the left.
        Color shade = new Color(.045f, .015f, .09f, .84f);
        Color dusk = new Color(.09f, .025f, .13f, .27f);
        mesh.AddVert(new Vector3(r.xMin, r.yMin), shade, Vector2.zero);
        mesh.AddVert(new Vector3(r.xMin, r.yMax), shade, Vector2.up);
        mesh.AddVert(new Vector3(r.xMax, r.yMax), dusk, Vector2.one);
        mesh.AddVert(new Vector3(r.xMax, r.yMin), dusk, Vector2.right);
        mesh.AddTriangle(0, 1, 2);
        mesh.AddTriangle(0, 2, 3);

        for (int i = 0; i < 52; i++)
        {
            float phase = Mathf.Repeat(i * .618f + seconds * (.09f + .018f * (i % 5)), 1);
            float x = Mathf.Lerp(r.xMin, r.xMax, .48f + (i * 37 % 100) * .0048f);
            x += Mathf.Sin(i + seconds * 1.7f) * r.width * .018f;
            float y = Mathf.Lerp(r.yMin + 6, r.yMax - 6, phase);
            float glow = Mathf.Sin(phase * Mathf.PI) * (.65f + .3f * Mathf.Sin(i + seconds * 5));
            float size = 1 + i % 3;
            Pixel(mesh, x, y, size * 2, new Color(1, .23f, .04f, glow * .36f));
            Pixel(mesh, x, y, size, new Color(1, .78f, .28f, glow));
        }
    }

    static void Pixel(VertexHelper mesh, float x, float y, float size, Color c)
    {
        int n = mesh.currentVertCount;
        mesh.AddVert(new Vector3(x - size, y - size), c, Vector2.zero);
        mesh.AddVert(new Vector3(x - size, y + size), c, Vector2.up);
        mesh.AddVert(new Vector3(x + size, y + size), c, Vector2.one);
        mesh.AddVert(new Vector3(x + size, y - size), c, Vector2.right);
        mesh.AddTriangle(n, n + 1, n + 2);
        mesh.AddTriangle(n, n + 2, n + 3);
    }
}
