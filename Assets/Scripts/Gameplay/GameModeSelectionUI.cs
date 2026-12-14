using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class GameModeSelectionUI : MonoBehaviour
{
    public Button standardButton, chaosButton, marathonButton, closeButton;
    [SerializeField] RawImage hoverBackground;
    [SerializeField, Min(.01f)] float hoverFadeSeconds = .15f;
    sealed class BackgroundLayer
    {
        public RawImage image;
        public float start, weight;
    }
    readonly List<BackgroundLayer> backgrounds = new(3);
    BackgroundLayer targetBackground;
    float fadeProgress = 1f;
    GameModeButtonTooltip hoverOwner;
    public TMP_Text lockDescription;
    public RectTransform tooltip;
    public TMP_Text tooltipTitle, tooltipDescription, tooltipLockNote;
    public GameModeDescriptions descriptions;
    public GameModeTooltip tooltipView;
    public float tooltipGap = 18f;
    Button tooltipOwner;
    Action<RunGameMode> selected;
    void Awake()
    {
        // This panel is instantiated after the scene's localization scan. Bind its
        // authored labels now so the title and mode buttons also follow language changes.
        foreach (var label in GetComponentsInChildren<TMP_Text>(true))
            if ((!tooltip || !label.transform.IsChildOf(tooltip)) &&
                label != tooltipTitle && label != tooltipDescription && label != tooltipLockNote &&
                !label.GetComponent<TetrabeastsLocalizedRawText>() &&
                !label.GetComponent<TetrabeastsLocalizedText>() &&
                TetrabeastsLocalization.HasRuntimeTranslation(label.text))
                label.gameObject.AddComponent<TetrabeastsLocalizedRawText>().Configure(label, label.text);
        standardButton.onClick.AddListener(() => Pick(RunGameMode.Standard));
        chaosButton.onClick.AddListener(() => Pick(RunGameMode.Chaos));
        marathonButton.onClick.AddListener(() => Pick(RunGameMode.Marathon));
        closeButton.onClick.AddListener(Close);
    }
    public void Show(int standardLevelCount, Action<RunGameMode> onSelected)
    {
        selected = onSelected;
        bool unlocked = GameModeStore.ExtraModesUnlocked(standardLevelCount);
        chaosButton.interactable = marathonButton.interactable = unlocked;
        if (lockDescription) lockDescription.gameObject.SetActive(false);
        ResetBackgrounds();
        HideTooltip();
        transform.SetAsLastSibling();
        UIPanelTransition.Show(gameObject, true);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(standardButton.gameObject);
    }
    void Pick(RunGameMode mode)
    {
        if (UIInputCooldown.IsActive) return;
        if (mode == RunGameMode.Chaos && !chaosButton.interactable ||
            mode == RunGameMode.Marathon && !marathonButton.interactable) return;
        var callback = selected;
        Close(); callback?.Invoke(mode);
    }
    public void ShowTooltip(Button button, string description)
    {
        if (!tooltip) return;
        tooltipOwner = button;
        if (tooltipView)
            tooltipView.ShowMode(button == marathonButton ? RunGameMode.Marathon : button == chaosButton ? RunGameMode.Chaos : RunGameMode.Standard,
                button.GetComponentInChildren<TMP_Text>().text, !button.interactable);
        else
        {
            tooltipTitle.text = button.GetComponentInChildren<TMP_Text>().text;
            tooltipDescription.text = TetrabeastsLocalization.LocalizeText(descriptions ? descriptions.Get(button == marathonButton ? RunGameMode.Marathon : button == chaosButton ? RunGameMode.Chaos : RunGameMode.Standard) : description);
            tooltipLockNote.text = TetrabeastsLocalization.LocalizeText("Reach the final level in Standard to unlock this game mode.");
            tooltipLockNote.gameObject.SetActive(!button.interactable);
        }
        var rect = (RectTransform)button.transform;
        // Place relative to the button, independent of canvas scale and menu transitions.
        tooltip.position = rect.TransformPoint(new Vector3(rect.rect.xMax + tooltipGap, rect.rect.center.y));
        tooltip.gameObject.SetActive(true);
        tooltipTitle.GetComponent<TMPLabelShadow>()?.Sync();
        tooltip.SetAsLastSibling();
    }
    public void HideTooltip(Button owner = null)
    {
        if (owner && owner != tooltipOwner) return;
        tooltipOwner = null;
        if (tooltip) tooltip.gameObject.SetActive(false);
    }
    // Keyboard selection also drives tooltips, but only pointer hover changes the artwork.
    public void ShowBackground(GameModeButtonTooltip owner, Texture2D texture)
    {
        if (!hoverBackground) return;
        hoverOwner = owner;
        if (!texture) { FadeTo(null); return; }
        foreach (var layer in backgrounds)
        {
            if (layer.image.texture != texture) continue;
            FadeTo(layer);
            return;
        }

        // Keep one layer per mode so even a third hover can interrupt a crossfade.
        var image = backgrounds.Count == 0 ? hoverBackground : Instantiate(hoverBackground, hoverBackground.transform.parent);
        image.transform.SetSiblingIndex(backgrounds.Count);
        image.texture = texture;
        var added = new BackgroundLayer { image = image };
        backgrounds.Add(added);
        FadeTo(added);
    }

    public void HideBackground(GameModeButtonTooltip owner = null)
    {
        if (owner && owner != hoverOwner) return;
        hoverOwner = null;
        FadeTo(null);
    }

    void FadeTo(BackgroundLayer target)
    {
        if (targetBackground == target) return;
        foreach (var layer in backgrounds) layer.start = layer.weight;
        targetBackground = target;
        fadeProgress = 0f;
    }

    void LateUpdate() => AdvanceBackgroundFade(Time.unscaledDeltaTime);

    void AdvanceBackgroundFade(float delta)
    {
        if (fadeProgress >= 1f) return;
        fadeProgress = Mathf.Clamp01(fadeProgress + delta / Mathf.Max(.01f, hoverFadeSeconds));
        float t = Mathf.SmoothStep(0, 1, fadeProgress);
        // Account for the images above each layer so total opacity stays at 215/255
        // when switching modes, without a dark dip halfway through.
        float remaining = 1f;
        for (int i = backgrounds.Count - 1; i >= 0; i--)
        {
            var layer = backgrounds[i];
            layer.weight = Mathf.Lerp(layer.start, layer == targetBackground ? 1f : 0f, t);
            var image = layer.image;
            image.gameObject.SetActive(layer.weight > 0f);
            if (layer.weight <= 0f) continue;
            image.canvasRenderer.SetAlpha(Mathf.Clamp01(layer.weight / remaining));
            remaining -= layer.weight * image.color.a;
        }
    }

    void ResetBackgrounds()
    {
        hoverOwner = null;
        targetBackground = null;
        fadeProgress = 1f;
        foreach (var layer in backgrounds)
        {
            layer.weight = 0f;
            layer.image.gameObject.SetActive(false);
        }
    }

    void OnDisable()
    {
        ResetBackgrounds();
        HideTooltip();
    }
    public void Close() { if (UIInputCooldown.IsActive) return; HideTooltip(); UIPanelTransition.Hide(gameObject, true); }
}
