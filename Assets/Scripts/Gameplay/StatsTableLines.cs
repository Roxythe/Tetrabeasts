using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// One mesh behind all the cells, clipped by the same scroll viewport as the text.
public sealed class StatsTableLines : MaskableGraphic
{
    readonly List<(RectTransform cell, bool heading)> rows = new();

    public void ResetRows()
    {
        raycastTarget = false;
        rows.Clear();
        SetVerticesDirty();
    }

    public void AddRow(RectTransform firstCell, bool heading)
    {
        rows.Add((firstCell, heading));
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var grid = GetComponent<GridLayoutGroup>();
        if (!grid) return;
        Color ink = new Color32(49, 30, 17, 170);
        Color glint = new Color32(255, 216, 145, 95);
        float stride = grid.cellSize.x + grid.spacing.x;
        float height = grid.cellSize.y + grid.spacing.y;
        float left = rectTransform.rect.xMin + grid.padding.left - grid.spacing.x / 2;
        float right = rectTransform.rect.xMax - grid.padding.right + grid.spacing.x / 2;
        void Horizontal(float y)
        {
            PixelRect.Draw(mesh, left, y - 1, right - left, 2, ink);
            PixelRect.Draw(mesh, left, y - 2, right - left, 1, glint);
        }
        void Vertical(float x, float y)
        {
            PixelRect.Draw(mesh, x - 1, y, 2, height, ink);
            PixelRect.Draw(mesh, x + 1, y, 1, height, glint);
        }
        foreach (var (cell, heading) in rows)
        {
            if (!cell) continue;
            float top = cell.localPosition.y + cell.rect.yMax + grid.spacing.y / 2;
            float bottom = top - height;
            if (heading)
            {
                PixelRect.Draw(mesh, left, bottom, right - left, height, new Color32(40, 19, 9, 58));
                Horizontal(top);
            }
            Horizontal(bottom);
            Vertical(left, bottom);
            Vertical(left + stride, bottom);
            Vertical(left + 2 * stride, bottom);
            Vertical(right, bottom);
        }
    }
}
