using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RunModOptionButton : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [Header("Refs")]
    public Button button;
    public Image backgroundImage;
    public Image icon;
    public TMP_Text nameText;
    public TMP_Text nameShadowText;
    public TMP_Text descText;
    public TMP_Text descShadowText;
    public Outline highlightOutline;

    [Header("Hover/Select Tint (multiplies prefab BG color)")]
    [Min(0.01f)] public float hoverTintMult = 1.12f;
    [Min(0.01f)] public float selectedTintMult = 0.85f;

    [Header("Selected Override (optional)")]
    public bool useSelectedOverrideColor = true;
    public Color selectedOverrideColor = new Color(1f, 0.25f, 0.25f, 1f);

    [Header("Button Transition")]
    public bool forceButtonTransitionNone = true;

    [Header("Rarity Text Colors")]
    public Color commonNameColor = new Color(0.85f, 0.85f, 0.85f);
    public Color uncommonNameColor = Color.green;
    public Color rareNameColor = new Color(0.3f, 0.6f, 1f);
    public Color epicNameColor = new Color(0.75f, 0.3f, 1f);
    public Color legendaryNameColor = new Color(1f, 0.75f, 0.2f);

    public Color commonDescColor = new Color(0.85f, 0.85f, 0.85f);
    public Color uncommonDescColor = Color.green;
    public Color rareDescColor = new Color(0.3f, 0.6f, 1f);
    public Color epicDescColor = new Color(0.75f, 0.3f, 1f);
    public Color legendaryDescColor = new Color(1f, 0.75f, 0.2f);

    RunModifierSO _mod;
    public RunModifierSO Modifier => _mod;
    public RoundRewardUI previewOwner { private get; set; }
    bool previewVisible;
    bool _selected;
    bool _isPointerHover;
    bool _isNavigationFocus;

    Image _bg;
    Color _bgDefaultColor;
    MarathonSelectionBorder rarityBorder, selectionBorder;
    RewardIconBackdrop iconEffect;

    void ConfigureRarityPresentation(RunModifierSO mod)
    {
        var rarity = MarathonRewardUI.Rarity(mod);
        Color tint = MarathonRewardUI.RarityColor(rarity);
        MarathonSelectionBorder Border(string name, float inset, float width, float speed)
        {
            var child = transform.Find(name);
            var border = child ? child.GetComponent<MarathonSelectionBorder>() : null;
            if (!border)
            {
                border = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(MarathonSelectionBorder)).GetComponent<MarathonSelectionBorder>();
                border.transform.SetParent(transform, false);
            }
            var rect = border.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset; rect.offsetMax = -Vector2.one * inset;
            border.thickness = width; border.pixelsPerSecond = speed; border.raycastTarget = false;
            border.SetRarities(tint, tint); rect.SetAsLastSibling();
            return border;
        }
        rarityBorder = Border("Rarity Border", 0, 8, 0);
        // Keep the entire stroke inside the card: the reward viewport clips anything
        // outside its sides, which previously hid most of the vertical stroke.
        selectionBorder = Border("Selected Rarity VFX", 0, 14, 160);
        // Rope for buffs, slime for debuffs, with little room to drip before the next card.
        selectionBorder.cellSize = 2f;
        selectionBorder.dripRoom = 14f;
        selectionBorder.isDebuff = mod is RunModifier option && !option.isBuff;
        UIButtonTargetVisual.Ensure(gameObject).SetTargetPulseScale(1.02f);
        if (icon)
        {
            iconEffect = RewardIconBackdrop.Attach(icon, tint);
            iconEffect.rarity = rarity;
            iconEffect.isDebuff = mod is RunModifier generic && !generic.isBuff;
        }
        useSelectedOverrideColor = true;
        bool debuff = mod is RunModifier modifier && !modifier.isBuff;
        // Hidden panels bind before Awake has captured the prefab's background alpha.
        selectedOverrideColor = debuff
            ? new Color(.85f, .16f, .13f, 1f)
            : new Color(.10f, .43f, 1f, 1f);
        if (highlightOutline) highlightOutline.enabled = false;
    }

    void Awake()
    {
        if (button && forceButtonTransitionNone)
            button.transition = Selectable.Transition.None;

        if (backgroundImage) _bg = backgroundImage;
        else if (button && button.targetGraphic is Graphic g && g is Image gi) _bg = gi;
        else _bg = GetComponent<Image>();

        if (_bg)
            _bgDefaultColor = _bg.color;

        ApplyBgVisual();
    }

    void Update()
    {
        if (IsTutorialUiBlocking())
        {
            ClearTransientHighlight();
            return;
        }

        if (_isPointerHover && !_isNavigationFocus && !UICursorController.IsPointerTargetMode)
        {
            _isPointerHover = false;
            ApplyBgVisual();
        }
    }

    void LateUpdate()
    {
        if (!previewOwner) return;
        bool targeted = !IsTutorialUiBlocking() && ((_isPointerHover && UICursorController.IsPointerTargetMode) ||
            (_isNavigationFocus && UICursorController.IsButtonNavigationMode));
        if (targeted == previewVisible) return;
        previewVisible = targeted;
        previewOwner.TargetReward(this, targeted ? _mod : null);
    }

    void OnDisable()
    {
        if (previewVisible && previewOwner) previewOwner.TargetReward(this, null);
        previewVisible = _isPointerHover = _isNavigationFocus = false;
    }

    public void Bind(RunModifierSO mod, Action<RunModifierSO> onSelected)
    {
        _mod = mod;
        ConfigureRarityPresentation(mod);

        string displayName = TetrabeastsLocalization.LocalizeText(mod.displayName);
        string description = TetrabeastsLocalization.LocalizeText(mod.description);

        if (icon) icon.sprite = mod.icon;
        if (nameText) nameText.text = displayName;
        if (nameShadowText) nameShadowText.text = displayName;
        if (descText) descText.text = description;
        if (descShadowText) descShadowText.text = description;

        if (mod is RunModifier generic)
        {
            if (nameText) nameText.color = GetNameColor(generic.rarity);
            if (descText) descText.color = GetDescColor(generic.rarity);
        }
        else
        {
            if (nameText) nameText.color = commonNameColor;
            if (descText) descText.color = commonDescColor;
        }

        SetSelected(false);

        if (button)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onSelected?.Invoke(_mod));
        }
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        if (highlightOutline) highlightOutline.enabled = false;
        ApplyBgVisual();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (IsTutorialUiBlocking())
        {
            ClearTransientHighlight();
            return;
        }

        _isPointerHover = true;
        ApplyBgVisual();
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        if (IsTutorialUiBlocking())
        {
            ClearTransientHighlight();
            return;
        }

        if (!UICursorController.IsPointerTargetMode && !_isNavigationFocus)
            return;

        _isPointerHover = true;
        ApplyBgVisual();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _isPointerHover = false;
        ApplyBgVisual();
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (IsTutorialUiBlocking())
        {
            ClearTransientHighlight();
            return;
        }

        _isNavigationFocus = true;
        ApplyBgVisual();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        _isNavigationFocus = false;
        ApplyBgVisual();
    }

    public void ClearTransientHighlight()
    {
        bool changed = _isPointerHover || _isNavigationFocus;
        _isPointerHover = false;
        _isNavigationFocus = false;

        if (changed)
            ApplyBgVisual();
    }

    void ApplyBgVisual()
    {
        bool targeted = !IsTutorialUiBlocking() && (_selected ||
            (_isPointerHover && UICursorController.IsPointerTargetMode) ||
            (_isNavigationFocus && UICursorController.IsButtonNavigationMode));
        if (selectionBorder) selectionBorder.gameObject.SetActive(targeted);
        if (iconEffect) iconEffect.SetHighlighted(targeted);
        if (!_bg) return;

        if (_selected)
        {
            _bg.color = useSelectedOverrideColor ? selectedOverrideColor : MultiplyRgb(_bgDefaultColor, selectedTintMult);
            return;
        }

        bool canShowTransientHighlight = !IsTutorialUiBlocking();
        bool pointerHover = canShowTransientHighlight && _isPointerHover && UICursorController.IsPointerTargetMode;
        bool navigationFocus = canShowTransientHighlight && _isNavigationFocus && UICursorController.IsButtonNavigationMode;
        _bg.color = pointerHover || navigationFocus ? MultiplyRgb(_bgDefaultColor, hoverTintMult) : _bgDefaultColor;
    }

    static bool IsTutorialUiBlocking()
    {
        return TriggeredTutorialPopupController.IsAnyPopupBlockingUi ||
            TutorialSequenceController.IsAnySequenceBlockingUi;
    }

    static Color MultiplyRgb(Color c, float mult)
    {
        return new Color(
            Mathf.Clamp01(c.r * mult),
            Mathf.Clamp01(c.g * mult),
            Mathf.Clamp01(c.b * mult),
            c.a
        );
    }

    Color GetNameColor(RunModRarity r)
    {
        switch (r)
        {
            case RunModRarity.Uncommon: return uncommonNameColor;
            case RunModRarity.Rare: return rareNameColor;
            case RunModRarity.Epic: return epicNameColor;
            case RunModRarity.Legendary: return legendaryNameColor;
            default: return commonNameColor;
        }
    }

    Color GetDescColor(RunModRarity r)
    {
        switch (r)
        {
            case RunModRarity.Uncommon: return uncommonDescColor;
            case RunModRarity.Rare: return rareDescColor;
            case RunModRarity.Epic: return epicDescColor;
            case RunModRarity.Legendary: return legendaryDescColor;
            default: return commonDescColor;
        }
    }
}
