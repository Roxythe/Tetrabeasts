using TMPro;
using UnityEngine;

// Separate TMP geometry gives an opaque shadow even on fonts without an underlay material.
public sealed class TMPLabelShadow : MonoBehaviour
{
    public TMP_Text shadow;
    TMP_Text source;

    public static void EnsurePreview(TMP_Text label)
    {
        if (!label || label.GetComponent<TMPLabelShadow>()) return;
        // Match wrapping, spacing and the font material of the authored label.
        var copy = Instantiate(label, label.transform.parent, false);
        copy.name = label.name + " Shadow";
        copy.rectTransform.SetSiblingIndex(label.transform.GetSiblingIndex());
        copy.rectTransform.anchoredPosition += new Vector2(2, -2);
        copy.enableVertexGradient = false;
        copy.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
        var link = label.gameObject.AddComponent<TMPLabelShadow>();
        link.shadow = copy;
        link.Sync();
    }

    void OnEnable() => Sync();
    void OnDisable() { if (shadow) shadow.gameObject.SetActive(false); }
    void LateUpdate() => Sync();
    public void Sync()
    {
        if (!source) source = GetComponent<TMP_Text>();
        if (!source || !shadow) return;
        shadow.text = source.text; shadow.font = source.font;
        shadow.fontSize = source.fontSize; shadow.fontStyle = source.fontStyle;
        shadow.enableAutoSizing = source.enableAutoSizing;
        shadow.fontSizeMin = source.fontSizeMin; shadow.fontSizeMax = source.fontSizeMax;
        shadow.alignment = source.alignment; shadow.margin = source.margin;
        shadow.color = Color.black; shadow.overrideColorTags = true; shadow.raycastTarget = false;
        shadow.gameObject.SetActive(source.gameObject.activeSelf);
    }
}
