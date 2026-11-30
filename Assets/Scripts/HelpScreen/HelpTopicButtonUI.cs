using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HelpTopicButtonUI : MonoBehaviour
{
    public TMP_Text label;
    public Button button;
    public RectTransform indentRoot; // Assign this to the button's main container
    public float indentPixels = 24f;
    public HelpTopicSO Topic { get; private set; }
    ColorBlock defaultColors;
    bool colorsCached;

    public void SetSelected(bool selected)
    {
        if (!button) return;
        if (!colorsCached) { defaultColors = button.colors; colorsCached = true; }
        var colors = defaultColors;
        if (selected)
        {
            colors.normalColor = new Color(.35f, 1f, .45f, 1f);
            colors.highlightedColor = new Color(.65f, 1f, .7f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.2f, .8f, .3f, 1f);
        }
        button.colors = colors;
    }

    public void SetTopic(HelpTopicSO topic, Action onClick)
    {
        Topic = topic;
        SetSelected(false);
        if (label) label.text = TetrabeastsLocalization.LocalizeText(topic ? topic.title : "(Missing)");

        if (button)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick?.Invoke());
        }

        if (indentRoot)
        {
            // If stretched horizontally, use offsets
            if (indentRoot.anchorMin.x == 0f && indentRoot.anchorMax.x == 1f)
            {
                var min = indentRoot.offsetMin;
                min.x = indentPixels;
                indentRoot.offsetMin = min;
            }
            else
            {
                // Non-stretch fallback
                var p = indentRoot.anchoredPosition;
                indentRoot.anchoredPosition = new Vector2(indentPixels, p.y);
            }
        }
    }
}
