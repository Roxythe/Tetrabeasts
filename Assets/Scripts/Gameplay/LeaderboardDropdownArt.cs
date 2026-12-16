using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Keep TMP's list, navigation, fade and selection logic. Draw on its existing Images
// so the check still follows Toggle.graphic and the list stays inside its mask.
public sealed class LeaderboardDropdownArt : BaseMeshEffect
{
    enum Part { Plaque, Arrow, Row, Check }
    [SerializeField] Part part;
    [SerializeField] bool mainMenu;
    [SerializeField] TMP_Dropdown dropdown;
    [SerializeField] Toggle toggle;
    [SerializeField] TMP_Text label;
    bool selected, focused;

    static readonly Color32 Ink = new(29, 14, 10, 255);
    static readonly Color32 Gold = new(255, 210, 81, 255);
    static readonly Color32 Brass = new(174, 99, 34, 255);
    static readonly Color32 Cream = new(255, 234, 189, 255);

    static readonly Color32 Plum = new(38, 17, 64, 255);
    static readonly Color32 Violet = new(108, 55, 164, 255);
    static readonly Color32 Lavender = new(199, 159, 255, 255);
    static readonly Color32 Sunset = new(226, 140, 65, 255);
    static readonly Color32 ScoreYellow = new(255, 231, 38, 255);

    public static void Apply(TMP_Dropdown menu, bool mainMenu = false)
    {
        if (!menu || !menu.template || menu.GetComponent<LeaderboardDropdownArt>()) return;
        var item = menu.template.GetComponentInChildren<Toggle>(true);
        var arrow = menu.transform.Find("Arrow");
        if (!item || !arrow) return;

        menu.alphaFadeSpeed = .14f;
        var colors = menu.colors;
        colors.normalColor = mainMenu ? new Color(.9f, .9f, 1f) : new Color(.93f, .89f, .86f);
        colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = mainMenu ? new Color(.74f, .69f, .9f) : new Color(.8f, .73f, .65f);
        menu.colors = colors;
        Attach(menu.image, Part.Plaque, mainMenu);
        Attach(arrow.GetComponent<Image>(), Part.Arrow, mainMenu).dropdown = menu;
        arrow.GetComponent<RectTransform>().anchoredPosition = new Vector2(-22, 0);
        StyleLabel(menu.captionText, 12, 34, mainMenu ? Color.white : Gold);

        menu.template.GetComponent<Image>().color = mainMenu ? Plum : Ink;
        menu.template.anchoredPosition = new Vector2(0, -2);
        var content = menu.template.GetComponent<ScrollRect>().content;
        const float rowHeight = 42;
        ((RectTransform)item.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight + 4);
        menu.template.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight * menu.options.Count + 4);
        item.transition = Selectable.Transition.None;
        item.toggleTransition = Toggle.ToggleTransition.None;
        // TMP checks the clicked row but leaves the previous one on during the fade.
        // Only the live options are active. The source and cloned templates are hidden.
        menu.onValueChanged.AddListener(index =>
        {
            var options = menu.GetComponentsInChildren<Toggle>();
            for (int i = 0; i < options.Length; i++)
                options[i].SetIsOnWithoutNotify(i == index);
        });
        var row = Attach(item.image, Part.Row, mainMenu);
        row.toggle = item;
        row.label = menu.itemText;
        StyleLabel(menu.itemText, 36, 8, mainMenu ? Color.white : Cream);
        Attach((Image)item.graphic, Part.Check, mainMenu);
        item.graphic.rectTransform.anchoredPosition = new Vector2(19, 0);
        item.graphic.rectTransform.sizeDelta = new Vector2(26, 26);
    }

    static void StyleLabel(TMP_Text text, int left, int right, Color tint)
    {
        text.rectTransform.offsetMin = new Vector2(left, 3);
        text.rectTransform.offsetMax = new Vector2(-right, -3);
        text.alignment = TextAlignmentOptions.Center;
        text.color = tint;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.fontSizeMin = 14;
        text.fontSizeMax = 28;
        text.enableAutoSizing = true;
        text.raycastTarget = false;
        TMPLabelShadow.EnsurePreview(text);
    }

    static LeaderboardDropdownArt Attach(Image image, Part part, bool mainMenu)
    {
        image.sprite = null;
        image.type = Image.Type.Simple;
        image.color = Color.white;
        var art = image.gameObject.AddComponent<LeaderboardDropdownArt>();
        art.part = part;
        art.mainMenu = mainMenu;
        return art;
    }

    void LateUpdate()
    {
        if (part == Part.Arrow && dropdown)
        {
            var target = Quaternion.Euler(0, 0, dropdown.IsExpanded ? 180 : 0);
            if (transform.localRotation != target)
                transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, 1440f * Time.unscaledDeltaTime);
        }
        if (part != Part.Row || !toggle) return;
        // TMP selects the hovered item for both pointer and keyboard navigation.
        bool focus = EventSystem.current && EventSystem.current.currentSelectedGameObject == toggle.gameObject;
        if (selected == toggle.isOn && focus == focused) return;
        selected = toggle.isOn;
        focused = focus;
        if (!mainMenu)
            label.color = selected ? new Color32(255, 230, 60, 255) : focused ? Color.white : Cream;
        graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive()) return;
        mesh.Clear();
        Rect r = graphic.rectTransform.rect;
        float w = r.width, h = r.height;
        void Box(float x, float y, float width, float height, Color color) =>
            PixelRect.Draw(mesh, r.xMin + x, r.yMin + y, width, height, color);

        if (part == Part.Check || part == Part.Arrow)
        {
            // Outline first, then fill the stepped strokes.
            bool check = part == Part.Check;
            for (int outline = 2; outline >= 0; outline -= 2)
            for (int i = -4; i <= 4; i++)
            {
                float y = check ? Mathf.Abs(i + 1) * 2 - 5 : Mathf.Abs(i) * 2 - 4;
                Box(w / 2 + i * 2 - 2 - outline, h / 2 + y - 2 - outline,
                    4 + 2 * outline, 4 + 2 * outline,
                    outline > 0 ? Color.black : mainMenu ? ScoreYellow : check ? new Color32(107, 255, 57, 255) : Gold);
            }
            return;
        }

        bool plaque = part == Part.Plaque;
        if (mainMenu)
        {
            // Echo the leaderboard rows and header, with stepped edges like the menu buttons.
            Color32 fill = selected ? Sunset : focused ? new Color32(145, 78, 213, 255) : Violet;
            Box(0, 0, w, h, Plum);
            Box(2, 2, w - 4, h - 4, fill);
            Box(2, h - 3, w - 4, 1, selected ? Gold : Lavender);
            if (!plaque) return;
            Box(4, 4, w - 8, h - 8, new Color32(142, 77, 210, 255));
            Box(5, h - 6, w - 10, 3, Lavender);
            Box(5, 3, w - 10, 4, new Color32(75, 37, 125, 255));
            Box(w - 38, 5, 2, h - 10, Violet);
            Box(w - 36, 6, 1, h - 12, Lavender);
            return;
        }
        Color wood = selected ? new Color32(135, 73, 15, 255) :
            focused ? new Color32(178, 83, 16, 255) : new Color32(72, 36, 21, 255);
        Box(0, 0, w, h, Ink);
        Box(2, 1, w - 4, h - 2, wood);
        for (int i = 0; i < 18; i++)
        {
            float x = 5 + (i * 37 % 101) * (w - 46) / 101f;
            Box(x, 4 + i * 13 % 34, 9 + i * 7 % 28, 2,
                i % 3 == 0 ? new Color32(255, 179, 90, 25) : new Color32(24, 8, 3, 55));
        }
        Box(2, h - 2, w - 4, 2, Brass);
        if (!plaque) return;
        Box(2, 2, w - 4, 2, Brass);
        Box(2, h - 4, w - 4, 2, Gold);
        Box(2, 2, 2, h - 4, Gold);
        Box(w - 4, 2, 2, h - 4, Brass);
        Box(w - 39, 5, 2, h - 10, Ink);
        Box(w - 37, 5, 1, h - 10, Brass);
        for (int corner = 0; corner < 4; corner++)
        {
            float x = corner % 2 == 0 ? 1 : w - 9, y = corner < 2 ? 1 : h - 9;
            Box(x, y, 8, 8, Ink);
            Box(x + 1, y + 1, 6, 6, Brass);
            Box(x + 1, y + 4, 6, 3, Gold);
            Box(x + 3, y + 3, 2, 2, Ink);
        }
    }
}
