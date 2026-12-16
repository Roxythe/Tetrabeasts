using UnityEngine;
using UnityEngine.UI;

// Outline duplicates the entire image, obscuring the artwork behind transparent panels.
public sealed class TooltipBorder : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive()) return;
        Rect r = graphic.rectTransform.rect;
        Color bronze = new Color(.55f, .44f, .25f);
        const float edge = 2f;
        PixelRect.Draw(mesh, r.xMin - edge, r.yMin - edge, r.width + 2 * edge, edge, bronze);
        PixelRect.Draw(mesh, r.xMin - edge, r.yMax, r.width + 2 * edge, edge, bronze);
        PixelRect.Draw(mesh, r.xMin - edge, r.yMin, edge, r.height, bronze);
        PixelRect.Draw(mesh, r.xMax, r.yMin, edge, r.height, bronze);
    }
}
