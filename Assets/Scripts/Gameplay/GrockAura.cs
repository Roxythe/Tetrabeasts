using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class GrockAura : MaskableGraphic
{
    float strength, startedAt, endsAt;
    bool activeBuff;

    public static GrockAura Create(Canvas canvas)
    {
        var aura = new GameObject("Grock attack aura", typeof(RectTransform), typeof(GrockAura)).GetComponent<GrockAura>();
        aura.gameObject.layer = canvas.gameObject.layer;
        aura.raycastTarget = false;
        var rt = aura.rectTransform;
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return aura;
    }

    public void Pulse(float remainingSeconds)
    {
        startedAt = Time.time;
        endsAt = startedAt + remainingSeconds;
        activeBuff = true;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        canvasRenderer.SetAlpha(strength);
    }

    public void FadeOut() => activeBuff = false;

    void Update()
    {
        if (activeBuff)
        {
            float elapsed = Time.time - startedAt;
            float remaining = Mathf.Max(0, endsAt - Time.time);
            float pulse = .50f + .25f * Mathf.Sin(elapsed * Mathf.PI * 1.25f);
            // Three deeper fades in the final 2.4 seconds, ending at zero.
            float warning = .40f * (1f - Mathf.Cos(remaining * 2f * Mathf.PI / .8f));
            float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.8f, 2.4f, remaining));
            strength = Mathf.Lerp(pulse, warning, blend) * Mathf.SmoothStep(0, 1, elapsed / .22f);
        }
        else strength = Mathf.MoveTowards(strength, 0, 1.4f * Time.unscaledDeltaTime);
        canvasRenderer.SetAlpha(strength);
        if (!activeBuff && strength <= 0f) gameObject.SetActive(false);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float width = Mathf.Min(r.width, r.height) * .12f;
        for (int ring = 0; ring <= 6; ring++)
        {
            float t = ring / 6f;
            float d = width * t;
            Color tint = new Color(.79f, .53f, 1f, (1f - t) * (1f - t));
            mesh.AddVert(new Vector2(r.xMin + d, r.yMin + d), tint, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMin + d, r.yMax - d), tint, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax - d, r.yMax - d), tint, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax - d, r.yMin + d), tint, Vector2.zero);
            if (ring == 0) continue;
            for (int i = 0; i < 4; i++)
            {
                int a = ring * 4 + i, b = ring * 4 + (i + 1) % 4;
                mesh.AddTriangle(a - 4, b - 4, b);
                mesh.AddTriangle(a - 4, b, a);
            }
        }
    }
}
