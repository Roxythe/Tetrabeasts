using UnityEngine;
using UnityEngine.UI;

// The preview scene serializes this graphic, so it needs its own matching script asset.
[DisallowMultipleComponent]
public sealed class LoadingScreenVignetteGraphic : MaskableGraphic
{
    Color vignetteColor = Color.black;
    float centerAlpha;
    float edgeAlpha = 0.9f;
    float innerRadius = 0.25f;
    float outerRadius = 1f;
    int subdivisions = 32;

    public void Configure(Color color, float center, float edge, float inner, float outer, int meshSubdivisions)
    {
        vignetteColor = color;
        centerAlpha = Mathf.Clamp01(center);
        edgeAlpha = Mathf.Clamp01(edge);
        innerRadius = Mathf.Clamp01(inner);
        outerRadius = Mathf.Max(innerRadius + 0.001f, outer);
        subdivisions = Mathf.Clamp(meshSubdivisions, 4, 96);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = GetPixelAdjustedRect();
        int steps = Mathf.Max(4, subdivisions);

        for (int y = 0; y <= steps; y++)
        {
            float v = y / (float)steps;
            float py = Mathf.Lerp(rect.yMin, rect.yMax, v);

            for (int x = 0; x <= steps; x++)
            {
                float u = x / (float)steps;
                float px = Mathf.Lerp(rect.xMin, rect.xMax, u);
                float nx = Mathf.Abs(u - 0.5f) * 2f;
                float ny = Mathf.Abs(v - 0.5f) * 2f;
                float radius = Mathf.Sqrt(nx * nx + ny * ny);
                float t = Mathf.InverseLerp(innerRadius, outerRadius, radius);
                t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

                Color vertexColor = vignetteColor;
                vertexColor.a = Mathf.Lerp(centerAlpha, edgeAlpha, t);
                vh.AddVert(new Vector3(px, py, 0f), vertexColor, new Vector2(u, v));
            }
        }

        int rowSize = steps + 1;
        for (int y = 0; y < steps; y++)
        {
            for (int x = 0; x < steps; x++)
            {
                int lowerLeft = y * rowSize + x;
                int lowerRight = lowerLeft + 1;
                int upperLeft = lowerLeft + rowSize;
                int upperRight = upperLeft + 1;

                vh.AddTriangle(lowerLeft, upperLeft, upperRight);
                vh.AddTriangle(lowerLeft, upperRight, lowerRight);
            }
        }
    }
}
