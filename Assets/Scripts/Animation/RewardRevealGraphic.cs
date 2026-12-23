using UnityEngine;
using UnityEngine.UI;

// One batched mesh layer of a reward reveal, painted by its RewardRarityReveal.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RewardRevealGraphic : MaskableGraphic
{
    public System.Action<VertexHelper> paint;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        paint?.Invoke(mesh);
    }
}
