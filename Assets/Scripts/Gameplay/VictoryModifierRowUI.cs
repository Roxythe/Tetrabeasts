using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class VictoryModifierRowUI : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] Image iconImage;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text shadowTitleText;
    [SerializeField] TMP_Text counterText;
    [SerializeField] TMP_Text shadowCounterText;

    void OnValidate()
    {
        AutoWire();
    }

    void Awake()
    {
        AutoWire();
    }

    public void Bind(Sprite icon, string title, string counter, Color titleColor)
    {
        AutoWire();

        if (iconImage)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
            EnsureIconFrame(iconImage, titleColor);
        }

        string localizedTitle = TetrabeastsLocalization.LocalizeText(title ?? string.Empty);

        if (titleText)
        {
            titleText.text = localizedTitle;
            titleText.color = titleColor;
        }

        if (shadowTitleText)
            shadowTitleText.text = localizedTitle;

        if (counterText)
            counterText.text = counter ?? string.Empty;

        if (shadowCounterText)
            shadowCounterText.text = counter ?? string.Empty;
    }

    public static void EnsureIconFrame(Image icon, Color tint)
    {
        if (!icon) return;
        // Inset edges cover the cut sprite pixels instead of enlarging the icon.
        for (int i = 0; i < 4; i++)
        {
            string edgeName = "Result Icon Frame " + i;
            var child = icon.transform.Find(edgeName);
            var edge = child ? child.GetComponent<Image>() : null;
            if (!edge)
            {
                edge = new GameObject(edgeName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                edge.transform.SetParent(icon.transform, false);
            }
            edge.color = new Color(tint.r, tint.g, tint.b, 1f);
            edge.raycastTarget = false;
            var rect = edge.rectTransform;
            rect.anchorMin = i == 1 ? Vector2.up : i == 3 ? Vector2.right : Vector2.zero;
            rect.anchorMax = i == 0 ? Vector2.right : i == 2 ? Vector2.up : Vector2.one;
            rect.pivot = i == 1 ? Vector2.up : i == 3 ? Vector2.right : Vector2.zero;
            rect.sizeDelta = i < 2 ? new Vector2(0, 3) : new Vector2(3, 0);
            rect.anchoredPosition = Vector2.zero;
            rect.SetAsLastSibling();
        }
    }

    void AutoWire()
    {
        if (!iconImage)
            iconImage = FindImage(transform, "iconimage");

        if (!titleText)
            titleText = FindText(transform, "titletext");

        if (!shadowTitleText)
            shadowTitleText = FindText(transform, "shadowtitletext");

        if (!counterText)
            counterText = FindText(transform, "countertext");

        if (!shadowCounterText)
            shadowCounterText = FindText(transform, "shadowcountertext");
    }

    static TMP_Text FindText(Transform rootTransform, string normalizedName)
    {
        var found = FindDescendant(rootTransform, normalizedName, exactMatch: false);
        return found ? found.GetComponent<TMP_Text>() : null;
    }

    static Image FindImage(Transform rootTransform, string normalizedName)
    {
        var found = FindDescendant(rootTransform, normalizedName, exactMatch: false);
        return found ? found.GetComponent<Image>() : null;
    }

    static Transform FindDescendant(Transform current, string normalizedName, bool exactMatch)
    {
        if (!current)
            return null;

        string currentName = NormalizeName(current.name);
        bool matches = exactMatch
            ? currentName == normalizedName
            : currentName.Contains(normalizedName);

        if (matches)
            return current;

        for (int i = 0; i < current.childCount; i++)
        {
            var found = FindDescendant(current.GetChild(i), normalizedName, exactMatch);
            if (found)
                return found;
        }

        return null;
    }

    static string NormalizeName(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var buffer = new char[value.Length];
        int length = 0;

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (!char.IsLetterOrDigit(c))
                continue;

            buffer[length++] = char.ToLowerInvariant(c);
        }

        return new string(buffer, 0, length);
    }
}
