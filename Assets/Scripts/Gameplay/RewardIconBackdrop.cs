using UnityEngine;
using UnityEngine.UI;

// The plate sits behind the icon; the rarity-specific celebration sits above it.
[ExecuteAlways]
public sealed class RewardIconBackdrop : MaskableGraphic
{
    public RectTransform icon;
    public Color plateColor = new Color(.025f, .035f, .055f, 1);
    [Min(0f)] public float padding = 6f;
    public RunModRarity rarity;
    public bool isDebuff;
    public Image plate;
    public RewardIconAura aura;
    [Tooltip("Shared with gameplay. Edit this asset's Intensity and Aura controls to tune this rarity/polarity everywhere.")]
    public RewardIconAnimationProfile animationProfile;
    [Header("Animation preview")]
    [Tooltip("Loop without hovering. Intended for the standalone animation prefabs.")]
    public bool previewAnimation;
    [Min(0f)] public float animationSpeed = 1f;
    bool highlighted;
    float clock;
    float highlightStart;
    public bool IsAnimating => highlighted || previewAnimation;
    public float AnimationTime => clock;
    public RewardIconAnimationProfile Profile => animationProfile ? animationProfile : RewardIconAnimationProfile.For(rarity, isDebuff);
    public void SetHighlighted(bool value)
    {
        if (highlighted == value) return;
        highlighted = value; if (value) highlightStart = clock;
        DirtyAnimation();
    }
    public static RewardIconBackdrop Attach(Image image, Color rarity)
    {
        string name = image.name + " Animated Backdrop";
        var existing = image.transform.parent.Find(name);
        var view = existing ? existing.GetComponent<RewardIconBackdrop>() : null;
        if (!view)
        {
            view = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RewardIconBackdrop)).GetComponent<RewardIconBackdrop>();
            view.transform.SetParent(image.transform.parent, false);
        }
        view.icon = image.rectTransform; view.color = rarity; view.raycastTarget = false;
        var plateObject = image.transform.parent.Find(image.name + " Dark Plate");
        view.plate = plateObject ? plateObject.GetComponent<Image>() : null;
        if (!view.plate)
        {
            view.plate = new GameObject(image.name + " Dark Plate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            view.plate.transform.SetParent(image.transform.parent, false);
        }
        view.plate.color = view.plateColor; view.plate.raycastTarget = false;
        var auraObject = image.transform.parent.Find(image.name + " Rarity Aura");
        view.aura = auraObject ? auraObject.GetComponent<RewardIconAura>() : null;
        if (!view.aura)
        {
            view.aura = new GameObject(image.name + " Rarity Aura", typeof(RectTransform), typeof(CanvasRenderer), typeof(RewardIconAura)).GetComponent<RewardIconAura>();
            view.aura.transform.SetParent(image.transform.parent, false);
        }
        view.aura.owner = view; view.aura.raycastTarget = false;
        // The old gold sprite frame covered this rarity-colored frame.
        // Marathon cards and the standard option buttons name theirs differently.
        foreach (var title in new[] { "Icon Border", "IconBorder_Image" })
        {
            var oldBorder = image.transform.parent.Find(title);
            if (oldBorder) oldBorder.gameObject.SetActive(false);
        }
        view.Fit();
        PlaceBefore(view.aura.transform, image.transform);
        PlaceBefore(view.plate.transform, image.transform);
        view.transform.SetAsLastSibling();
        view.SetAllDirty();
        return view;
    }
    void DirtyAnimation() { SetVerticesDirty(); if (aura) aura.SetVerticesDirty(); }
    static void PlaceBefore(Transform item, Transform target)
    {
        int index = target.GetSiblingIndex();
        if (item.GetSiblingIndex() < index) index--;
        item.SetSiblingIndex(index);
    }
    void Update() { Fit(); if (IsAnimating && Application.isPlaying) { clock += Time.unscaledDeltaTime * animationSpeed; DirtyAnimation(); } }
#if UNITY_EDITOR
    double lastEditorTime;
    protected override void OnEnable()
    {
        base.OnEnable(); lastEditorTime = UnityEditor.EditorApplication.timeSinceStartup;
        UnityEditor.EditorApplication.update += PreviewTick;
    }
    protected override void OnDisable()
    {
        UnityEditor.EditorApplication.update -= PreviewTick;
        base.OnDisable();
    }
    void PreviewTick()
    {
        double now = UnityEditor.EditorApplication.timeSinceStartup;
        if (Application.isPlaying || !previewAnimation) { lastEditorTime = now; return; }
        if (now - lastEditorTime < 1d / 30d) return;
        clock += (float)System.Math.Min(.1d, now - lastEditorTime) * animationSpeed;
        lastEditorTime = now; Fit(); DirtyAnimation();
        UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        UnityEditor.SceneView.RepaintAll();
    }
#endif
    void Fit()
    {
        if (!icon) return;
        rectTransform.anchorMin = icon.anchorMin; rectTransform.anchorMax = icon.anchorMax;
        rectTransform.pivot = icon.pivot; rectTransform.anchoredPosition = icon.anchoredPosition;
        rectTransform.sizeDelta = icon.sizeDelta + Vector2.one * padding * 2;
        rectTransform.localScale = icon.localScale;
        if (plate)
        {
            var r = plate.rectTransform;
            r.anchorMin = rectTransform.anchorMin; r.anchorMax = rectTransform.anchorMax;
            r.pivot = rectTransform.pivot; r.anchoredPosition = rectTransform.anchoredPosition;
            r.sizeDelta = rectTransform.sizeDelta; r.localScale = rectTransform.localScale;
        }
        if (aura)
        {
            // Repair older preview prefabs too, without reordering correct hierarchies.
            if (aura.transform.GetSiblingIndex() > (plate ? plate.transform : icon).GetSiblingIndex())
                PlaceBefore(aura.transform, plate ? plate.transform : icon);
            var r = aura.rectTransform;
            r.anchorMin = rectTransform.anchorMin; r.anchorMax = rectTransform.anchorMax;
            r.pivot = rectTransform.pivot; r.anchoredPosition = rectTransform.anchoredPosition;
            r.sizeDelta = rectTransform.sizeDelta; r.localScale = rectTransform.localScale;
        }
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        var profile = Profile;
        float strength = profile ? Mathf.Clamp(profile.intensity, 0, 4) : 1;
        bool animate = IsAnimating && strength > 0;
        Color frame = color;
        frame.a *= animate ? .85f + .15f * Mathf.Sin(clock * 3) : 1;
        const float edge = 2f;
        FloorAmbientVfx.Quad(mesh, new Vector2(rect.center.x, rect.yMin + edge), new Vector2(rect.width - edge * 2, edge), frame);
        FloorAmbientVfx.Quad(mesh, new Vector2(rect.center.x, rect.yMax - edge), new Vector2(rect.width - edge * 2, edge), frame);
        FloorAmbientVfx.Quad(mesh, new Vector2(rect.xMin + edge, rect.center.y), new Vector2(edge, rect.height - edge * 2), frame);
        FloorAmbientVfx.Quad(mesh, new Vector2(rect.xMax - edge, rect.center.y), new Vector2(edge, rect.height - edge * 2), frame);
        if (!animate) return;

        // Two opposing glints slide around the frame.
        float width = Mathf.Max(1f, rect.width - edge * 2);
        float height = Mathf.Max(1f, rect.height - edge * 2);
        float perimeter = 2f * (width + height);
        float circuitSize = (profile ? profile.circuitPixelSize : 3f) * Mathf.Sqrt(strength);
        // Allow the longer Inspector range while keeping the opposing wakes apart.
        float trailLength = Mathf.Min(perimeter * .45f, (profile ? profile.circuitTrailLength : 38f) * Mathf.Sqrt(strength));
        Color circuitBright = MarathonSelectionBorder.VibrantTint(color);
        for (int i = 0; i < 2; i++)
        {
            float d = Mathf.Repeat(clock * (profile ? profile.circuitCyclesPerSecond : .16f) + i * .5f, 1f) * perimeter;
            for (float tail = trailLength; tail > 0; tail -= 3f)
            {
                float energy = 1f - tail / Mathf.Max(1, trailLength);
                // The glint fades out at the front as well as along its wake.
                energy *= Mathf.Clamp01(tail / (trailLength * .4f));
                Vector2 a = CircuitPoint(d - tail), b = CircuitPoint(d - Mathf.Max(0, tail - 3f));
                Color tint = Color.Lerp(color, circuitBright, energy);
                tint.a *= energy * .2f;
                Line(mesh, a, b, circuitSize * (1 + energy * 2), tint);
                tint.a = color.a * energy;
                Line(mesh, a, b, circuitSize * (.3f + energy * .8f), tint);
            }
        }

        Vector2 CircuitPoint(float d)
        {
            d = Mathf.Repeat(d, perimeter);
            if (d < width) return new Vector2(rect.xMin + edge + d, rect.yMax - edge);
            if ((d -= width) < height) return new Vector2(rect.xMax - edge, rect.yMax - edge - d);
            if ((d -= height) < width) return new Vector2(rect.xMax - edge - d, rect.yMin + edge);
            return new Vector2(rect.xMin + edge, rect.yMin + edge + d - width);
        }

        // A royal trim for buffs, dripping cursed slime for debuffs. The shared profile
        // controls strength.
        int count = Mathf.Clamp(Mathf.RoundToInt((profile ? profile.particleCount : 9) * strength), 1, 64);
        float speed = profile ? profile.cyclesPerSecond : .65f;
        float travel = (profile ? profile.travelDistance : 16) * Mathf.Sqrt(strength);
        // Spread from the frame when highlighted instead of popping in.
        float spreadSeconds = isDebuff ? .45f : .35f;
        float spread = previewAnimation ? 1f : Mathf.SmoothStep(0, 1, (clock - highlightStart) / spreadSeconds);
        if (isDebuff) RewardCurseOoze.Draw(mesh, rect, color, clock, spread, rarity, count, speed, travel);
        else RewardRoyalTrim.Draw(mesh, rect, color, clock, spread, rarity, count, speed, travel);
    }
    static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 d = b-a; if (d.sqrMagnitude < .001f) return;
        Vector2 normal = new Vector2(-d.y,d.x).normalized * width * .5f;
        int n = mesh.currentVertCount;
        mesh.AddVert(a-normal,color,Vector2.zero); mesh.AddVert(a+normal,color,Vector2.zero);
        mesh.AddVert(b+normal,color,Vector2.zero); mesh.AddVert(b-normal,color,Vector2.zero);
        mesh.AddTriangle(n,n+1,n+2); mesh.AddTriangle(n,n+2,n+3);
    }
}
