using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class GameModeSelectionUI : MonoBehaviour
{
    public Button standardButton, chaosButton, marathonButton, closeButton;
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
    void OnDisable() => HideTooltip();
    public void Close() { if (UIInputCooldown.IsActive) return; HideTooltip(); UIPanelTransition.Hide(gameObject, true); }
}
