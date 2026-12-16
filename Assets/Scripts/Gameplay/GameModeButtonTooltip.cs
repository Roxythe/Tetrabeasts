using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Separate from Button so locked modes can still explain their unlock requirement.
public sealed class GameModeButtonTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public GameModeSelectionUI menu;
    [TextArea] public string description;
    [SerializeField] Texture2D hoverTexture;
    const float IdleAlpha = .45f;
    Graphic background;

    void OnEnable()
    {
        background = GetComponent<Button>().targetGraphic;
        SetBackgroundAlpha(IdleAlpha);
    }

    void SetBackgroundAlpha(float alpha)
    {
        var tint = background.color;
        tint.a = alpha;
        background.color = tint;
    }

    public void OnPointerEnter(PointerEventData data)
    {
        SetBackgroundAlpha(1f);
        menu.ShowBackground(this, hoverTexture);
        menu.ShowTooltip(GetComponent<Button>(), description);
    }
    public void OnPointerExit(PointerEventData data)
    {
        SetBackgroundAlpha(IdleAlpha);
        menu.HideBackground(this);
        menu.HideTooltip(GetComponent<Button>());
    }
    void OnDisable()
    {
        if (menu) menu.HideBackground(this);
    }
    public void OnSelect(BaseEventData data) => menu.ShowTooltip(GetComponent<Button>(), description);
    public void OnDeselect(BaseEventData data) => menu.HideTooltip(GetComponent<Button>());
}
